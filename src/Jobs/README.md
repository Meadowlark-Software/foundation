# Meadowlark.Foundation.Jobs

Scheduled and run-once background jobs for the .NET generic host, with a status board, a lock that runs each job in one
process, and step timings.

```csharp
builder.AddScheduledJob<MarketSweeper>(new JobSchedule
{
    Name = "market-sweeper",
    Description = "Removes expired listings.",
    RetryAfterFailure = TimeSpan.FromMinutes(2),
});
```

Each method has an `IServiceCollection` overload in `Meadowlark.Foundation.Jobs.DependencyInjection`, for libraries.

## Scheduled jobs

A scheduled job implements `IScheduledJob`. Each pass returns a `JobPass` that says when the next one runs, and a failed
pass is logged and retried after `RetryAfterFailure`.

```csharp
public sealed class MarketSweeper(IListings listings) : IScheduledJob
{
    public async Task<JobPass> RunPassAsync(CancellationToken cancellationToken)
    {
        var removed = await listings.RemoveExpiredAsync(cancellationToken);
        return JobPass.Every(TimeSpan.FromMinutes(10), $"{removed} removed");
    }
}
```

`IJobBoard.Snapshot()` returns each job's `JobStatus`, for a status page; Web's `MapJobBoard` serves it. A worker whose
board another process serves sends `JobOnBoard.Of` for each status, the entry `MapJobBoard` returns.

```csharp
IReadOnlyList<JobOnBoard> board = [.. jobBoard.Snapshot().Select(JobOnBoard.Of)];
```

## Running in one process

When a service runs several processes, the one that holds a job's `IJobLock` runs it, and the others stand by and try
again. `AddJobsServices` registers a lock that grants every job, for a single process; `AddPostgresJobLock` in
`Meadowlark.Foundation.Persistence.Postgres` replaces it with a Postgres advisory lock.

```csharp
builder.AddPostgresJobLock("orders");
```

## Configuration

`AddJobsServices` binds the `Jobs` section to `JobSettings`, which can disable a job or override its timings without a
deploy.

```shell
Jobs__market-sweeper__Enabled=false
Jobs__market-sweeper__RetryAfterFailure=00:05:00
```

## Run-once jobs

A run-once job implements `IRunOnceJob`, such as one that applies migrations. The host runs it once and stops, and the
process exits with a nonzero code if it throws.

```csharp
builder.AddRunOnceJob<ApplyMigrations>();
```

## Step timings

`IStepTimer` times the steps of a run and logs them as one line. Code anywhere in the run's async flow marks a step
without being passed the run.

```csharp
using (stepTimer.Start("quote", logger, slowAfter: TimeSpan.FromSeconds(1)))
{
    await LoadSkillsAsync();
    stepTimer.MarkCurrent("skills");
    await LoadInputsAsync();
    stepTimer.MarkCurrent("inputs", note: "cold");
}
```

A unit test with no container makes one with `StepTimer.Create`, such as from a `FakeTimeProvider`.

```csharp
var quotes = new QuoteService(StepTimer.Create(new FakeTimeProvider()), logger);
```

## Time

Jobs read the time from the registered `TimeProvider`, so tests can use `FakeTimeProvider`.
