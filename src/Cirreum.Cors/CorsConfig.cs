namespace Cirreum.Cors;
/// <summary>
/// Configuration for CORS (Cross-Origin Resource Sharing) policies.
/// </summary>
/// <remarks>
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
public class CorsConfig {
	/// <summary>
	/// List of allowed origins. Use ["*"] to allow any origin.
	/// For subdomain wildcards, use format "https://*.domain.com".
	/// All non-wildcard origins must use HTTPS.
	/// In configuration this may also be a single value, separated by commas or semicolons, which replaces the list
	/// from every configuration source.
	/// </summary>
	public List<string> Origins { get; set; } = [];

	/// <summary>
	/// List of allowed HTTP methods (e.g., ["GET", "POST", "PUT", "DELETE"]).
	/// Case-sensitive and should be uppercase.
	/// </summary>
	public List<string> Methods { get; set; } = [];

	/// <summary>
	/// List of allowed request headers that clients can send.
	/// Common values include "Authorization", "Content-Type", "Accept".
	/// </summary>
	public List<string> Headers { get; set; } = [];

	/// <summary>
	/// List of headers that should be exposed to the client browser.
	/// These are response headers that the browser should make visible to client-side code.
	/// </summary>
	public List<string> ExposedHeaders { get; set; } = [];

	/// <summary>
	/// How long a browser may cache the response to a preflight request, sent as the
	/// <c>Access-Control-Max-Age</c> header. When <see langword="null"/>, the header is not sent
	/// and the browser applies its own default.
	/// </summary>
	public TimeSpan? PreflightMaxAge { get; set; }

	/// <summary>
	/// Whether a WebSocket request is refused (status 403) when its origin is neither allowed by this policy nor the
	/// application's own. Browsers do not apply CORS to WebSockets. Defaults to <see langword="true"/>.
	/// </summary>
	public bool CheckWebSocketOrigin { get; set; } = true;
}