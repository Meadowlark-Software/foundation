# Backlog

Things to add to Foundation, roughly in order. Remove an item when the change that delivers it is merged.

## Back end

1. **Sign-in for an API that serves its own client.** Cookie defaults (`__Host-` prefix, SameSite, sliding expiry) and
   the matching Angular route guard.
2. **Paging.** Keyset paging over EF Core, and a paged load in `@meadowlark/angular` that works with `sortRows` and
   `loadable`.
3. **Health checks and rate limits.** A Postgres readiness check on the `ServiceDefaults` health server, and default
   rate limits in `Web`.

## Testing

4. **`Meadowlark.Foundation.Web.Testing`.** The loopback site from `Web.Tests` for any service to test its own pipeline,
   with `FakeLogger` assertions from `Microsoft.Extensions.Diagnostics.Testing`.
5. **Angular test helpers.** HTTP fakes typed against the problem details shape, and an axe accessibility check for
   component tests.

## Showing the workflow

6. **Templates.** A `dotnet new` template and an Angular schematic that create a Meadowlark service and client with
   these packages, `AGENTS.md` and the finish commands already in place.
7. **Repository tooling.** Dependabot or Renovate, and Source Link with deterministic builds so published packages step
   into source on GitHub.
