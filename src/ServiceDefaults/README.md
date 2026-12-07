# Meadowlark.Foundation.ServiceDefaults

What every service shares, in place of an Aspire ServiceDefaults project. Call `builder.AddServiceDefaults()` in each
host, API or worker:

- **OpenTelemetry.** Logs, metrics (ASP.NET Core, rate limiting included, HttpClient, runtime, and the Foundation
  packages' `Meadowlark.Foundation.*` meters: job passes, outbox deliveries and refused requests) and traces (the application's own source,
  ASP.NET Core and HttpClient), exported over OTLP when `OTEL_EXPORTER_OTLP_ENDPOINT` is set, as Aspire sets it. Add
  a meter or source of your own with `builder.Services.ConfigureOpenTelemetryMeterProvider(m => m.AddMeter(...))` or
  `ConfigureOpenTelemetryTracerProvider`.
- **Health probes on a port of their own.** Set `Health__Port`; with none set there is no health server. It answers
  `/health/live`, which runs only checks tagged `live` (a `self` check is added), and `/health/ready`, which runs every
  check, including those the database and broker clients add. It answers with a status and one word, never what
  failed, and 404 to anything else. Never give the port to the ingress. Probes are left out of traces.
- **Service discovery** for every `HttpClient`.

It adds no resilience handler to HTTP clients: each typed client adds the retries its source allows.
