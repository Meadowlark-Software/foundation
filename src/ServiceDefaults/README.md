# Meadowlark.Foundation.ServiceDefaults

Telemetry, health probes, and service discovery for every service, in place of an Aspire ServiceDefaults project.

Call `AddServiceDefaults` in each host, API, or worker:

```csharp
builder.AddServiceDefaults();
```

It adds no resilience handler to HTTP clients: each typed client adds the retries its source allows.

## OpenTelemetry

Logs, metrics, and traces are exported over OTLP when `OTEL_EXPORTER_OTLP_ENDPOINT` is set, as Aspire sets it.

- **Metrics:** ASP.NET Core (including rate limiting), HttpClient, the runtime, Npgsql, and the Foundation packages'
  `Meadowlark.Foundation.*` meters.
- **Traces:** the source named after the application, Npgsql, ASP.NET Core, and HttpClient. Health probes are not
  traced.

## Health probes

Set `Health__Port` to start a health server on its own port; with no port set there is none. Never expose the port to
the ingress.

- `/health/live` runs only checks tagged `live`, including the `self` check this package adds.
- `/health/ready` runs every check, including those the database and broker clients add, except those tagged
  `HealthEndpoints.NotForReadinessTag`.

Each answers with a status code and a single word, never what failed, and any other path returns 404. A key in the
`Health` section that no setting reads, or a port out of range, stops the host before it is built.

## Changing the defaults

`AddServiceDefaults(configure)` receives the settings read from configuration as a `ServiceDefaultSettings` and uses the
settings it returns:

```csharp
builder.AddServiceDefaults(settings => settings with
{
    Meters = ["Orders.*"],
    ActivitySources = ["Orders import"],
});
```

Meter and source names can end with a `*` wildcard. `Health` holds the `HealthEndpointSettings`, which code can
replace, such as to set the port for a host with no configuration of its own. The baseline meters and sources are always
kept.

## Readiness without a connection

A service that can still do useful work while a connection is down, such as one that serves a static site beside its
API, can exclude that connection's check from `/health/ready`, so an outage does not take it out of rotation.

Tag a check you register yourself:

```csharp
builder.Services.AddHealthChecks()
    .AddCheck<ReportsCheck>("reports", tags: [HealthEndpoints.NotForReadinessTag]);
```

Exclude a check another package registers by its name, such as `PostgreSql` from Aspire.Npgsql (`PostgreSql_<name>`
for a keyed data source):

```csharp
builder.AddNpgsqlDataSource("catalog");
builder.Services.AddHealthChecks().ExcludeFromReadiness("PostgreSql");
```

The order of the two calls does not matter. A name that matches no check stops the process from starting and lists the
registered checks, so a check renamed by an upgrade does not return to readiness unnoticed.
