# Backlog

Things to add to Foundation, roughly in order. Remove an item when the change that delivers it is merged.

## Checks

1. **The rest of the C# rules as analyzers.** `csharp 8` (no `Impl` or `Default` names), `10` (no primary
   constructors on classes with behavior) and `12` (no mutable static state) do not apply to tests or to libraries
   only tests use, so their analyzers first need to know which code that is, through an MSBuild property the Build
   package makes visible to the compiler.

## Back end

2. **Scheduled jobs run once across replicas.** A Postgres advisory lock (`pg_try_advisory_lock`) taken by the job host
   around each pass, so two copies of a service do not both run it.
3. **Transactional outbox.** Events written in the same Serializable transaction as the data, and sent by a scheduled
   job.
4. **Problem details.** One ProblemDetails shape and a mapping from exceptions to status codes in `Web`, read by
   `@meadowlark/angular`, which also puts server validation errors on form fields.
5. **Sign-in for an API that serves its own client.** Cookie defaults (`__Host-` prefix, SameSite, sliding expiry) and
   the matching Angular route guard.
6. **Paging.** Keyset paging over EF Core, and a paged load in `@meadowlark/angular` that works with `sortRows` and
   `loadable`.
7. **Health checks and rate limits.** A Postgres readiness check on the `ServiceDefaults` health server, and default
   rate limits in `Web`.

## Testing

8. **`Meadowlark.Foundation.Web.Testing`.** The loopback site from `Web.Tests` for any service to test its own pipeline,
   with `FakeLogger` assertions from `Microsoft.Extensions.Diagnostics.Testing`.
9. **Angular test helpers.** HTTP fakes typed against the problem details shape, and an axe accessibility check for
   component tests.

## Showing the workflow

10. **Templates.** A `dotnet new` template and an Angular schematic that create a Meadowlark service and client with
    these packages, `AGENTS.md` and the finish commands already in place.
11. **Repository tooling.** Dependabot or Renovate, and Source Link with deterministic builds so published packages step
    into source on GitHub.
