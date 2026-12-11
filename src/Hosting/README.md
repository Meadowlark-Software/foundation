# Meadowlark.Foundation.Hosting

Background work for a .NET generic host, the same way in every service. Everything is in the
`Meadowlark.Foundation.Hosting` namespace; registration is in `Meadowlark.Foundation.Hosting.DependencyInjection`.
A composition root registers on its `IHostApplicationBuilder`, as below, and each call returns the builder;
`AddScheduledJob`, `AddRunOnceJob` and `AddHostingServices` also have `IServiceCollection` forms, for library code
that registers on the services alone.

- **Scheduled jobs.** Implement `IScheduledJob` and register it with
  `builder.AddScheduledJob<TJob>(new JobSchedule { Name = "market-sweeper", Description = "...", RetryAfterFailure = ... })`.
  The job is resolved from a scope of its own for each pass, so it takes its dependencies through its constructor;
  state kept between passes belongs in a singleton it depends on. Each pass returns `JobPass.After`, `Every` or
  `Again`. The host waits `StartDelay`, runs the job's optional start step, then its passes; a failed pass is logged,
  recorded and retried after `RetryAfterFailure`. `WaitBeforePass` lets a job hold off during a source's maintenance
  window. `IJobBoard.Snapshot()` shows what each job did last, for a status page. The
  `Meadowlark.Foundation.Hosting` meter counts passes as `meadowlark.job.passes`, tagged by job and outcome
  (`succeeded` or `failed`), and records how long each took in `meadowlark.job.pass.duration`, in seconds.
- **One process at a time.** A service with several processes runs each job in only one of them. A process holds
  the job through `IJobLock` for as long as it runs it, and checks before each pass that it still does; the others
  stand by, show `HeldElsewhere` on their boards, and try again every `RetryWhileHeldElsewhere` (30 seconds unless
  the schedule says otherwise). A process whose lock fails, such as during a database outage, logs the failure, shows
  `LockUnreachable` instead, and tries again as often. The process that takes a job over runs its start step and its first pass at once, and
  only the process holding a job runs its stop step. `AddHostingServices` registers a lock that grants every job to
  every process, for a service that runs as one; `AddPostgresJobLock` in `Meadowlark.Foundation.Persistence.Postgres`
  replaces it with one that uses a Postgres advisory lock.
- **Switching jobs off.** A job is off when its schedule says `Enabled = false`, typically worked out from its own
  configuration, or when the `Jobs` settings switch it off. Registering a job reads the host configuration's `Jobs`
  section, with no other call, in two forms: a job's own `Jobs:<name>:Enabled=false`, such as
  `Jobs__market-sweeper__Enabled=false`, or its name in the list `Jobs:Off`, such as `Jobs__Off__0=market-sweeper`.
  Prefer the first: .NET merges a list entry by entry, so `Jobs:Off:0` in a developer's local settings file replaces
  the base file's first entry instead of adding to it, while each job's `Enabled` merges on its own. Settings switch a
  job off, never on. A name no registered job has, in either form, or an `Enabled` that is neither true nor false,
  stops the host at startup. A container without `IConfiguration`, as in a test, has no `Jobs` settings.
- **Tuning a job's timings.** The same section changes any job's timings, the packages' own included, such as
  `session-sweeper` or an outbox's job, in place of its schedule's: `Jobs:<name>:StartDelay`, `StartJitter`,
  `RetryAfterFailure` and `RetryWhileHeldElsewhere`, each a time such as `Jobs__market-sweeper__RetryAfterFailure=00:02:00`.
  `StartJitter`, none unless set, adds a random part of itself to the start delay, so jobs, or one job in several
  processes, do not all start at once; a schedule may set it too. The board shows the timings in force. A value that is
  not a time, a delay or jitter below zero, a retry of zero or less, or a job name no registered job has stops the host
  at startup, naming it. Other keys under a job's name are left to the service.
- **The API document build.** `Microsoft.Extensions.ApiDescription.Server` writes an API's OpenAPI document at build
  time by running its `Program.cs` inside the `GetDocument.Insider` tool, which starts the host, hosted services and
  all, with no server, to read the endpoints. `ApiDocumentBuild.IsRunning` is true in that process, and there no
  scheduled job runs, so the build reaches nothing a job works on, such as a database: `AddScheduledJob` registers the
  job but not its host, and the job is not on the board. Code of a service's own that would reach outside when the
  host starts checks it too; `Meadowlark.Foundation.Persistence.Postgres` does.
- **Run-once jobs.** Implement `IRunOnceJob` and register it with `builder.AddRunOnceJob<TJob>()`. The host runs it
  once in a scope and then stops. When it throws, the host's `Run` rethrows, so the process exits with a non-zero code.
  A host has at most one; registering a second throws.
- **Step timings.** `IStepTimer.Start` times the steps of a run and logs them as one line when the run is disposed:
  at Information when the run was slower than allowed, else at Debug. A service called within a run starts a section
  of it, and `MarkCurrent` marks a step of whatever is under way in the async flow. `StepTimings.Steps` lists the
  steps marked so far, each a `TimedStep` with its name, prefixed by its sections (`prepare.skills`), how long it took
  and its note, so a test can check them: take the `IStepTimer` from a container built with `AddHostingServices`, start
  a run with it, call the service with that same timer, then read the run's `Steps`.

- **A service's own settings.** `var market = builder.AddSettings<MarketSettings>("Market")` binds the section to a
  record whose properties hold the defaults, checks it, registers it as a singleton and returns it, for the composition
  root to read as it registers the rest; `AddSettings<MarketSettings>("Market", market => market with { ... })` changes
  values in code, which win over configuration and are checked the same way. The host stops, naming every mistake by
  its configuration key in one message, when the section holds a key no property reads, at any depth, such as
  `Market:ScanIntervalMinute`, which binding would ignore; when a value breaks a data annotation, such as
  `[Range(1, 60)]`; or when the record, implementing `ICheckedSettings`, refuses it:

  ```csharp
  public void Check(SettingsCheck check) =>
      check.Require(ScanIntervalMinutes >= 5, nameof(ScanIntervalMinutes), "at least 5, because ESI keeps orders for five minutes")
          .Each(nameof(Locations), Locations)
          .Within(nameof(Sweep), Sweep);
  ```

  `Each` and `Within` check what a list or a nested record holds, under its key, such as `Market:Locations:0:Name`.
  A dictionary's keys are the service's own, so only its values are checked.
  `SettingsReader.Read<MarketSettings>(configuration, "Market")` reads and checks a section the same way without
  registering it, for code that has the configuration but no builder, or settings read more than once. A test of the
  settings themselves asks `SettingsReader.ProblemsOf(settings, "Market")`, which lists what is wrong with settings made
  in code, each as the host would name it, and is empty when nothing is. A package that binds sections itself checks
  them the same way: `new SettingsCheck("Market")` with `RejectUnknownKeys(configuration, typeof(MarketSettings))`,
  which may name more than one type when others keep their settings in the section too, and `Validate(settings)`, then
  `SettingsCheck.ThrowIfAny(market, orders)` to stop the host naming every mistake of every section at once.
- **A developer's own settings.** `builder.AddLocalSettings()` reads `appsettings.Local.json`, beside the host's
  other settings files, in Development only, so one developer can narrow what their machine runs, such as
  `Jobs:market-sweeper:Enabled=false`, without changing everyone's Development. It comes after the tracked settings
  files, `appsettings.json`, `appsettings.Development.json` and `{ApplicationName}.settings.json` and its Development
  file, and overrides them; user secrets, environment variables and the command line override it. A builder that reads
  none of those files, such as one made with its defaults off, reads it last. A missing file is fine, a change is
  reloaded as the tracked files' are (unless `hostBuilder:reloadConfigOnChange` is false), and in any other environment
  the call changes nothing. Ignore the file in `.gitignore` and keep it out of
  publish with `<Content Update="appsettings.Local.json" CopyToPublishDirectory="Never" />`. Call it before
  `AddSettings`, so the settings it reads see the file.
- **Who is signed in.** `user.PersonKey()` is the key a signed-in person is known by: their `NameIdentifier` claim,
  such as an OpenID Connect provider's `sub`, else their `Name`; `user.RequiredPersonKey()` throws when no one is.
  Keep a person's data under it, as the Web package's rate limits and the Postgres package's sessions do, never under
  their name alone.

Time comes from the registered `TimeProvider`; `AddHostingServices` registers `TimeProvider.System` when none is.
Tests use `FakeTimeProvider`.
