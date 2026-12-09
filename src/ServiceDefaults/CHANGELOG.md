# Meadowlark.Foundation.ServiceDefaults changelog

Each entry starts with **Added**, **Changed**, **Fixed**, **Removed** or **Upgrading**; an **Upgrading** entry says
what a consumer changes to take the version. Changes waiting for a release are under **Unreleased**.

## Unreleased

## 0.3.0 (2026-12-09)

- **Added** Npgsql's traces and metrics are recorded, from its `Npgsql` activity source and meter, as Aspire's Npgsql
  integration recorded them, so a service that registers its contexts with `AddPostgresContext` shows its database
  commands as spans and its connection pools' metrics on the dashboard.

## 0.2.1 (2026-12-08)

- **Added** `/health/ready` leaves out checks tagged `HealthEndpoints.NotForReadinessTag`, so an outage of a connection
  the service can work without no longer takes it out of rotation. Tag a check another package registers, such as
  Aspire.Npgsql's, with `builder.Services.AddHealthChecks().ExcludeFromReadiness("PostgreSql")`; a name that matches
  no check stops the process from starting. Every check without the tag still counts, as before.

## 0.2.0 (2026-12-07)

- **Added** Metrics from the Foundation packages' `Meadowlark.Foundation.*` meters are exported: job passes and how
  long they took, outbox deliveries, failures and stuck messages, and requests refused as cross-site or from an
  unlisted proxy.

## 0.1.0

The changes up to this version are in the repository's commit history.
