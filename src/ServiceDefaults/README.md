# Meadowlark.Foundation.ServiceDefaults

Use this package to add telemetry, health probes, and service discovery to every service, in place of an Aspire
ServiceDefaults project.

```csharp
builder.AddServiceDefaults();
```

Call it in each API or worker host. It adds no resilience handler to HTTP clients; to register a typed client with
retries, use `AddSourceClient` in `Meadowlark.Foundation.Http`.

## Telemetry

`AddServiceDefaults` exports logs, metrics, and traces over OTLP when an endpoint is set, as Aspire does, including
those of the Foundation packages. Use `ServiceDefaultSettings` to add the service's own meters and activity sources:

```csharp
builder.AddServiceDefaults(settings => settings with
{
    Meters = ["Orders.*"],
    ActivitySources = ["Orders import"],
});
```

If a path holds a secret, such as a private calendar feed at `/api/calendar/{token}`, list the part before the secret in
`SecretPaths`. Exported logs and traces then show `/api/calendar/[secret]`.

```csharp
builder.AddServiceDefaults(settings => settings with { SecretPaths = ["/api/calendar"] });
```

## Health probes

`AddServiceDefaults` binds `Health` to `HealthEndpointSettings`. Set its port to serve the liveness and readiness probes
from a separate server, at the paths in `HealthEndpoints`. To configure the platform to call them, use
`WithHealthProbes` in `Meadowlark.Foundation.AppHost`.

```shell
Health__Port=8081
```

## Readiness without a connection

If a service can work without a connection, exclude the connection's check from readiness, so that an outage does not
take the service out of rotation. Tag a check you register with `HealthEndpoints.NotForReadinessTag`, or exclude one
that another package registers by name:

```csharp
builder.Services.AddHealthChecks()
    .AddCheck<ReportsCheck>("reports", tags: [HealthEndpoints.NotForReadinessTag]);

builder.AddNpgsqlDataSource("catalog");
builder.Services.AddHealthChecks().ExcludeFromReadiness("PostgreSql");
```
