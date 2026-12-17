# Meadowlark.Foundation.Web.Testing

Test helpers that send real HTTP through a service's whole pipeline: a web site on its own loopback port, an API site
that runs a slice's endpoints behind the web defaults with a test sign-in, and a check of the kept OpenAPI document.

## LoopbackSite

```csharp
await using var site = new LoopbackSite(new LoopbackSiteOptions
{
    Settings = new Dictionary<string, string?> { ["RateLimits:PermitsPerMinute"] = "3" },
    Register = builder =>
    {
        builder.AddWebDefaults();
        builder.AddOrders();
    },
    Pipeline = app => app.UseOrders(),
});
await site.StartAsync(cancellationToken);

using var response = await site.Client.GetAsync("/api/orders", cancellationToken);

Assert.Contains(site.Logs.GetSnapshot(), logged => logged.Level == LogLevel.Warning);
```

- The site runs Kestrel, not an in-memory test server, so the pipeline handles connections, addresses and headers as in
  production. Each site takes a free port, so tests can run in parallel.
- It runs as `Production` unless `Environment` says otherwise, with `Settings` over the configuration. `AllowedHosts` is
  `127.0.0.1;localhost`, the names its clients use, unless `Settings` sets it.
- It validates every registration on build, and rejects a scoped service resolved from the root, in every environment.
  ASP.NET does both only in `Development`, which an IDE sets and the command line does not, so a missing service fails
  on every machine alike. A `UseDefaultServiceProvider` call in `Register` replaces these options.
- Its data protection keys are kept in memory for the site's lifetime, not in the home directory of whoever runs the
  tests, unless `Register` stores them elsewhere, such as with `AddPostgresDataProtection`. Two sites that must read
  each other's sessions need the same keys, such as one `EphemeralDataProtectionProvider` registered in both as
  `IDataProtectionProvider`.
- `Logs` is a `FakeLogCollector` from `Microsoft.Extensions.Diagnostics.Testing` that holds everything the site logs
  from `Information` up; nothing is written out.
- `Client` sends relative requests to the site and keeps no cookies, so each test sends the ones it means to.
- `ClientKeepingCookies()` creates a client that keeps the cookies the site sets and sends them back, as a browser does,
  including Secure ones: a browser treats `localhost` as secure, but .NET's cookie container drops a Secure cookie, such
  as the session's, over a test's plain HTTP. It keeps and sends cookies only for a loopback address, so none leaves the
  machine, and removes one the site clears or whose `Expires` is past. It follows no redirects, so a test sees each
  response. Each call creates a new client, for a different person, and the site disposes it. Use
  `new LoopbackCookies()` as the handler of a test's own client; `cookies["__Host-session"]` reads a kept cookie.
- `WebRoot` serves static files from any file provider, such as a client build embedded in the test assembly.

## ApiSite

An `ApiSite` runs a slice's endpoints behind `UseWebDefaults` from `Meadowlark.Foundation.Web`, as the service does,
signed in as whoever the test says:

```csharp
await using var site = new ApiSite(new ApiSiteOptions
{
    Register = builder => builder.Services.AddSingleton(notes),
    Map = api => api.MapNotes(),
});
await site.StartAsync(cancellationToken);

var ada = site.ClientSignedInAs(key: "4f1c2a9e", name: "Ada");
using var created = await ada.PostAsJsonAsync("/api/notes", new NewNote { Text = "Buy milk" }, cancellationToken);
using var refused = await site.Client.GetAsync("/api/notes", cancellationToken);
```

- It is a `LoopbackSite`, with the same `Settings`, `Environment`, `Logs` and `Services`. It registers `AddWebDefaults`,
  a test sign-in and the fallback policy `AddCookieSignIn` sets, so every endpoint requires a signed-in person unless it
  allows anonymous requests, then `Register`. It runs `UseWebDefaults` without the client's files, with `Prefix` (`api`
  by default) as the API's prefix, so responses carry the API's content security policy and
  `Cache-Control: private, no-store`, and `Map` maps the endpoints under `Prefix`. So the endpoints run behind the
  cross-site guard, the security headers, the problem responses and the rate limits, as in the service.
- `Web` and `Pipeline` change the web defaults and the pipeline as the service's own `AddWebDefaults(configure)` and
  `UseWebDefaults(pipeline)` do, so a test runs what production runs, such as
  `Web = web => web with { ServiceUnavailableExceptions = [typeof(TimeoutException)] }` or
  `Pipeline = pipeline => pipeline with { CompressApi = true }`.
- `ClientSignedInAs(key, name, roles)` creates a client whose requests come from the person with that `NameIdentifier`
  and `Name`, and those `Role` claims, in addition to any that `AddPersonRoles` in `Register` gives them. Any may be
  omitted, but not both the key and the name, and a name need not be ASCII.
  `ClientSignedInWithClaims(claims, key, name, roles)` adds other claims, such as an app-specific ID that its endpoints
  read. `Client` sends requests from no one, which an endpoint that requires a person rejects with 401.
  `ClientKeepingCookies()` is the `LoopbackSite` one, to test a service's own sign-in. The site disposes the clients it
  creates.
- Do not register another sign-in in `Register`, such as `AddCookieSignIn`; it would replace the test's. The site
  registers an `IPersonSignOuts` that records whom an endpoint signs out everywhere, in `SignedOutEverywhere`, in place
  of the sessions a service ends.
- Its clients send no `Sec-Fetch-Site` header, which the cross-site guard allows, as it does any caller that is not a
  browser. A test of a cross-site rejection sets the header on its request, such as `Sec-Fetch-Site: cross-site`.

## The kept OpenAPI document

`KeptOpenApiDocument` checks the document a service keeps for its client's generated types against the one the API
serves:

```csharp
[Fact]
public async Task TheKeptApiDocumentIsTheOneTheApiServes() =>
    await KeptOpenApiDocument.AssertServedAsync(site.Client, Path.Combine(repositoryRoot, "openapi", "orders-api.json"), cancellationToken);
```

- `AssertServedAsync` requests `/openapi/v1.json`, where `MapOpenApi` serves it, or the address given. If the document
  differs from the kept one, or none is kept, it writes the served one there and throws
  `OpenApiDocumentChangedException`, so the test fails once, the next run passes, and the change shows in review beside
  the code that caused it.
- Line endings are compared as `\n`, with one at the end, so a checkout that writes `\r\n` still matches.
- `AssertMadeAsync(app.Services, keptPath, cancellationToken)` generates the document from an app that is built but not
  started, in the OpenAPI version its options specify, for a host that cannot start in a test, such as one that needs
  its message bus. Routing must know the endpoints: call `app.UseEndpoints(_ => { })` after mapping them.
