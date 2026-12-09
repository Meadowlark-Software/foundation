# Npgsql's telemetry is subscribed to in ServiceDefaults

**Question.** Aspire's Npgsql integration subscribed OpenTelemetry to Npgsql's traces and metrics. A service that
registers its contexts with `AddPostgresContext` instead, as Quartermaster and Factor do, lost its database spans and
connection pool metrics. Where should they be turned back on?

**Choice.** `AddServiceDefaults` adds the `Npgsql` activity source and meter, by name, beside the Foundation packages'
meters. A test in `Persistence.Postgres.Tests` checks that Npgsql still records on that name against a real server.

The alternative was a reference from `Persistence.Postgres` to `Npgsql.OpenTelemetry`, whose `AddNpgsql()` adds the same
source and meter, called from `AddPostgresContext`. That adds a package, and OpenTelemetry's SDK, to every consumer of
`Persistence.Postgres`, migration hosts and tests included, and has a persistence library configure telemetry, which
`ServiceDefaults` already owns.

**Reason.** Npgsql records on these names whether or not anything listens, so subscribing to them needs no package, and
a service that does not use Postgres records nothing on them. Telemetry stays configured in one place.

**Revisit** if Npgsql renames its source or meter, which the test catches, or if tracing needs options that only
`Npgsql.OpenTelemetry` or `NpgsqlDataSourceBuilder.ConfigureTracing` offer, such as filtering commands.
