namespace Cirreum.Cors;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

/// <summary>
/// Sends real preflight requests to an application that is configured the way a Cirreum host is.
/// </summary>
[Collection(nameof(CorsPipelineTests))]
public sealed class CorsPipelineTests {

	private const string EnvironmentOrigins = "Cirreum_CORS_ALLOWEDCLIENTS";
	private const string App = "https://app.example.com";

	private sealed class RecordingProvider : ILoggerProvider, ILogger {
		public List<(LogLevel Level, string Message)> Entries { get; } = [];
		public ILogger CreateLogger(string categoryName) => this;
		public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
		public bool IsEnabled(LogLevel logLevel) => true;
		public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) {
			lock (this.Entries) {
				this.Entries.Add((logLevel, formatter(state, exception)));
			}
		}
		public void Dispose() { }
	}

	private sealed record Preflight(string? Origin, string[] Headers, string[] Methods);

	private static async Task<(Preflight Result, RecordingProvider Log)> SendAsync(
		string origin,
		string requestHeaders,
		(string Key, string Value)[] settings,
		string? policy = null,
		string environment = "Production") {

		var log = new RecordingProvider();
		var builder = WebApplication.CreateEmptyBuilder(new() { EnvironmentName = environment });
		builder.WebHost.UseKestrelCore().UseUrls("http://127.0.0.1:0");
		builder.Services.AddRoutingCore();
		builder.Logging.AddProvider(log);
		builder.Configuration.AddInMemoryCollection(
			settings.Select(s => KeyValuePair.Create<string, string?>($"Cirreum:Cors:{s.Key}", s.Value)));
		builder.ConfigureCors();

		await using var app = builder.Build();
		app.UseConfiguredCors();
		var endpoint = app.MapGet("/", () => "ok");
		if (policy is not null) {
			endpoint.RequireCors(policy);
		}
		await app.StartAsync();

		var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();
		using var client = new HttpClient();
		using var request = new HttpRequestMessage(HttpMethod.Options, address);
		request.Headers.Add("Origin", origin);
		request.Headers.Add("Access-Control-Request-Method", "GET");
		request.Headers.Add("Access-Control-Request-Headers", requestHeaders);
		using var response = await client.SendAsync(request);

		string[] Values(string name) => response.Headers.TryGetValues(name, out var values)
			? [.. values.SelectMany(v => v.Split(',', StringSplitOptions.TrimEntries))]
			: [];
		return (new Preflight(
			Values("Access-Control-Allow-Origin").SingleOrDefault(),
			Values("Access-Control-Allow-Headers"),
			Values("Access-Control-Allow-Methods")), log);
	}

	private static (string Key, string Value)[] Policy(string name, string origin, string header = "Authorization", string method = "GET") => [
		($"{name}:origins:0", origin),
		($"{name}:methods:0", method),
		($"{name}:headers:0", header)
	];

	[Theory]
	[InlineData("https://app.example.com")]
	[InlineData("https://app.example.com/")]
	[InlineData(" HTTPS://APP.example.com ")]
	[InlineData("https://*.example.com")]
	[InlineData("HTTPS://*.example.com/")]
	public async Task A_configured_origin_is_allowed(string configured) {
		var (result, _) = await SendAsync(App, "authorization", Policy("default", configured));

		result.Origin.Should().Be(App);
	}

	[Theory]
	[InlineData("https://example.net")]
	[InlineData("http://app.example.com")]
	public async Task Another_origin_is_not_allowed(string origin) {
		var (result, _) = await SendAsync(origin, "authorization", Policy("default", "https://*.example.com"));

		result.Origin.Should().BeNull();
	}

	[Theory]
	[InlineData(null)]
	[InlineData("Default")]
	[InlineData("partners")]
	public async Task Every_policy_allows_the_app_name_header(string? policy) {
		var (result, _) = await SendAsync(
			App, "x-cirreum-app-name", [.. Policy("default", App), .. Policy("partners", App)], policy);

		result.Headers.Should().Contain("X-Cirreum-App-Name");
	}

	[Fact]
	public async Task Any_header_and_any_method_cover_authorization() {
		var (result, _) = await SendAsync(App, "authorization,x-other", [
			.. Policy("default", App, header: "*", method: "*"),
			("default:headers:1", "Content-Type"),
			("default:methods:1", "GET")
		]);

		result.Headers.Should().Contain("authorization").And.Contain("x-other").And.NotContain("*");
		result.Methods.Should().Equal("GET");
	}

	[Fact]
	public async Task The_environment_variable_replaces_the_origins_of_the_default_policy_only() {
		Environment.SetEnvironmentVariable(EnvironmentOrigins, "https://env.example.com/; https://b.example.com,");
		try {
			(string, string)[] settings = [.. Policy("default", App), .. Policy("partners", App)];

			(await SendAsync("https://env.example.com", "authorization", settings)).Result.Origin.Should().NotBeNull();
			(await SendAsync("https://b.example.com", "authorization", settings)).Result.Origin.Should().NotBeNull();
			(await SendAsync(App, "authorization", settings)).Result.Origin.Should().BeNull();
			(await SendAsync(App, "authorization", settings, "partners")).Result.Origin.Should().NotBeNull();
		} finally {
			Environment.SetEnvironmentVariable(EnvironmentOrigins, null);
		}
	}

	[Fact]
	public async Task Each_policy_is_logged_and_ignored_origins_are_a_warning() {
		var (_, log) = await SendAsync(App, "authorization", [
			.. Policy("default", App),
			.. Policy("open", "*"),
			("open:origins:1", "https://ignored.example.com")
		]);

		var entries = log.Entries.Where(e => e.Message.Contains("CORS policy '")).ToArray();
		entries.Should().ContainSingle(e =>
			e.Level == LogLevel.Information && e.Message.Contains("'default'") && e.Message.Contains(App)
			&& e.Message.Contains("max age not set"));
		entries.Should().ContainSingle(e => e.Level == LogLevel.Information && e.Message.Contains("'open'"));
		entries.Should().ContainSingle(e => e.Level == LogLevel.Warning && e.Message.Contains("'open'"));
	}

	[Theory]
	[InlineData("default", null)]
	[InlineData("partners", "partners")]
	public async Task A_single_value_replaces_the_whole_list(string section, string? policy) {
		(string, string)[] settings = [
			.. Policy("default", "https://localhost:1"),
			.. Policy("partners", "https://localhost:1"),
			($"{section}:origins:1", "https://localhost:2"),
			($"{section}:origins", "https://app.example.com/; https://b.example.com")
		];

		(await SendAsync(App, "authorization", settings, policy)).Result.Origin.Should().Be(App);
		(await SendAsync("https://b.example.com", "authorization", settings, policy)).Result.Origin.Should().NotBeNull();
		(await SendAsync("https://localhost:2", "authorization", settings, policy)).Result.Origin.Should().BeNull();
	}

	[Fact]
	public async Task A_single_value_works_without_a_list() {
		var (result, _) = await SendAsync(App, "authorization", [("default:origins", App), ("default:methods:0", "GET")]);

		result.Origin.Should().Be(App);
	}

	[Theory]
	[InlineData("https://localhost:7065", "Production", true)]
	[InlineData("https://127.0.0.1:7065", "Staging", true)]
	[InlineData("https://[::1]", "Production", true)]
	[InlineData("https://app.localhost", "Production", true)]
	[InlineData("https://*.localhost:7065", "Production", true)]
	[InlineData("https://localhost:7065", "Development", false)]
	[InlineData("https://localhost.example.com", "Production", false)]
	[InlineData("*", "Production", false)]
	public async Task A_local_origin_outside_development_is_a_warning(string origin, string environment, bool warns) {
		var (_, log) = await SendAsync(App, "authorization", Policy("default", origin), environment: environment);

		log.Entries.Any(e => e.Level == LogLevel.Warning && e.Message.Contains("local origins") && e.Message.Contains(origin))
			.Should().Be(warns);
	}

	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public async Task A_policy_without_origins_is_a_warning(bool empty) {
		var (_, log) = await SendAsync(
			App, "authorization", empty ? [("default:methods:0", "GET")] : Policy("default", App));

		log.Entries.Any(e => e.Level == LogLevel.Warning && e.Message.Contains("no origins")).Should().Be(empty);
	}

	[Fact]
	public void A_bad_origin_fails_while_the_application_is_being_configured() {
		var builder = WebApplication.CreateEmptyBuilder(new());
		builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?> {
			["Cirreum:Cors:default:origins:0"] = "app.example.com"
		});

		var act = () => builder.ConfigureCors();

		act.Should().Throw<InvalidOperationException>().WithMessage("*'app.example.com'*'default'*");
	}

	[Fact]
	public void A_setting_that_is_not_true_or_false_stops_the_application() {
		var builder = WebApplication.CreateEmptyBuilder(new());
		builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?> {
			["Cirreum:Cors:default:checkWebSocketOrigin"] = "off"
		});

		var act = () => builder.ConfigureCors();

		act.Should().Throw<InvalidOperationException>().WithMessage("*CheckWebSocketOrigin*");
	}

	[Theory]
	[InlineData("true", "check on")]
	[InlineData("false", "check off")]
	public async Task The_log_shows_whether_the_websocket_check_is_on(string value, string expected) {
		var (_, log) = await SendAsync(
			App, "authorization", [.. Policy("default", App), ("default:checkWebSocketOrigin", value)]);

		log.Entries.Should().Contain(e => e.Message.Contains("CORS policy 'default'") && e.Message.Contains(expected));
	}

	[Fact]
	public void A_missing_default_policy_is_rejected() {
		var builder = WebApplication.CreateEmptyBuilder(new());
		builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?> {
			["Cirreum:Cors:partners:origins:0"] = App
		});

		var act = () => builder.ConfigureCors();

		act.Should().Throw<InvalidOperationException>().WithMessage("*'Default'*");
	}

}
