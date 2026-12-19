namespace Cirreum.Cors;

/// <summary>
/// Tidies a configured origin and rejects one that no browser could ever send.
/// </summary>
internal static class CorsOrigin {

	/// <summary>Any origin.</summary>
	internal const string Any = "*";

	private const string Https = "https://";
	private const string AnySubdomain = "*.";

	/// <summary>
	/// Whether the origin is on the machine of whoever runs the browser.
	/// </summary>
	/// <param name="origin">A normalized origin.</param>
	internal static bool IsLocal(string origin) =>
		origin != Any
		&& Uri.TryCreate(origin.Replace(AnySubdomain, "any.", StringComparison.Ordinal), UriKind.Absolute, out var uri)
		&& (uri.IsLoopback || uri.Host.EndsWith(".localhost", StringComparison.OrdinalIgnoreCase));

	/// <summary>
	/// Removes surrounding spaces and one trailing slash, and writes the scheme in lower case.
	/// </summary>
	/// <param name="origin">The origin as configured.</param>
	/// <param name="policyName">The policy it belongs to, for the error.</param>
	/// <exception cref="InvalidOperationException">The origin is not <c>*</c>, <c>https://host[:port]</c> or
	/// <c>https://*.host[:port]</c>.</exception>
	internal static string Normalize(string? origin, string policyName) {

		var value = origin?.Trim() ?? "";
		if (value == Any) {
			return value;
		}

		if (value.StartsWith(Https, StringComparison.OrdinalIgnoreCase)) {
			var authority = value[Https.Length..];
			if (authority.EndsWith('/')) {
				authority = authority[..^1];
			}

			var host = authority.StartsWith(AnySubdomain, StringComparison.Ordinal)
				? authority[AnySubdomain.Length..]
				: authority;
			if (host.IndexOfAny(['*', '/', '\\', '?', '#', '@', ',', ';', ' ']) < 0
				&& Uri.TryCreate(Https + host, UriKind.Absolute, out _)) {
				return Https + authority;
			}
		}

		throw new InvalidOperationException(
			$"The origin '{value}' of CORS policy '{policyName}' can never match. Use '*', 'https://host[:port]' or " +
			"'https://*.host[:port]', with no path. Origins other than '*' must use HTTPS.");
	}

}
