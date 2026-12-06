# Meadowlark.Foundation.Hosting changelog

Each entry starts with **Added**, **Changed**, **Fixed**, **Removed** or **Upgrading**; an **Upgrading** entry says
what a consumer changes to take the version. Changes waiting for a release are under **Unreleased**.

## Unreleased

- **Added** `StepTimings.Steps` lists the steps marked in a run so far, each a `TimedStep` with its name, time and
  note, so a test can check which steps a service marked and with what notes.
- **Added** `AddJobSettings` on `IHostApplicationBuilder` reads the `Jobs` section, where a job is now also switched
  off by its own `Jobs:<name>:Enabled=false`, which a later settings file adds to instead of overwriting `Jobs:Off`
  by position. A name no registered job has, or an `Enabled` that is neither true nor false, stops the host at
  startup.

## 0.1.0

The changes up to this version are in the repository's commit history.
