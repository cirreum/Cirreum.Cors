namespace Cirreum.Cors;

/// <summary>
/// A policy as it was registered, kept for logging once the application has a logger and for the WebSocket check.
/// </summary>
internal sealed record ConfiguredCorsPolicy(string Name, CorsConfig Config, bool IgnoredOrigins) {

	/// <summary>The name of the policy that applies when an endpoint names none.</summary>
	internal const string Default = "Default";

	/// <summary>Whether this is that policy. Configuration does not distinguish case.</summary>
	internal bool IsDefault => this.Name.Equals(Default, StringComparison.OrdinalIgnoreCase);

}
