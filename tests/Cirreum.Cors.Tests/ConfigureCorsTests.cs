namespace Cirreum.Cors;

using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

// Shares a collection with the tests that set the origins environment variable, so they never overlap.
[Collection(nameof(CorsPipelineTests))]
public sealed class ConfigureCorsTests {

	private static CorsOptions BuildCorsOptions(params (string Key, string Value)[] settings) {
		var builder = Host.CreateEmptyApplicationBuilder(new());
		builder.Configuration.AddInMemoryCollection(
			settings.Select(s => KeyValuePair.Create<string, string?>($"Cirreum:Cors:{s.Key}", s.Value)));
		builder.ConfigureCors();
		using var host = builder.Build();
		return host.Services.GetRequiredService<IOptions<CorsOptions>>().Value;
	}

	private static CorsPolicy DefaultPolicy(CorsOptions options) =>
		options.GetPolicy(options.DefaultPolicyName)!;

	[Fact]
	public void PreflightMaxAge_Unset_LeavesThePolicyWithoutOne() {
		var options = BuildCorsOptions(
			("default:origins:0", "https://app.example.com"),
			("default:methods:0", "GET"));

		DefaultPolicy(options).PreflightMaxAge.Should().BeNull();
	}

	[Fact]
	public void PreflightMaxAge_Set_IsAppliedToTheDefaultPolicy() {
		var options = BuildCorsOptions(
			("default:origins:0", "https://app.example.com"),
			("default:methods:0", "GET"),
			("default:preflightMaxAge", "01:00:00"));

		DefaultPolicy(options).PreflightMaxAge.Should().Be(TimeSpan.FromHours(1));
	}

	[Fact]
	public void PreflightMaxAge_IsPerPolicy() {
		var options = BuildCorsOptions(
			("default:origins:0", "https://app.example.com"),
			("default:methods:0", "GET"),
			("public-api:origins:0", "*"),
			("public-api:methods:0", "GET"),
			("public-api:preflightMaxAge", "00:10:00"));

		DefaultPolicy(options).PreflightMaxAge.Should().BeNull();
		options.GetPolicy("public-api")!.PreflightMaxAge.Should().Be(TimeSpan.FromMinutes(10));
	}

	[Fact]
	public void PreflightMaxAge_Negative_IsRejected() {
		var options = () => DefaultPolicy(BuildCorsOptions(
			("default:origins:0", "https://app.example.com"),
			("default:methods:0", "GET"),
			("default:preflightMaxAge", "-00:00:01")));

		options.Should().Throw<ArgumentOutOfRangeException>();
	}

	[Fact]
	public void PreflightMaxAge_ReachesThePreflightResult() {
		var options = BuildCorsOptions(
			("default:origins:0", "https://app.example.com"),
			("default:methods:0", "GET"),
			("default:headers:0", "Authorization"),
			("default:preflightMaxAge", "01:00:00"));
		var context = new Microsoft.AspNetCore.Http.DefaultHttpContext();
		context.Request.Method = "OPTIONS";
		context.Request.Headers.Origin = "https://app.example.com";
		context.Request.Headers.AccessControlRequestMethod = "GET";
		context.Request.Headers.AccessControlRequestHeaders = "authorization";
		var service = new CorsService(
			Options.Create(options),
			Microsoft.Extensions.Logging.Abstractions.NullLoggerFactory.Instance);

		var result = service.EvaluatePolicy(context, DefaultPolicy(options));
		service.ApplyResult(result, context.Response);

		context.Response.Headers.AccessControlMaxAge.ToString().Should().Be("3600");
	}

	[Theory]
	[InlineData("Default")]
	[InlineData("default")]
	public void DefaultSection_IsTheDefaultPolicy_AndIsFoundByName(string section) {
		var options = BuildCorsOptions(
			($"{section}:origins:0", "https://app.example.com"),
			($"{section}:methods:0", "GET"));

		DefaultPolicy(options).Origins.Should().Equal("https://app.example.com");
		options.GetPolicy("Default")!.Origins.Should().Equal("https://app.example.com");
		options.GetPolicy(section)!.Origins.Should().Equal("https://app.example.com");
	}

}
