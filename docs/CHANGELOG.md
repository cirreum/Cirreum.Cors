# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Breaking

- Targets `net11.0` only. `net10.0` applications stay on 1.x. See [MIGRATION-v2.md](MIGRATION-v2.md).
- An origin that could never match stops the application in `ConfigureCors()`: one with a path, without `https://`,
  or with a `*` anywhere but at the start of the host. It used to be ignored. An HTTP origin now throws
  `InvalidOperationException` instead of `ArgumentException`.
- `UseConfiguredCors()` refuses a WebSocket request (status 403) from an origin that the CORS policy of its endpoint does
  not allow. Browsers do not apply CORS to WebSockets. The application's own origin and requests without an `Origin`
  pass. Set `checkWebSocketOrigin` to `false` to opt out.
- Removed `Policies` and `CorsAssignedPolicy`, which had no effect.

### Added

- `Origins` may be a single value, separated by commas or semicolons. It replaces the list from every configuration
  source; lists merge by position.
- `CorsConfig.CheckWebSocketOrigin` (`checkWebSocketOrigin`) turns the new WebSocket check off for a policy.
- The `default` policy can be applied by name: `RequireCors("Default")`.
- Warnings at startup for a local origin outside Development and for a policy without origins.

### Changed

- The configured policies are logged under `Cirreum.Cors`. They were written to the console.

### Fixed

- Every policy allows the `X-Cirreum-App-Name` header. Only the default policy did.
- `"*"` in `headers` or `methods` allows any, also when other values are listed. The added header turned it into a
  list, in which browsers do not count `*` as covering `Authorization`.
- `HTTP://` in capitals no longer passes the HTTPS check.
- Surrounding spaces and a trailing slash are removed from an origin. It never matched with them.

## [1.1.0] - 2026-12-02

### Added

- `CorsConfig.PreflightMaxAge` (`preflightMaxAge` in configuration): how long a browser may
  cache a policy's preflight response, sent as `Access-Control-Max-Age`. Optional and per
  policy; when omitted the header is not sent, as before.
- First test project (`tests/Cirreum.Cors.Tests.slnx`).

### Changed

- README: documents preflight caching, and that the `default` section is registered as the
  ASP.NET Core default policy and so is not retrievable by its section name.
