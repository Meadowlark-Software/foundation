# Releasing packages

Packages are published to nuget.org and npmjs.com by `.github/workflows/release.yml`, using Trusted Publishing: the
workflow exchanges GitHub's OIDC token for a short-lived key, so no API key or token is stored anywhere.

## Release

One run releases every package at the version they share, after one approval.

1. The first change since the last release raised the version, in `<Version>` in `Directory.Build.props` and in each
   `package.json` under `angular/projects/`, following `packages 1`, and each change added its entries under
   `## Unreleased` in `CHANGELOG.md`, below its package's heading, following `packages 3`. Read the Unreleased section
   on `main`: it is the release's notes.
2. Tag the merge commit `release/<name>`, such as `release/2026-12-05`, and push the tag:

   ```bash
   git tag release/2026-12-05
   git push origin release/2026-12-05
   ```

3. The `on-main` job checks that the tagged commit is on `main` and that `CHANGELOG.md` has entries under Unreleased.
   Then the `pack-nuget` and `pack-npm` jobs each ask nuget.org or npmjs.com which of their packages it lacks at the
   version (`scripts/find-unreleased-packages.sh` and `scripts/find-unreleased-npm-packages.sh`), and, if any, build,
   test and pack those. Each NuGet package's release notes are its own entries, then those for every package.
   `pack-npm` runs `npm run check`, as CI does, so it also fails on a formatting difference or if
   `@meadowlark-software/angular`'s public API differs from its API reports. Each job's log lists what it found.
4. Approve the `release` environment in the workflow run. The `publish` job then pushes the NuGet packages to nuget.org
   and publishes the npm packages to npmjs.com, with provenance. It fails if no package needed releasing. The `notes`
   job then publishes a GitHub Release for the tag (`scripts/write-release-notes.sh`): every Upgrading entry first,
   then the Unreleased section.
5. On a branch, run `scripts/mark-released.sh` and open a pull request with what it changes. It takes the release's
   date as `yyyy-mm-dd`, today in UTC by default, and refuses anything else, such as the tag's name. It gives the
   Unreleased entries a heading `## <version> (<date>)`; moves the lines of each package's `PublicAPI.Unshipped.txt` to
   the end of its `PublicAPI.Shipped.txt`, so the next version's changes to its public surface show on their own; moves
   the rules in `src/Build.Analyzers/AnalyzerReleases.Unshipped.md` to `AnalyzerReleases.Shipped.md`, under a heading
   for the release; and sets `<PackageValidationBaselineVersion>` in `Directory.Build.props` to the version, so a later
   breaking change fails `dotnet pack` unless the version is raised for it. If a registry does not list every package
   at the version yet, as nuget.org for a few minutes after the push, it names them and fails; run it again once they
   are listed.

A rerun of a failed `publish` or `notes` job skips what an earlier attempt published. A tag released once is not
moved: tag the next commit with a new name.

nuget.org validates a new version for a few minutes before it can be restored, and its symbol package a little
longer. `dotnet new install` finds a new version of the templates a few minutes after that, once nuget.org's
registration index lists it. nuget.org accepts a package before the packages it depends on, so a release pushes in
any order; until every package in it is validated, a consumer may fail to restore the newest ones.

A change that reaches packages without a changelog entry, such as a dependency Dependabot updated, is released with
the next version, since every release packs every package.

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
   - limit deployment tags to the pattern `release/*`;
   - add the environment secret `NUGET_USER`: your nuget.org username (profile name, not your email).
4. **npm organization.** Sign in to npmjs.com, enable two-factor authentication, and create the free organization
   `meadowlark-software`, which owns the `@meadowlark-software` scope.
5. **Who may tag a release.** In the repository's Settings, Rules, Rulesets, add a tag ruleset for `release/*` that
   restricts creation, update and deletion, with yourself as the only bypass. The workflow already refuses a tag that
   is not on `main`; this stops anyone else with write access from starting a release at all, or moving a released
   tag.
6. **ID prefix reservation (optional).** Email `account@nuget.org` from the organization's account, asking to reserve
   the `Meadowlark.` prefix for the organization. Reserved IDs show a verified mark and cannot be taken by others.

## If the first push of a new package ID is refused

nuget.org's documentation does not say whether Trusted Publishing can create a package ID that does not exist yet. If
the first release of a package fails for that reason, push that one version by hand with an API key scoped to the
organization and the `Meadowlark.*` glob, expiring in one day, then delete the key, and rerun the `publish` job for the
rest of the batch. Later versions go through the workflow.

## The first version of a new npm package

npm sets up Trusted Publishing on a package's own settings page, so a package that does not exist yet cannot be
published from the workflow. Publish its first version by hand, from a clean checkout of the commit to release, before
tagging the batch, which then finds it released and skips it:

```bash
cd angular
npm ci
npm run pack
npm publish ../artifacts/meadowlark-software-angular-0.1.0.tgz --access public
```

Then, on npmjs.com, open the package's Settings, add a Trusted Publisher for GitHub Actions (owner
`Meadowlark-Software`, repository `foundation`, workflow `release.yml`, environment `release`), and allow it to run
`npm publish`, not only `npm stage publish`, which a new trusted publisher may be limited to. Set publishing access to
require two-factor authentication and disallow tokens. Later versions go through the workflow.

npm checks a trusted publisher only when the workflow publishes, and its fields cannot be edited: to fix one, delete it
and add it again. If the `publish` job fails with "403 Forbidden ... OIDC permission denied for this action", the
trusted publisher does not allow `npm publish`, or one of its fields differs from the run's: every field is
case-sensitive, and the workflow is the file name alone. Fix it, then rerun the failed jobs of the same run; the job
skips what is already published.
