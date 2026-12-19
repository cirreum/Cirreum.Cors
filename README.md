# Cirreum.Cors

[![NuGet Version](https://img.shields.io/nuget/v/Cirreum.Cors.svg?style=flat-square)](https://www.nuget.org/packages/Cirreum.Cors/)
[![NuGet Downloads](https://img.shields.io/nuget/dt/Cirreum.Cors.svg?style=flat-square)](https://www.nuget.org/packages/Cirreum.Cors/)
[![GitHub Release](https://img.shields.io/github/v/release/cirreum/Cirreum.Cors?style=flat-square)](https://github.com/cirreum/Cirreum.Cors/releases)
[![.NET](https://img.shields.io/badge/.NET-11.0-003D8F?style=flat-square)](https://dotnet.microsoft.com/)

A flexible and secure CORS (Cross-Origin Resource Sharing) configuration library for ASP.NET Core applications. This library provides a configuration-driven approach to managing CORS policies with built-in security validations and automatic header management.

## Features

- **Configuration-driven**: Define CORS policies in `appsettings.json`
- **Multiple named policies**: Support for multiple CORS policies in a single application
- **Security validations**: An origin that is not HTTPS, or could never match, stops the application at startup
- **Wildcard subdomain support**: Built-in support for subdomain wildcards (e.g., `https://*.example.com`)
- **Automatic header injection**: Adds `X-Cirreum-App-Name` to every policy
- **Logged at startup**: Each policy is written to the log as the application starts, with a warning for local origins outside Development
- **WebSocket origin check**: Refuses WebSocket requests from origins the CORS policy does not allow

## Installation

```bash
dotnet add package Cirreum.Cors
```

## Quick Start

### 1. Configure CORS in appsettings.json

```json
{
  "Cirreum": {
    "Cors": {
      "default": {
        "origins": ["https://*.mycompany.com", "https://app.mycompany.com"],
        "methods": ["GET", "POST", "PUT", "DELETE"],
        "headers": ["Authorization", "Content-Type"],
        "exposedHeaders": ["Content-Disposition"]
      }
    }
  }
}
```

### 2. Add CORS to your application

```csharp
using Microsoft.AspNetCore.Hosting;

var builder = WebApplication.CreateBuilder(args);

// Configure CORS from appsettings.json
builder.ConfigureCors();

var app = builder.Build();

// Use the configured CORS policy
app.UseConfiguredCors();

app.Run();
```

## Configuration

### Basic Configuration Structure

The CORS configuration is defined under the `Cirreum:Cors` section in your `appsettings.json`. Each key represents a named policy. The `default` policy is required:

```json
{
  "Cirreum": {
    "Cors": {
      "policy-name": {
        "origins": ["array of allowed origins"],
        "methods": ["array of allowed HTTP methods"],
        "headers": ["array of allowed headers"],
        "exposedHeaders": ["array of headers to expose to client"]
      }
    }
  }
}
```

### Configuration Properties

| Property | Type | Description | Example |
|----------|------|-------------|---------|
| `origins` | `string[]` | List of allowed origins. Use `["*"]` for any origin, `https://*.domain.com` for subdomain wildcards | `["https://app.example.com", "https://*.api.example.com"]` |
| `methods` | `string[]` | Allowed HTTP methods (case-sensitive, uppercase), or `["*"]` for any | `["GET", "POST", "PUT", "DELETE"]` |
| `headers` | `string[]` | Request headers that clients can send, or `["*"]` for any | `["Authorization", "Content-Type"]` |
| `exposedHeaders` | `string[]` | Response headers exposed to client-side code | `["Content-Disposition", "X-Total-Count"]` |
| `preflightMaxAge` | `TimeSpan` | Optional. How long a browser may cache a preflight response (`Access-Control-Max-Age`). Omitted means the header is not sent | `"01:00:00"` |
| `checkWebSocketOrigin` | `bool` | Optional. Whether WebSocket requests from other origins are refused. Defaults to `true` | `false` |

### Preflight caching

A browser sends an `OPTIONS` preflight ahead of a cross-origin request that carries an
`Authorization` header, and caches the answer only for as long as `Access-Control-Max-Age`
allows. Without the header the cache lasts about five seconds, so a client that calls the API
every few seconds preflights nearly every request. Set `preflightMaxAge` to let the browser
reuse the answer:

```json
{
  "Cirreum": {
    "Cors": {
      "default": {
        "origins": ["https://app.mycompany.com"],
        "methods": ["GET", "POST"],
        "headers": ["Authorization", "Content-Type"],
        "preflightMaxAge": "01:00:00"
      }
    }
  }
}
```

Browsers cap the value: Chrome and Edge honour at most two hours, Firefox twenty-four.

### Setting the origins of a deployment

.NET configuration merges a list by position. If `appsettings.json` lists four origins and the deployment sets
`Cirreum__Cors__Default__Origins__0` and `__1`, the other two stay allowed. To replace the whole list, set `Origins` to a
single value, separated by commas or semicolons:

```text
Cirreum__Cors__Default__Origins = https://a.example.com;https://b.example.com
```

This works for every policy and from every configuration source, and wins over any list. Keep local origins in
`appsettings.Development.json`; one that is allowed outside Development is logged as a warning, and so is a policy
without origins.

The environment variable `Cirreum_CORS_ALLOWEDCLIENTS` does the same for the `default` policy only, and wins over both.
Its name is case-sensitive on Linux.
### Multiple Policies Example

```json
{
  "Cirreum": {
    "Cors": {
      "default": {
        "origins": ["https://*.mycompany.com"],
        "methods": ["GET", "POST", "PUT", "DELETE"],
        "headers": ["Authorization", "Content-Type"],
        "exposedHeaders": ["Content-Disposition"]
      },
      "public-api": {
        "origins": ["*"],
        "methods": ["GET"],
        "headers": ["Authorization"],
        "exposedHeaders": []
      },
      "admin-panel": {
        "origins": ["https://admin.mycompany.com"],
        "methods": ["GET", "POST", "PUT", "DELETE", "PATCH"],
        "headers": ["Authorization", "Content-Type", "X-Admin-Token"],
        "exposedHeaders": ["X-Rate-Limit-Remaining"]
      }
    }
  }
}
```

## Usage Patterns

### Using Specific Named Policies

`UseConfiguredCors()` applies the `default` policy to every endpoint that does not name another:

```csharp
app.MapGet("/catalog", GetCatalog).RequireCors("public-api");
```

The `default` section is the ASP.NET Core default policy, so `UseCors()` finds it, and so does `RequireCors("Default")`.

### WebSockets

Browsers do not apply CORS to WebSockets, so `UseConfiguredCors()` checks them itself. A WebSocket request from an
origin that the CORS policy of the endpoint does not allow is refused with status 403. These pass:

- an origin the policy allows, wildcard subdomains included
- the application's own origin
- a request without an `Origin` header, which does not come from a browser

Ordinary HTTP requests, such as webhooks, are not affected. If a proxy changes the host name, the application does not
recognize its own public address: add that address to `origins`.

To turn the check off for a policy, set `checkWebSocketOrigin` to `false`, in `appsettings.json` or in the environment:

```text
Cirreum__Cors__Default__CheckWebSocketOrigin = false
```

ASP.NET Core's `WebSocketOptions.AllowedOrigins` compares exactly and does not understand `https://*.example.com`.
## Security Features

### HTTPS Enforcement

An origin must be `*`, `https://host[:port]` or `https://*.host[:port]`. Surrounding spaces and a trailing slash are
removed. Anything else stops the application at startup, because a browser would never send it:

```json
// ✅ Valid configurations
{
  "origins": ["*"] // Wildcard allowed
}

{
  "origins": ["https://api.example.com"] // HTTPS required
}

// ❌ Invalid - will throw exception
{
  "origins": ["http://api.example.com"] // HTTP not allowed for specific origins
}
{
  "origins": ["https://example.com/portal"] // An origin has no path
}
```

### Wildcard Origin Handling

When `"*"` is present in the origins array, all other origins are ignored:

```json
{
  "origins": ["*", "https://example.com", "https://api.example.com"]
  // Only "*" will be used, others are ignored with a warning
}
```

### Automatic Header Injection

The library adds the `X-Cirreum-App-Name` header to every policy, because every Cirreum client sends it.

## Form posts on .NET 11

.NET 11 rejects a form post from another origin by default. A CORS policy from this package does not change that,
because it does not allow credentials. If such an endpoint is protected by a bearer token and not by a cookie, opt out with
`.DisableAntiforgery()`. Endpoints that read JSON are not affected.

## Advanced Usage

### Wildcard Subdomain Support

The library supports subdomain wildcards:

```json
{
  "origins": ["https://*.api.example.com"]
  // Allows: https://v1.api.example.com, https://v2.api.example.com, etc.
}
```

## Requirements

- **.NET 11** and ASP.NET Core
- **Configuration section**: Requires `Cirreum:Cors` section in configuration

## Error Handling

The library provides clear error messages for common configuration issues:

- **Missing configuration**: Throws `InvalidOperationException` if `Cirreum:Cors` section is missing
- **No default policy**: Throws `InvalidOperationException` if no "Default" policy is configured
- **Origins**: Throws `InvalidOperationException` naming the origin and its policy when the origin can never match

## Contributing

This package is part of the Cirreum ecosystem. Follow the established patterns when contributing new features or provider implementations.

---

For more information about CORS in ASP.NET Core, see the [official Microsoft documentation](https://docs.microsoft.com/en-us/aspnet/core/security/cors).