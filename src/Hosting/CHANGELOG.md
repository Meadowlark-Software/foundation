# Meadowlark.Foundation.Hosting changelog

Each entry starts with **Added**, **Changed**, **Fixed**, **Removed** or **Upgrading**; an **Upgrading** entry says
what a consumer changes to take the version. Changes waiting for a release are under **Unreleased**.

## Unreleased

## 0.4.1 (2026-12-08)

- **Added** `builder.AddLocalSettings()` reads `appsettings.Local.json` from the content root in Development only: a
  developer's own values for their machine, kept out of source control. It comes after the tracked settings files,
  `appsettings.json`, `appsettings.Development.json` and `{ApplicationName}.settings.json` and its Development file, so
  it overrides them and user secrets, environment variables and the command line still override it; a builder that
  reads none of them reads it last. A missing file is fine, and a change is reloaded as the tracked files' are. Hosting now depends on `Microsoft.Extensions.Configuration.Json`.

## 0.4.0 (2026-12-07)

- **Added** Metrics on the `Meadowlark.Foundation.Hosting` meter: `meadowlark.job.passes`, each pass counted by job
  and outcome, and `meadowlark.job.pass.duration`, how long it took. `Meadowlark.Foundation.ServiceDefaults` 0.2.0
  exports them.
- **Added** `builder.AddSettings<TSettings>("Market")` binds a service's own section to a record, checks it and
  registers it: a key no property reads, at any depth, a value that breaks a data annotation, or one that
  `ICheckedSettings.Check` refuses through `SettingsCheck.Require`, `Within` and `Each` stops the start, every mistake
  named by its configuration key in one message. Hosting now depends on `Microsoft.Extensions.Configuration.Binder`.
- **Added** `SettingsReader.Read<TSettings>(configuration, "Market")` reads and checks a section as `AddSettings` does
  without registering it, and `SettingsReader.ProblemsOf(settings, "Market")` lists what is wrong with settings made in
  code, for their tests.
- **Added** `ClaimsPrincipal.PersonKey()` and `RequiredPersonKey()`, the key a signed-in person is known by: their
  `NameIdentifier` claim, else their `Name`. The Web package's rate limits and the Postgres package's sessions read it,
  so a service that keeps a person's data under it agrees with both.

## 0.3.0 (2026-12-07)

- **Added** `IHostApplicationBuilder` forms of `AddScheduledJob<TJob>`, `AddRunOnceJob<TJob>` and
  `AddHostingServices`, which return the builder, so a composition root registers everything on the builder. The
  `IServiceCollection` forms stay, for library code.
- **Added** `ApiDocumentBuild.IsRunning`: whether this process is the build writing an API's OpenAPI document, which
  `Microsoft.Extensions.ApiDescription.Server` does by starting the API's host inside its `GetDocument.Insider` tool.
- **Changed** In that build no scheduled job runs: `AddScheduledJob` registers the job but not its hosted service, so
  the build reaches nothing a job works on, such as a database. Before, every job started with the host.

- **Added** `JobStatus.LockUnreachable`: whether the process stands by because its `IJobLock` failed, such as during
  a database outage, rather than because another process holds the job.
- **Fixed** A process whose job lock failed logged that another process ran the job and showed `HeldElsewhere` on its
  board, so during a database outage a service of one process seemed to have another. It now logs only the lock's
  failure and shows `LockUnreachable`.

## 0.2.0 (2026-12-07)

- **Added** `StepTimings.Steps` lists the steps marked in a run so far, each a `TimedStep` with its name, time and
  note, so a test can check which steps a service marked and with what notes.
- **Changed** Registering a scheduled job now reads the host configuration's `Jobs` section, with no other call,
  where 0.1.0 read it only when the composition root bound it to `JobSettings`: a job is switched off by its name in
  `Jobs:Off`, or by its own `Jobs:<name>:Enabled=false`, which a later settings file adds to instead of overwriting
  `Jobs:Off` by position. A name no registered job has, or an `Enabled` that is neither true nor false, stops the host
  at startup.
- **Upgrading** Check the `Jobs` section of each host's settings, which now takes effect whether or not the host bound
  it: a `Jobs:<name>:Enabled`, which 0.1.0 ignored, switches its job off when false, and stops the host if it names no
  registered job or is neither true nor false. A binding of the section to `JobSettings` of your own, such as
  `services.Configure<JobSettings>(configuration.GetSection("Jobs"))`, is no longer needed and can go.

## 0.1.0

The changes up to this version are in the repository's commit history.
