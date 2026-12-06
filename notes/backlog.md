# Backlog

Things to add to Foundation, roughly in order. Remove an item when the change that delivers it is merged.

Items 1 and 2 come from moving Factor onto Web 0.1.0 on 2026-12-06, item 3 from moving its tests onto Web.Testing
0.1.0 the same day, items 4 and 5 from moving its jobs onto Hosting 0.1.0 the same day, items 6 to 9 from moving its persistence onto
Persistence.Postgres 0.1.0 the same day, and items 10 and 11 from moving its persistence tests onto Persistence.Postgres.Testing
0.1.0 the same day.

## Web

1. **`UseProblemAnswers` leaves a bare error from an `IExceptionHandler` without a body.** It runs the status code pages
   inside the exception handler, so a handler that sets only a status, such as Factor's 503 for a worker that did not
   answer, goes out empty, against the README's promise. Run the status code pages outside it, as Factor did, and test
   it with a handler of a consumer's own.
2. **The rate limits are too few for Factor, which replaces them.** Factor also needs a named limit for costly work,
   counted per person; a cap on how many of one client's requests are under way at once, so one client cannot hold
   every worker handler; a limit of its own on the client's files; and a 429 whose body says how many seconds to wait,
   which its client reads. It sets its own `RateLimiterOptions` after `AddWebDefaults`, which leaves the package's
   `sign-in` policy registered and unused. Add these, or let a service replace the limits outright.

## Web.Testing

3. **`LoopbackSite` does not check the registrations when it builds the site.** ASP.NET checks them, and scope use,
   only in `Development`, which an IDE sets and the command line does not, so a site in `Production`, the default,
   can pass with a missing service on one and fail on the other. Factor turns on `ValidateOnBuild` and
   `ValidateScopes` itself in `Register`. Turn them on in `LoopbackSite` in every environment.

## Hosting

4. **A test cannot read the steps of a run.** `StepTimings.Steps` is internal, so a service's test cannot check which
   steps it marked and with what notes; it can only read them back out of the logged line. Factor's tests check the
   steps of five services that way, so Factor keeps its own step timings. Make the steps public, or give tests an
   `IStepTimer` that keeps every run it started.
5. **`JobSettings.Off` is a list, which a later settings file overwrites by position.** .NET merges a list entry by
   entry, so `Jobs:Off:0` in a developer's local file replaces the base file's first entry instead of adding to it.
   Factor switches a job off with `Jobs:<name>:Enabled=false`, which merges, and turns those into the package's list
   through an in-memory configuration it binds `JobSettings` to. Read that form as well, or instead.

## Persistence.Postgres

6. **A test cannot list the contexts the migration job migrates.** `AddPostgresMigration` registers an internal
   `IContextMigration` per context, so a service's test that checks no context was left out must match that internal
   type by name, and breaks silently when it is renamed. Factor's `MigrationsHostTests` does that. Make the list
   public, such as a read-only `MigratedContexts` the job's registration keeps.
7. **`AddPostgresContext` takes an `IHostApplicationBuilder`, though it needs only the services and the
   configuration.** A service whose slices register themselves on an `IServiceCollection` must change every slice's
   signature to call it; Factor changed six. Add an overload on `IServiceCollection` that takes the configuration.
8. **The readiness check cannot be left out.** Each connection string gets a `postgres-` check, which duplicates the
   one Aspire's Npgsql integration adds, so a service that uses both checks the database twice on every probe. Let
   `PostgresContext` turn it off.
9. **Retrying needs a Serializable transaction.** `ISerializableWork` is the only way to retry on a serialization
   failure or a deadlock, so work that must retry under a weaker isolation, or that opens its own transaction, cannot
   reuse it. Factor needs none yet. Offer the retry on its own, or take the isolation level.

## Persistence.Postgres.Testing

10. **Every consumer writes the same assembly fixture.** The package has no xUnit fixture, so each repository copies the
    README's wrapper that starts the server and hands out databases; Factor's is `PostgresServer`, in its
    `TestUtilities.Persistence`. Ship that fixture, in this package or a small xUnit one beside it.
11. **A pooled connection string can run the server out of connections.** `CreateDatabaseAsync` returns a pooled
    connection string, and each database keeps its own pool of idle connections, so a suite with a database per test
    can pass Postgres's default limit of 100. Factor adds `Pooling=false`, so this has not been seen to fail. Turn
    pooling off in the returned string, or say in the README to.
