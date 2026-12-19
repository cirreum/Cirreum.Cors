# Cirreum.Cors 2.0.0-preview.1 — a wrong origin stops the application

The first preview of Cirreum.Cors 2.0.0, the package's move to .NET 11.

## What's in this preview

**Targets `net11.0`.** `net10.0` applications stay on 1.x, which continues to be serviced.

**Origins are checked at startup.** A trailing slash or a stray space is removed. An origin that could never match
stops the application with an error that names it and its policy.

**Every policy allows the Cirreum app-name header.** Only the default policy did, so a Cirreum client could not call
through a named one.

**`"*"` in `headers` or `methods` means any.** The added header turned it into a list, in which browsers do not count
`*` as covering `Authorization`.

**A deployment can replace the whole list of origins.** Set `Origins` to a single value. Lists in configuration merge by
position, which can leave local origins allowed in production; that is now logged as a warning.

**WebSocket requests are checked too.** One from an origin the CORS policy does not allow is refused. Browsers do not apply
CORS to WebSockets. A policy can opt out with `checkWebSocketOrigin`.

**`RequireCors("Default")` finds the default policy.**

**Policies are logged**, instead of being written to the console.

## Compatibility

Breaking: see [MIGRATION-v2.md](MIGRATION-v2.md). This is a prerelease; the 2.0.0 surface may still change
before GA.

## See also

- [MIGRATION-v2.md](MIGRATION-v2.md)
- [CHANGELOG.md](CHANGELOG.md) — `[Unreleased]` collects every 2.0.0 change across the previews.
