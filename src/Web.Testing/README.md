# Meadowlark.Foundation.Web.Testing

A web site on a loopback port of its own, for tests that send real HTTP through a service's whole pipeline.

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
