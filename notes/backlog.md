# Backlog

Things to add to Foundation, roughly in order. Remove an item when the change that delivers it is merged.

## Back end

1. **Scheduled jobs run once across replicas.** A Postgres advisory lock (`pg_try_advisory_lock`) taken by the job host
   around each pass, so two copies of a service do not both run it.
2. **Transactional outbox.** Events written in the same Serializable transaction as the data, and sent by a scheduled
   job.
3. **Problem details.** One ProblemDetails shape and a mapping from exceptions to status codes in `Web`, read by
   `@meadowlark/angular`, which also puts server validation errors on form fields.
4. **Sign-in for an API that serves its own client.** Cookie defaults (`__Host-` prefix, SameSite, sliding expiry) and
   the matching Angular route guard.
5. **Paging.** Keyset paging over EF Core, and a paged load in `@meadowlark/angular` that works with `sortRows` and
   `loadable`.
6. **Health checks and rate limits.** A Postgres readiness check on the `ServiceDefaults` health server, and default
   rate limits in `Web`.

## Testing

7. **`Meadowlark.Foundation.Web.Testing`.** The loopback site from `Web.Tests` for any service to test its own pipeline,
   with `FakeLogger` assertions from `Microsoft.Extensions.Diagnostics.Testing`.
8. **Angular test helpers.** HTTP fakes typed against the problem details shape, and an axe accessibility check for
   component tests.

## Showing the workflow

9. **Templates.** A `dotnet new` template and an Angular schematic that create a Meadowlark service and client with
   these packages, `AGENTS.md` and the finish commands already in place.
10. **Repository tooling.** Dependabot or Renovate, and Source Link with deterministic builds so published packages step
    into source on GitHub.
