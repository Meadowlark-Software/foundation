# Releasing packages

Packages are published to nuget.org and npmjs.com by `.github/workflows/release.yml`, using Trusted Publishing: the
workflow exchanges GitHub's OIDC token for a short-lived key, so no API key or token is stored anywhere.

## Release a batch

One run releases every package whose version is not on its registry yet, after one approval.

1. Each change to a package has already raised its version, in its project file or its `package.json` under
   `angular/projects/`, following `packages 1`, and added its entries under `## Unreleased` in its `CHANGELOG.md`,
   following `packages 3`. Read the Unreleased sections on `main`: they are the release's notes.
2. Tag the merge commit `release/<name>`, such as `release/2026-12-05`, and push the tag:

   ```bash
   git tag release/2026-12-05
   git push origin release/2026-12-05
   ```

3. The `on-main` job checks that the tagged commit is on `main`. Then the `pack-nuget` and `pack-npm` jobs each ask
   nuget.org or npmjs.com which of their packages' versions it lacks (`scripts/find-unreleased-packages.sh` and
   `scripts/find-unreleased-npm-packages.sh`), and, if any, build, test and pack those, with each package's Unreleased
   section as its release notes (`scripts/write-package-notes.sh`). They fail if a package to release has nothing
   under Unreleased. `pack-npm` runs `npm run check`, as CI does, so it also fails on a formatting difference or if
   `@meadowlark-software/angular`'s public API differs from its API reports. Each job's log lists what it found.
4. Approve the `release` environment in the workflow run. The `publish` job then pushes the NuGet packages to nuget.org
   and publishes the npm packages to npmjs.com, with provenance. It fails if no package needed releasing. The `notes`
   job then publishes a GitHub Release for the tag (`scripts/write-release-notes.sh`): every Upgrading entry first,
   then each package's section.
5. On a branch, run `scripts/mark-released.sh` and open a pull request with what it changes. It takes the release's
   date as `yyyy-mm-dd`, today in UTC by default, and refuses anything else, such as the tag's name. For each package
   published, it gives the Unreleased entries a heading `## <version> (<date>)`. For each NuGet
   package, it also moves the lines of `PublicAPI.Unshipped.txt` to the end of `PublicAPI.Shipped.txt`, so the next
   version's changes to its public surface show on their own, and sets `<PackageValidationBaselineVersion>` to the
   version just released, so a later breaking change fails `dotnet pack` unless the version is raised for it. For
   `Meadowlark.Foundation.Build`, it also moves the rules in `src/Build.Analyzers/AnalyzerReleases.Unshipped.md` to
   `AnalyzerReleases.Shipped.md`, under a heading for the release. A package with Unreleased entries whose version its
   registry does not list yet, as nuget.org for a few minutes after the push, is named and the script fails; run it
   again once nuget.org lists them.

A rerun of a failed `publish` or `notes` job skips what an earlier attempt published. A tag released once is not
moved: tag the next commit with a new name.

nuget.org validates a new version for a few minutes before it can be restored, and its symbol package a little
longer. `dotnet new install` finds a new version of the templates a few minutes after that, once nuget.org's
registration index lists it.

A package that references another of this repository's projects depends on that project's package at its current
version, and `Meadowlark.Foundation.Templates` and `@meadowlark-software/schematics` pin the versions of the other
packages that what they create installs. Release such a package in the same batch as the versions it depends on, or
after them, never before. nuget.org accepts a package before the packages it depends on, so a batch pushes in any
order; until every package in it is validated, a consumer may fail to restore the newest ones.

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
`<Version>`, following `packages 1`. So when a project's version is raised, raise every package that references it
and is still at its released version too.

Assemblies are not compared, because a build on another machine or SDK never reproduces them byte for byte: package
validation compares their public API, and a change to their code needs its version raised in review. Nor are the README,
changelog, icon and notices at the package's root, which no consumer's build reads, or the nuspec's other metadata, such
as the commit. Step 5 above changes none of what is compared, since `PublicAPI.*.txt` are not packed and the changelog
sits at the package's root.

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
