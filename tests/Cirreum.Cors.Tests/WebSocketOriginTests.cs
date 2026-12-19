namespace Cirreum.Cors;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Net.WebSockets;

/// <summary>
/// Opens real WebSocket connections, to a SignalR hub and to a plain endpoint.
/// </summary>
[Collection(nameof(CorsPipelineTests))]
public sealed class WebSocketOriginTests {

	public sealed class TestHub : Hub;

	private const string Allowed = "https://app.example.com";
	private const string Other = "https://evil.example.net";
	private const string Self = "self";
	private const string SelfOverTls = "self over TLS";

	private static async Task<HttpStatusCode> ConnectAsync(
		string path,
		string? origin,
		string? optOut = null,
		string configured = "https://*.example.com",
		HttpProtocols protocol = HttpProtocols.Http1) {

		var builder = WebApplication.CreateEmptyBuilder(new());
		builder.WebHost.UseKestrelCore().ConfigureKestrel(k => k.Listen(IPAddress.Loopback, 0, l => l.Protocols = protocol));
		builder.Services.AddRoutingCore();
		builder.Services.AddSignalR();
		builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?> {
			["Cirreum:Cors:default:origins"] = configured,
			["Cirreum:Cors:partners:origins"] = "https://partner.example.org"
		});
		if (optOut is not null) {
			builder.Configuration[$"Cirreum:Cors:{optOut}:checkWebSocketOrigin"] = "false";
		}
		builder.ConfigureCors();

		await using var app = builder.Build();
		app.UseRouting();
		app.UseConfiguredCors();
		app.UseWebSockets();
		app.MapHub<TestHub>("/hub");
		app.Map("/plain", AcceptAsync);
		app.Map("/partners", AcceptAsync).RequireCors("partners");
		app.Map("/default", AcceptAsync).RequireCors("Default");
		app.Map("/inline", AcceptAsync).RequireCors(p => p.WithOrigins("https://inline.example.org"));
		app.Map("/disabled", AcceptAsync).WithMetadata(new Microsoft.AspNetCore.Cors.DisableCorsAttribute());
		await app.StartAsync();

		var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();
		using var socket = new ClientWebSocket();
		socket.Options.CollectHttpResponseDetails = true;
		if (protocol is HttpProtocols.Http2) {
			socket.Options.HttpVersion = HttpVersion.Version20;
			socket.Options.HttpVersionPolicy = HttpVersionPolicy.RequestVersionExact;
		}
		if (origin is not null) {
			socket.Options.SetRequestHeader("Origin", origin switch {
				Self => address,
				SelfOverTls => address.Replace("http://", "https://"),
				_ => origin
			});
		}
		using var invoker = new HttpMessageInvoker(new SocketsHttpHandler());
		try {
			await socket.ConnectAsync(new Uri(address.Replace("http://", "ws://") + path), invoker, CancellationToken.None);
		} catch (WebSocketException) {
			// The status tells why.
		}
		return socket.HttpStatusCode;
	}

	private static async Task AcceptAsync(HttpContext context) {
		using var socket = await context.WebSockets.AcceptWebSocketAsync();
	}

	[Theory]
	[InlineData("/hub")]
	[InlineData("/plain")]
	public async Task Only_allowed_origins_connect(string path) {
		(await ConnectAsync(path, Allowed)).Should().Be(HttpStatusCode.SwitchingProtocols);
		(await ConnectAsync(path, Other)).Should().Be(HttpStatusCode.Forbidden);
		(await ConnectAsync(path, "null")).Should().Be(HttpStatusCode.Forbidden);
	}

	[Theory]
	[InlineData(null)]
	[InlineData(Self)]
	[InlineData(SelfOverTls)]
	public async Task A_request_without_an_origin_or_from_the_application_itself_connects(string? origin) {
		(await ConnectAsync("/hub", origin)).Should().Be(HttpStatusCode.SwitchingProtocols);
	}

	[Fact]
	public async Task Any_origin_connects_when_the_policy_allows_any() {
		(await ConnectAsync("/hub", Other, configured: "*")).Should().Be(HttpStatusCode.SwitchingProtocols);
	}

	[Theory]
	[InlineData("default", "/hub", true)]
	[InlineData("default", "/default", true)]
	[InlineData("default", "/partners", false)]
	[InlineData("default", "/inline", false)]
	[InlineData("default", "/disabled", false)]
	[InlineData("partners", "/partners", true)]
	[InlineData("partners", "/hub", false)]
	public async Task A_policy_can_opt_out_for_its_own_endpoints(string policy, string path, bool connects) {
		(await ConnectAsync(path, Other, optOut: policy))
			.Should().Be(connects ? HttpStatusCode.SwitchingProtocols : HttpStatusCode.Forbidden);
	}

	[Theory]
	[InlineData("/partners", "https://partner.example.org")]
	[InlineData("/inline", "https://inline.example.org")]
	public async Task The_policy_of_the_endpoint_decides(string path, string origin) {
		(await ConnectAsync(path, origin)).Should().Be(HttpStatusCode.SwitchingProtocols);
		(await ConnectAsync(path, Allowed)).Should().Be(HttpStatusCode.Forbidden);
	}

	[Fact]
	public async Task An_endpoint_with_cors_disabled_accepts_only_the_application_itself() {
		(await ConnectAsync("/disabled", Allowed)).Should().Be(HttpStatusCode.Forbidden);
		(await ConnectAsync("/disabled", Self)).Should().Be(HttpStatusCode.SwitchingProtocols);
	}

	[Fact]
	public async Task The_check_covers_websockets_over_http2() {
		(await ConnectAsync("/plain", Allowed, protocol: HttpProtocols.Http2)).Should().Be(HttpStatusCode.OK);
		(await ConnectAsync("/plain", Other, protocol: HttpProtocols.Http2)).Should().Be(HttpStatusCode.Forbidden);
	}

}
