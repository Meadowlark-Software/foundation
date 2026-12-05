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

3. The `pack` job builds, tests and packs that one package. It fails if the tagged commit is not on `main`, or if the
   tag's version differs from the project's (`scripts/find-tagged-package.sh`).
4. Approve the `release` environment in the workflow run. The `publish` job then pushes the package to nuget.org.
5. On a branch, move the lines of the package's `PublicAPI.Unshipped.txt` to the end of `PublicAPI.Shipped.txt`, so
   the next version's changes to its public surface show on their own, and set `<PackageValidationBaselineVersion>`
   in the project file to the version just released, so a later breaking change fails `dotnet pack` unless the version
   is raised for it. For `Meadowlark.Foundation.Build`, also move the rules in
   `src/Build.Analyzers/AnalyzerReleases.Unshipped.md` to `AnalyzerReleases.Shipped.md`, under a heading for the
   release.

nuget.org validates a new version for a few minutes before it can be restored, and its symbol package a little
longer. `dotnet new install` finds a new version of the templates a few minutes after that, once nuget.org's
registration index lists it.

Push at most three tags at a time: GitHub starts no workflow for a push that creates more than three tags, so the tags
of a larger push stay without a release run. If that happens, delete those tags from `origin` and push them again, a few
at a time.

A package that references another of this repository's projects depends on that project's package at its current
version, so release the dependency first and wait until it can be restored. For the first release the order is:

1. `Meadowlark.Foundation.Build`, `Meadowlark.Foundation.Platform`, `Meadowlark.Foundation.Hosting`,
   `Meadowlark.Foundation.ServiceDefaults`, `Meadowlark.Foundation.Web`, `Meadowlark.Foundation.Web.Testing` and
   `Meadowlark.Foundation.Persistence.Postgres.Testing`, in any order;
2. `Meadowlark.Foundation.Persistence.Postgres`, `Meadowlark.Foundation.Platform.Testing` and
   `Meadowlark.Foundation.Architecture`;
3. `Meadowlark.Foundation.Architecture.Xunit`;
4. `Meadowlark.Foundation.Templates`, last, since a repository it makes restores every other package at the version it
   pins.

`Meadowlark.Foundation.Build` depends on no other package of this repository, so release it first, to try the whole
path once.

## A package still at its released version

nuget.org keeps the first package pushed under a version, so a package packed from `main` at a released version must be
that package; otherwise `scripts/check-templates.sh` tests a package no consumer gets. When a project's `<Version>`
equals its `<PackageValidationBaselineVersion>`, `dotnet pack` compares the package with the released one, which
restore downloads for package validation, and fails if:

- a dependency or framework reference was added, removed or changed, including a project of this repository whose
  version was raised since the release, or a package Dependabot updated;
- a file outside `lib/`, `ref/` and `runtimes/`, other than an assembly or symbol file, was added, removed or changed,
  such as the Build package's `build/` files or the templates' `content/`.

The error lists what was packed but not released, and what was released but not packed. Raise the package's
`<Version>`, following project rule 1. So when a project's version is raised, raise every package that references it
and is still at its released version too.

Assemblies are not compared, because a build on another machine or SDK never reproduces them byte for byte: package
validation compares their public API, and a change to their code needs its version raised in review. Nor are the
README, icon and notices at the package's root, which no consumer's build reads, or the nuspec's other metadata, such as
the commit. Step 5 above changes none of what is compared, since `PublicAPI.*.txt` are not packed.

## Release an npm package

The npm packages are released the same way, by `.github/workflows/release-npm.yml`, with a tag named after the package:

1. Raise `"version"` in the package's `package.json` under `angular/projects/`, following project rule 1, and merge
   that change to `main`.
2. Tag the merge commit `<name>/v<Version>` and push the tag:

   ```bash
   git tag @meadowlark-software/angular/v0.1.0
   git push origin @meadowlark-software/angular/v0.1.0
   ```

3. The `pack` job lints, tests, builds and packs that one package. It fails if the tagged commit is not on `main`, if
   the tag's version differs from the package's (`scripts/find-tagged-npm-package.sh`), or if the package's public API
   differs from its API reports.
4. Approve the `release` environment in the workflow run. The `publish` job then publishes the package to npmjs.com,
   with provenance, through Trusted Publishing.

`@meadowlark-software/angular` and `@meadowlark-software/angular-config` depend on each other only in Foundation's own
workspace, so they can be released in any order. `Meadowlark.Foundation.Templates` and `@meadowlark-software/schematics`
pin the versions of the other packages that what they create installs, so release those packages first.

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
4. **npm organization.** Sign in to npmjs.com, enable two-factor authentication, and create the free organization
   `meadowlark-software`, which owns the `@meadowlark-software` scope.
5. **Release tags for npm.** In the `release` environment, add the deployment tag pattern `@meadowlark-software/*/v*`
   beside `*/v*`, which does not match a tag with two slashes.
6. **Who may tag a release.** In the repository's Settings, Rules, Rulesets, add a tag ruleset for `*/v*` and
   `@meadowlark-software/*/v*` that restricts creation, update and deletion, with yourself as the only bypass. The
   workflows already refuse a tag that is not on `main`; this stops anyone else with write access from starting a
   release at all, or moving a released tag.
7. **ID prefix reservation (optional).** Email `account@nuget.org` from the organization's account, asking to reserve
   the `Meadowlark.` prefix for the organization. Reserved IDs show a verified mark and cannot be taken by others.

## If the first push of a new package ID is refused

nuget.org's documentation does not say whether Trusted Publishing can create a package ID that does not exist yet. If
the first release of a package fails for that reason, push that one version by hand with an API key scoped to the
organization and the `Meadowlark.*` glob, expiring in one day, then delete the key. Later versions go through the
workflow.

## The first version of a new npm package

npm sets up Trusted Publishing on a package's own settings page, so a package that does not exist yet cannot be
published from the workflow. Publish its first version by hand, from a clean checkout of the tagged commit:

```bash
cd angular
npm ci
npm run pack
npm publish ../artifacts/meadowlark-software-angular-0.1.0.tgz --access public
```

Then, on npmjs.com, open the package's Settings, add a Trusted Publisher for GitHub Actions (owner
`Meadowlark-Software`, repository `foundation`, workflow `release-npm.yml`, environment `release`), and set publishing
access to require two-factor authentication and disallow tokens. Later versions go through the workflow.
