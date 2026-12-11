# Meadowlark.Foundation.ServiceDefaults

What every service shares, in place of an Aspire ServiceDefaults project. Call `builder.AddServiceDefaults()` in each
host, API or worker:

- **OpenTelemetry.** Logs, metrics (ASP.NET Core, rate limiting included, HttpClient, runtime, and the Foundation
  packages' `Meadowlark.Foundation.*` meters: job passes, outbox deliveries and refused requests) and traces (the application's own source,
  ASP.NET Core and HttpClient), exported over OTLP when `OTEL_EXPORTER_OTLP_ENDPOINT` is set, as Aspire sets it. Add
  meters or sources of your own, by name or with a trailing `*`, in the settings below.
- **Health probes on a port of their own.** Set `Health__Port`; with none set there is no health server. It answers
  `/health/live`, which runs only checks tagged `live` (a `self` check is added), and `/health/ready`, which runs every
  check, including those the database and broker clients add, except those tagged `not-for-readiness`
  (`HealthEndpoints.NotForReadinessTag`). It answers with a status and one word, never what failed, and 404 to anything
  else. Never give the port to the ingress. Probes are left out of traces. A key in the `Health` section that no
  setting reads, or a port out of range, stops the host before it is built, naming every such mistake.
- **Service discovery** for every `HttpClient`.

It adds no resilience handler to HTTP clients: each typed client adds the retries its source allows.

## Changing the defaults

`AddServiceDefaults(configure)` takes the settings read from configuration as a `ServiceDefaultSettings` and uses what
`configure` returns, as `AddWebDefaults` does:

```csharp
builder.AddServiceDefaults(settings => settings with
{
    Meters = ["Orders.*"],
    ActivitySources = ["Orders import"],
});
```

`Health` holds the `Health` section's `HealthEndpointSettings`, which code may replace, such as to fix the port for a
host that has no configuration of its own. The baseline's meters and sources are always kept.

## Readiness without a connection

A service that can still do useful work while a connection is down, such as one that serves a static site beside its
API, can keep that connection's check out of `/health/ready`, so an outage does not take it out of rotation.
`/health/live` is unchanged: it never runs a connection's check.

Tag a check you register yourself:

```csharp
builder.Services.AddHealthChecks()
    .AddCheck<ReportsCheck>("reports", tags: [HealthEndpoints.NotForReadinessTag]);
```

Exclude a check another package registers, such as the one Aspire.Npgsql adds as `PostgreSql` (`PostgreSql_<name>` for
a keyed data source), by its name:

```csharp
builder.AddNpgsqlDataSource("catalog");
builder.Services.AddHealthChecks().ExcludeFromReadiness("PostgreSql");
```

It tags the check after every registration has run, so the order of the two calls does not matter. A name that matches
no check stops the process from starting, with the names of the checks there are, so a check renamed by an upgrade does
not slip back into readiness unnoticed. Every check without the tag counts, as before.

