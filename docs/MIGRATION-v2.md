# Cirreum.Cors v1 → v2 Migration

## Why v2

v2 is the package's move to .NET 11. It also stops an application at startup when an origin could never match,
instead of leaving the browser to block the calls, and applies the allowed origins to WebSocket requests.

## Breaking Changes — Find/Replace Table

| Removed or changed | Replace with |
|---|---|
| `net10.0` | `net11.0`. A `net10.0` application stays on 1.x. |
| `Policies` (`DefaultPolicyName`, `AllowAllPolicyName` and the others) | The policy's name as a string. No policy was registered under these names. |
| `CorsAssignedPolicy` | Nothing. It was never set, because the default policy is required. |
| WebSocket requests from any origin | Only from origins the CORS policy allows. `checkWebSocketOrigin: false` restores the old behavior. |
| `ArgumentException` for an HTTP origin | `InvalidOperationException` from `ConfigureCors()` |

## New Capabilities

| Capability | Use |
|---|---|
| `Origins` as a single value | Replaces the whole list in a deployment. |
| `checkWebSocketOrigin` | Whether a policy also applies to WebSocket requests. On by default. |
| `RequireCors("Default")` | Applies the `default` policy by name. |

## Migration Walkthrough

1. **Target `net11.0`** and use the .NET 11 SDK.
2. **Check every origin, including `Cirreum_CORS_ALLOWEDCLIENTS` in each environment.** One with a path, without
   `https://`, or with a `*` anywhere but at the start of the host used to be ignored. It now stops the application.
   Surrounding spaces and a trailing slash are removed, so an origin that was ignored for that reason now works.
3. **Look for the policies in the log.** They are no longer written to the console directly. The category is
   `Cirreum.Cors`, at `Information`.
4. **Check form endpoints that other origins post to.** .NET 11 rejects these by default. See "Form posts on .NET 11"
   in the README.

5. **Look for warnings about local origins.** They usually mean that a list in a deployment did not replace the one in
   `appsettings.json`. Set `Origins` to a single value.

6. **Check browser clients that open WebSockets**, SignalR included. Their origin must be in the CORS policy of the
   endpoint, or be the application's own. If a proxy changes the host name, add the public address to `origins`.
   Clients that are not browsers are not affected. A refused request is logged under
   `Cirreum.Cors.WebSocketOriginMiddleware`.

## What Didn't Change

- How `ConfigureCors` and `UseConfiguredCors` are called.
- The shape of the `Cirreum:Cors` section, and the required `default` policy.

## Downstream Package Impact

`Cirreum.Runtime.Server` moves to `net11.0` with its own major.
