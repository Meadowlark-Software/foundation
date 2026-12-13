# Meadowlark.Foundation.Web.Testing

A web site on a loopback port of its own, for tests that send real HTTP through a service's whole pipeline, and an API
site that runs a slice's endpoints behind the same defaults, with a test sign-in.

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

- The site runs Kestrel, not an in-memory test server, so what the pipeline does with connections, addresses and
  headers is what production does. Each site takes a free port, so tests run in parallel.
- It runs as `Production` unless `Environment` says otherwise, with `Settings` over the configuration, and
  `AllowedHosts` set to `127.0.0.1;localhost`, the names its clients reach it by, unless `Settings` sets it.
- It checks every registration when it is built, and refuses a scoped service resolved from the root, in every
  environment. ASP.NET does both only in `Development`, which an IDE sets and the command line does not, so a missing
  service fails on every machine alike. A `UseDefaultServiceProvider` call in `Register` replaces these options.
- Its data protection keys are its own and go with it, rather than being kept in the home directory of whoever runs the
  tests, unless `Register` keeps them elsewhere, such as with `AddPostgresDataProtection`. Two sites that must read each
  other's sessions are given the same keys, such as one `EphemeralDataProtectionProvider` registered in both as
  `IDataProtectionProvider`.
- `Logs` is a `FakeLogCollector` from `Microsoft.Extensions.Diagnostics.Testing`, holding everything the site logs from
  `Information` up; nothing is written out.
- `Client` sends relative requests to the site and keeps no cookies, so each test carries the ones it means to.
- `ClientKeepingCookies()` gives a client that keeps the cookies the site sets and sends them back, as a browser does,
  Secure ones included: a browser counts `localhost` as secure, but .NET's cookie container would drop a Secure cookie,
  such as the session's, over a test's plain HTTP. It keeps and sends them only for a loopback address, so none leaves
  the machine, and forgets one the site clears or whose `Expires` is past. It follows no redirects, so a test sees each as it is answered. Each
  call gives a client of its own, for a person of its own, and the site disposes it. `new LoopbackCookies()` is the
  handler, for a client of a test's own, and `cookies["__Host-session"]` reads what it kept.
- `WebRoot` serves static files from any file provider, such as a client build embedded in the test assembly.

## ApiSite

A slice's endpoint tests run its endpoints behind `UseWebDefaults` from `Meadowlark.Foundation.Web`, as the service
does, signed in as whoever the test says:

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

- It is a `LoopbackSite`, with the same `Settings`, `Environment`, `Logs` and `Services`, that registers
  `AddWebDefaults`, a test sign-in and the fallback policy `AddCookieSignIn` sets, so every endpoint needs a signed-in
  person unless it allows anonymous requests; then `Register`. It takes `UseWebDefaults` without the client's files,
  with `Prefix`, `api` unless set, as the API's prefix, so the answers carry the API's content security policy and
  `Cache-Control: private, no-store`, and `Map` maps the endpoints under `Prefix`. The endpoints thus run behind the cross-site guard,
  the security headers, the problem answers and the rate limits, as in the service.
- `Web` and `Pipeline` change the web defaults and the pipeline as the service's own `AddWebDefaults(configure)` and
  `UseWebDefaults(pipeline)` do, so a test runs what production runs, such as
  `Web = web => web with { ServiceUnavailableExceptions = [typeof(TimeoutException)] }` or
  `Pipeline = pipeline => pipeline with { CompressApi = true }`.
- `ClientSignedInAs(key, name, roles)` gives a client whose requests come from the person with that `NameIdentifier`
  and `Name`, and those `Role` claims, beside any `AddPersonRoles` in `Register` gives them; any may be left out but
  not both the key and the name, and a name need not be ASCII. `ClientSignedInWithClaims(claims, key, name, roles)`
  gives the person other claims too, such as an id of the app's own that its endpoints read. `Client` sends requests from no one, which an endpoint
  that needs a person answers 401, and `ClientKeepingCookies()` is a `LoopbackSite`'s, for a test of a sign-in of the
  service's own. The site disposes the clients it gave.
- `Register` adds no sign-in of its own, such as `AddCookieSignIn`, which would replace the test's. The site registers
  an `IPersonSignOuts` that records whom an endpoint signs out everywhere, in `SignedOutEverywhere`, in place of the
  sessions a service ends.
- Its clients send no `Sec-Fetch-Site`, which the cross-site guard lets through as it does any caller that is not a
  browser. A test of a cross-site refusal sets the header on its request, such as `Sec-Fetch-Site: cross-site`.

## The kept OpenAPI document

The document a service keeps for its client's generated types (`csharp 27`) is checked against the one the API serves:

```csharp
[Fact]
public async Task TheKeptApiDocumentIsTheOneTheApiServes() =>
    await KeptOpenApiDocument.AssertServedAsync(site.Client, Path.Combine(repositoryRoot, "openapi", "orders-api.json"), cancellationToken);
```

- It asks for `/openapi/v1.json`, where `MapOpenApi` serves it, or the address given. When the document differs from
  the kept one, or none is kept, it writes the served one there and throws `OpenApiDocumentChangedException`, so the
  test fails once, the next run passes, and the change shows in review beside the code that made it.
- Line endings are compared as `\n`, with one at the end, so a checkout that writes `\r\n` still matches.
- `AssertMadeAsync(app.Services, keptPath, cancellationToken)` makes the document from an app that is built but not
  started, in the OpenAPI version its options give, for a host that cannot start in a test, such as one that needs its
  message bus. Routing must know the endpoints: `app.UseEndpoints(_ => { })` after mapping them does it.
