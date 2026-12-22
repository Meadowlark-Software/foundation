# Meadowlark.Foundation.ServiceDefaults

Telemetry, health probes and service discovery for every service, in place of an Aspire ServiceDefaults project.

```csharp
builder.AddServiceDefaults();
```

Call it in each host, API or worker. It adds no resilience handler to HTTP clients: each typed client adds the retries
its source allows, as `AddSourceClient` in `Meadowlark.Foundation.Http` does.

## Telemetry

`AddServiceDefaults` exports logs, metrics and traces over OTLP when Aspire gives the service an endpoint, including the
Foundation packages' meters and spans, such as one for each pass of a scheduled job. `ServiceDefaultSettings` adds the
service's own meters and activity sources:

```csharp
builder.AddServiceDefaults(settings => settings with
{
    Meters = ["Orders.*"],
    ActivitySources = ["Orders import"],
});
```

## Health probes

`AddServiceDefaults` binds `Health` to `HealthEndpointSettings`, whose port starts a health server apart from the
service's own. It serves the liveness and readiness probes at the paths in `HealthEndpoints`, which
`WithHealthProbes` in `Meadowlark.Foundation.AppHost` points the platform at.

```shell
Health__Port=8081
```

## Readiness without a connection

A service that can still do useful work while a connection is down, such as one that serves a static site beside its
API, can keep that connection's check out of readiness, so an outage does not take it out of rotation. Tag a check you
register with `HealthEndpoints.NotForReadinessTag`, or exclude one another package registers by name:

```csharp
builder.Services.AddHealthChecks()
    .AddCheck<ReportsCheck>("reports", tags: [HealthEndpoints.NotForReadinessTag]);

builder.AddNpgsqlDataSource("catalog");
builder.Services.AddHealthChecks().ExcludeFromReadiness("PostgreSql");
```
