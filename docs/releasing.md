# Releasing a package

Packages are published to nuget.org by `.github/workflows/release.yml`, using Trusted Publishing: the workflow gets a
key that lasts an hour from GitHub's OIDC token, so no nuget.org API key is stored anywhere.

## Release a version

1. Raise `<Version>` in the package's project file, following project rule 1, and merge that change to `main`.
2. Tag the merge commit `<PackageId>/v<Version>` and push the tag:

   ```bash
   git tag Meadowlark.Foundation.Build/v0.1.0
   git push origin Meadowlark.Foundation.Build/v0.1.0
   ```

3. The `pack` job builds, tests and packs that one package. It fails if the tag's version differs from the project's
   (`scripts/find-tagged-package.sh`).
4. Approve the `release` environment in the workflow run. The `publish` job then pushes the package to nuget.org.
5. On a branch, move the lines of the package's `PublicAPI.Unshipped.txt` to the end of `PublicAPI.Shipped.txt`, so
   the next version's changes to its public surface show on their own.

nuget.org validates a new version for a few minutes before it can be restored.

A package that references another of this repository's projects depends on that project's package at its current
version, so release the dependency first and wait until it can be restored. For the first release the order is
`Meadowlark.Foundation.Build`, `Meadowlark.Foundation.Platform`, `Meadowlark.Foundation.Hosting`,
`Meadowlark.Foundation.ServiceDefaults`, `Meadowlark.Foundation.Web` and
`Meadowlark.Foundation.Persistence.Postgres.Testing` (in any order), then
`Meadowlark.Foundation.Persistence.Postgres`, `Meadowlark.Foundation.Platform.Testing` and
`Meadowlark.Foundation.Architecture`, then
`Meadowlark.Foundation.Architecture.Xunit`.

## One-time setup

These steps are done by the maintainer, on nuget.org and GitHub, not by an agent.

1. **nuget.org organization.** Sign in to nuget.org, enable two-factor authentication, and create an organization (for
   example `Meadowlark`) that owns the packages.
2. **Trusted Publishing policy.** On nuget.org, choose your username, then Trusted Publishing, and add a policy owned by
   the organization:
   - Repository Owner: `Meadowlark-Software`
   - Repository: `foundation`
   - Workflow File: `release.yml`
   - Environment: `release`
3. **GitHub environment.** In the repository's Settings, Environments, create `release`:
   - add yourself as a required reviewer;
   - limit deployment tags to the pattern `*/v*`;
   - add the environment secret `NUGET_USER`: your nuget.org username (profile name, not your email).
4. **ID prefix reservation (optional).** Email `account@nuget.org` from the organization's account, asking to reserve
   the `Meadowlark.` prefix for the organization. Reserved IDs show a verified mark and cannot be taken by others.

## If the first push of a new package ID is refused

nuget.org's documentation does not say whether Trusted Publishing can create a package ID that does not exist yet. If
the first release of a package fails for that reason, push that one version by hand with an API key scoped to the
organization and the `Meadowlark.*` glob, expiring in one day, then delete the key. Later versions go through the
workflow.
