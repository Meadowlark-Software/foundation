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
- It runs as `Production` unless `Environment` says otherwise, with `Settings` over the configuration.
- It checks every registration when it is built, and refuses a scoped service resolved from the root, in every
  environment. ASP.NET does both only in `Development`, which an IDE sets and the command line does not, so a missing
  service fails on every machine alike. A `UseDefaultServiceProvider` call in `Register` replaces these options.
- `Logs` is a `FakeLogCollector` from `Microsoft.Extensions.Diagnostics.Testing`, holding everything the site logs from
  `Information` up; nothing is written out.
- `Client` sends relative requests to the site and keeps no cookies, so each test carries the ones it means to.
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
  and `Map` maps the endpoints under `Prefix`, `api` unless set. The endpoints thus run behind the cross-site guard,
  the security headers, the problem answers and the rate limits, as in the service.
- `ClientSignedInAs(key, name, roles)` gives a client whose requests come from the person with that `NameIdentifier`
  and `Name`, and those `Role` claims, beside any `AddPersonRoles` in `Register` gives them; any may be left out but
  not both the key and the name, and a name need not be ASCII. `Client` sends requests from no one, which an endpoint
  that needs a person answers 401. The site disposes the clients it gave.
- `Register` adds no sign-in of its own, such as `AddCookieSignIn`, which would replace the test's.
- Its clients send no `Sec-Fetch-Site`, which the cross-site guard lets through as it does any caller that is not a
  browser. A test of a cross-site refusal sets the header on its request, such as `Sec-Fetch-Site: cross-site`.
