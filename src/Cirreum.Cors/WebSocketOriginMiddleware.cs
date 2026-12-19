namespace Cirreum.Cors;

using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.Logging;

/// <summary>
/// Refuses a WebSocket request from an origin that the CORS policy of its endpoint does not allow. Browsers do not
/// apply CORS to WebSockets, so the CORS middleware alone lets such a request through.
/// </summary>
internal sealed partial class WebSocketOriginMiddleware(
	RequestDelegate next,
	ICorsPolicyProvider policies,
	IEnumerable<ConfiguredCorsPolicy> configured,
	ILogger<WebSocketOriginMiddleware> logger
) {

	// The names under which a policy that opted out can be applied.
	private readonly HashSet<string> _unchecked = [.. configured
		.Where(policy => !policy.Config.CheckWebSocketOrigin)
		.SelectMany<ConfiguredCorsPolicy, string>(policy => policy.IsDefault ? [policy.Name, ConfiguredCorsPolicy.Default] : [policy.Name])];

	public async Task InvokeAsync(HttpContext context) {

		// Only browsers send an Origin, and they always do.
		var origin = context.Request.Headers.Origin;
		if (origin.Count == 0
			|| !IsWebSocketRequest(context)
			|| (origin.Count == 1 && origin[0] is { } value
				&& (IsSameOrigin(context.Request, value) || await this.IsAllowedAsync(context, value)))) {
			await next(context);
			return;
		}

		LogRefused(logger, origin.ToString(), context.Request.Path);
		context.Response.StatusCode = StatusCodes.Status403Forbidden;
	}

	// HTTP/1.1 asks for an upgrade; HTTP/2 and later use an extended CONNECT.
	private static bool IsWebSocketRequest(HttpContext context) =>
		context.Features.Get<IHttpExtendedConnectFeature>() is { IsExtendedConnect: true } connect
			? string.Equals(connect.Protocol, "websocket", StringComparison.OrdinalIgnoreCase)
			: context.Request.Headers.GetCommaSeparatedValues("Upgrade")
				.Contains("websocket", StringComparer.OrdinalIgnoreCase);

	// Behind a proxy that ends TLS the application may see http while the browser is on https. The https origin of the
	// same host is at least as trustworthy, so it counts as the same.
	private static bool IsSameOrigin(HttpRequest request, string origin) =>
		Uri.TryCreate(origin, UriKind.Absolute, out var from)
		&& (from.Scheme == request.Scheme || from.Scheme == Uri.UriSchemeHttps)
		&& Uri.TryCreate($"{from.Scheme}://{request.Host}", UriKind.Absolute, out var to)
		&& Uri.Compare(from, to, UriComponents.SchemeAndServer, UriFormat.Unescaped, StringComparison.OrdinalIgnoreCase) == 0;

	// Finds the policy the way the CORS middleware does: the endpoint's own, otherwise the default.
	private async Task<bool> IsAllowedAsync(HttpContext context, string origin) {
		CorsPolicy? policy;
		switch (context.GetEndpoint()?.Metadata.GetMetadata<ICorsMetadata>()) {
			case IDisableCorsAttribute:
				return false;
			case ICorsPolicyMetadata inline:
				policy = inline.Policy;
				break;
			case var metadata:
				var name = (metadata as IEnableCorsAttribute)?.PolicyName;
				if (this._unchecked.Contains(name ?? ConfiguredCorsPolicy.Default)) {
					return true;
				}
				policy = await policies.GetPolicyAsync(context, name);
				break;
		}
		return policy is not null && (policy.AllowAnyOrigin || policy.IsOriginAllowed(origin));
	}

	[LoggerMessage(EventId = 1, Level = LogLevel.Information,
		Message = "Refused a WebSocket request to '{Path}' from origin '{Origin}', which the CORS policy does not allow.")]
	private static partial void LogRefused(ILogger logger, string origin, string path);

}
