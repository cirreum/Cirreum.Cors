namespace Microsoft.AspNetCore.Hosting;

using Cirreum.Cors;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

/// <summary>
/// Registers the CORS policies of an application from its configuration, and applies them.
/// </summary>
public static partial class BuilderExtensions {

	private const string CorsConfigurationKey = "Cirreum:Cors";
	private const string AllowedClientsVariable = "Cirreum_CORS_ALLOWEDCLIENTS";
	private const string Any = "*";

	// The app-name header every Cirreum remote client sends; always added to a policy's allowed
	// headers so a browser preflight can never strip it.
	//
	// Deliberately a literal rather than a reference to the canonical
	// RemoteIdentityConstants.AppNameHeader: that constant lives in Cirreum.Contracts, a
	// same-layer sibling, and this package takes no Cirreum dependency at all. Both constraints
	// forbid the reference; the duplication is the cost of keeping this package standalone.
	//
	// The two must stay in step. If the header name ever changes, it changes in both places —
	// a divergence fails silently, because CORS would simply stop allowing a header the client
	// still sends, and the app name would go missing server-side with no error anywhere.
	private const string RequiredHeader = "X-Cirreum-App-Name";

	/// <summary>
	/// Adds CORS configuration from the host application builder.
	/// </summary>
	/// <param name="builder">The host application builder.</param>
	/// <param name="configurationKey">Optional, custom configuration key. Defaults to <c>Cirreum:Cors</c>.</param>
	/// <returns>The host application builder for chaining.</returns>
	/// <remarks>
	/// <para>
	/// The policy named <c>default</c> is required. It is the ASP.NET Core default policy, and can
	/// also be applied by name. When the environment variable <c>Cirreum_CORS_ALLOWEDCLIENTS</c> is set, its origins
	/// (separated by commas or semicolons) replace those of the default policy.
	/// </para>
	/// <para>
	/// Configure in appsettings.json under "Cirreum:Cors" section as a dictionary of named policies.
	/// </para>
	/// <para>
	/// Example configuration:
	/// <code>
	/// {
	///   "Cirreum": {
	///     "Cors": {
	///       "default": {
	///         "origins": ["https://*.mycompany.com", "https://app.mycompany.com"],
	///         "methods": ["GET", "POST", "PUT", "DELETE"],
	///         "headers": ["Authorization", "Content-Type"],
	///         "exposedHeaders": ["Content-Disposition"],
	///         "preflightMaxAge": "01:00:00"
	///       },
	///       "public-api": {
	///         "origins": ["*"],
	///         "methods": ["GET"],
	///         "headers": ["Authorization"],
	///         "exposedHeaders": []
	///       }
	///     }
	///   }
	/// }</code>
	/// </para>
	/// </remarks>
	/// <exception cref="InvalidOperationException">The section or its default policy is missing, or an origin can
	/// never match.</exception>
	public static IHostApplicationBuilder ConfigureCors(
		this IHostApplicationBuilder builder,
		string configurationKey = CorsConfigurationKey) {

		ConfigureCorsCommon(
			builder.Configuration,
			builder.Services,
			configurationKey);

		return builder;

	}

	private static void ConfigureCorsCommon(
		IConfigurationManager configuration,
		IServiceCollection services,
		string configurationKey) {

		var configSection = configuration.GetSection(configurationKey);
		if (!configSection.Exists()) {
			throw new InvalidOperationException($"CORS configuration section '{configurationKey}' is missing.");
		}

		var configs = new Dictionary<string, CorsConfig>(StringComparer.OrdinalIgnoreCase);
		foreach (var child in configSection.GetChildren()) {
			if (child.Get<CorsConfig>() is { } config) {
				// A list merges with the lists of other configuration sources by position; a single value replaces it.
				if (SplitOrigins(child[nameof(CorsConfig.Origins)]) is { Count: > 0 } origins) {
					config.Origins = origins;
				}
				configs.Add(child.Key, config);
			}
		}

		if (!configs.TryGetValue(ConfiguredCorsPolicy.Default, out var defaultConfig)) {
			throw new InvalidOperationException(
				$"No CORS policy named '{ConfiguredCorsPolicy.Default}' found in configuration section '{configurationKey}' and is required.");
		}

		if (SplitOrigins(Environment.GetEnvironmentVariable(AllowedClientsVariable)) is { Count: > 0 } allowedClients) {
			defaultConfig.Origins = allowedClients;
		}

		ConfiguredCorsPolicy[] policies = [.. configs.Select(c => Prepare(c.Key, c.Value))];
		foreach (var policy in policies) {
			services.AddSingleton(policy);
		}

		services.AddCors(options => {
			foreach (var configured in policies) {
				var (name, config, _) = configured;
				if (configured.IsDefault) {
					options.DefaultPolicyName = ConfiguredCorsPolicy.Default;
					options.AddDefaultPolicy(policy => policy.Apply(config));
				}
				// ASP.NET Core compares policy names by case, so the name as configured works as well.
				options.AddPolicy(name, policy => policy.Apply(config));
			}
		});

	}

	private static List<string> SplitOrigins(string? value) =>
		[.. (value ?? "").Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)];

	// Validates and completes a policy before the host is built, so a mistake stops the application here.
	private static ConfiguredCorsPolicy Prepare(string name, CorsConfig config) {

		List<string> origins = [.. config.Origins.Select(origin => CorsOrigin.Normalize(origin, name))];
		var anyOrigin = origins.Contains(CorsOrigin.Any);
		config.Origins = anyOrigin ? [CorsOrigin.Any] : origins;

		// ASP.NET Core reads '*' as "any" only when it is the single value. In a list, browsers do not count it
		// as covering the Authorization header.
		if (config.Methods.Contains(Any)) {
			config.Methods = [Any];
		}
		if (config.Headers.Contains(Any)) {
			config.Headers = [Any];
		} else if (!config.Headers.Contains(RequiredHeader, StringComparer.OrdinalIgnoreCase)) {
			config.Headers = [.. config.Headers, RequiredHeader];
		}

		return new ConfiguredCorsPolicy(name, config, IgnoredOrigins: anyOrigin && origins.Count > 1);
	}

	private static void Apply(this CorsPolicyBuilder policy, CorsConfig config) {

		if (config.Origins.Any(origin => origin.StartsWith("https://*.", StringComparison.Ordinal))) {
			policy.SetIsOriginAllowedToAllowWildcardSubdomains();
		}

		policy
			.WithOrigins([.. config.Origins])
			.WithMethods([.. config.Methods])
			.WithHeaders([.. config.Headers])
			.WithExposedHeaders([.. config.ExposedHeaders]);

		if (config.PreflightMaxAge is { } preflightMaxAge) {
			policy.SetPreflightMaxAge(preflightMaxAge);
		}

	}

	/// <summary>
	/// Applies the default CORS policy to every endpoint that does not name another, refuses WebSocket requests from
	/// origins the policy does not allow, and logs the configured policies.
	/// </summary>
	/// <param name="app">The current <see cref="IApplicationBuilder"/> instance to configure.</param>
	/// <returns>The <see cref="IApplicationBuilder"/></returns>
	/// <remarks>
	/// Call it after routing, so that the policy of the endpoint is known, and after forwarded headers are applied.
	/// Requires <see cref="ConfigureCors(IHostApplicationBuilder, string)"/>. A policy opts out of the WebSocket check
	/// with <see cref="CorsConfig.CheckWebSocketOrigin"/>.
	/// </remarks>
	public static IApplicationBuilder UseConfiguredCors(this IApplicationBuilder app) {

		if (app.ApplicationServices.GetService<ILoggerFactory>()?.CreateLogger("Cirreum.Cors") is { } logger) {
			var isDevelopment = app.ApplicationServices.GetService<IHostEnvironment>()?.IsDevelopment() is true;
			foreach (var (name, config, ignoredOrigins) in app.ApplicationServices.GetServices<ConfiguredCorsPolicy>()) {
				if (logger.IsEnabled(LogLevel.Information)) {
					LogPolicy(
						logger,
						name,
						string.Join(", ", config.Origins),
						string.Join(", ", config.Methods),
						string.Join(", ", config.Headers),
						string.Join(", ", config.ExposedHeaders),
						config.PreflightMaxAge?.ToString() ?? "not set",
						config.CheckWebSocketOrigin ? "on" : "off");
				}
				if (ignoredOrigins) {
					LogIgnoredOrigins(logger, name);
				}
				if (config.Origins.Count == 0) {
					LogNoOrigins(logger, name);
				}
				if (!isDevelopment && config.Origins.Where(CorsOrigin.IsLocal).ToArray() is { Length: > 0 } local) {
					LogLocalOrigins(logger, name, string.Join(", ", local));
				}
			}
		}

		return app.UseCors().UseMiddleware<WebSocketOriginMiddleware>();

	}

	[LoggerMessage(EventId = 1, Level = LogLevel.Information,
		Message = "CORS policy '{Policy}': origins [{Origins}], methods [{Methods}], headers [{Headers}], exposed headers [{ExposedHeaders}], preflight max age {PreflightMaxAge}, WebSocket origin check {WebSocketCheck}.")]
	private static partial void LogPolicy(
		ILogger logger, string policy, string origins, string methods, string headers, string exposedHeaders, string preflightMaxAge, string webSocketCheck);

	[LoggerMessage(EventId = 2, Level = LogLevel.Warning,
		Message = "CORS policy '{Policy}' allows any origin ('*'), so its other origins are ignored.")]
	private static partial void LogIgnoredOrigins(ILogger logger, string policy);

	[LoggerMessage(EventId = 3, Level = LogLevel.Warning,
		Message = "CORS policy '{Policy}' has no origins, so it allows no browser application from another origin.")]
	private static partial void LogNoOrigins(ILogger logger, string policy);

	[LoggerMessage(EventId = 4, Level = LogLevel.Warning,
		Message = "CORS policy '{Policy}' allows local origins outside Development: {Origins}. Lists in configuration merge by position; set 'Origins' to a single value to replace the whole list.")]
	private static partial void LogLocalOrigins(ILogger logger, string policy, string origins);

}
