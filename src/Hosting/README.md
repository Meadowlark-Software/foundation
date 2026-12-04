# Meadowlark.Foundation.Hosting

Background work for a .NET generic host, the same way in every service.

- **Scheduled jobs.** Implement `IScheduledJob` and add it with `services.AddScheduledJob<TJob>()`. Each job waits
  its `StartDelay`, runs its `Start` step, then runs passes, each in a scope of its own. Each pass returns a `JobPass`
  saying when the next one comes (`After`, `Every` or `Again`). A failed pass is logged, recorded and retried after
  `RetryAfterFailure`; the job keeps going. `WaitBeforePass` lets a job hold off during a source's maintenance window.
  `IJobBoard` holds what each job did last, for a status page.
- **Switching jobs off.** A job is off when its own `Enabled` is false or its name is in `JobSettings.Off`. The
  composition root binds `JobSettings` from the `Jobs` section, for example `Jobs__Off__0=market-sweeper`. Settings
  never switch a job on.
- **Run-once jobs.** Implement `IRunOnceJob` and add it with `services.AddRunOnceJob<TJob>()`. The host runs it once
  in a scope and then stops. When it throws, the host's `Run` rethrows, so the process exits with a non-zero code. A
  host has at most one.
- **Step timings.** `IStepTimer.Start` times the steps of a run and logs them as one line when the run is disposed:
  at Information when the run was slower than allowed, else at Debug. A service called within a run starts a section
  of it, and `MarkCurrent` marks a step of whatever is under way in the async flow.

Every type takes time from an injected `TimeProvider`, which the composition root registers; tests use
`FakeTimeProvider`.
