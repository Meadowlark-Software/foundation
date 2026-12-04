# Backlog

Things to add to Foundation, roughly in order. Remove an item when the change that delivers it is merged.

## Back end

1. **Shared data protection keys.** Keys kept in Postgres, so every process of a service reads the session cookies the
   others write.

## Testing

2. **`Meadowlark.Foundation.Web.Testing`.** The loopback site from `Web.Tests` for any service to test its own pipeline,
   with `FakeLogger` assertions from `Microsoft.Extensions.Diagnostics.Testing`.
3. **Angular test helpers.** HTTP fakes typed against the problem details shape, and an axe accessibility check for
   component tests.

## Showing the workflow

4. **Templates.** A `dotnet new` template and an Angular schematic that create a Meadowlark service and client with
   these packages, `AGENTS.md` and the finish commands already in place.
5. **Repository tooling.** Dependabot or Renovate, and Source Link with deterministic builds so published packages step
   into source on GitHub.
