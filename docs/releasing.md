# Releasing packages

`.github/workflows/release.yml` publishes the packages to nuget.org and npmjs.com with Trusted Publishing: it exchanges
GitHub's OIDC token for a short-lived key, so no API key or token is stored anywhere.

## Release

One run, with one approval, releases every package at the version they share.

1. On `main`, read `## Unreleased` in `CHANGELOG.md`, which becomes the release's notes. The version was already raised,
   as `packages 1` requires, by the first change since the last release, in `<Version>` in `Directory.Build.props` and
   in each `package.json` under `angular/projects/`. Each change added its own entries, as `packages 3` requires.
2. Tag the merge commit `release/<name>`, such as `release/2026-12-05`, and push the tag:

   ```bash
   git tag release/2026-12-05
   git push origin release/2026-12-05
   ```

3. Wait for the checks and the packing:
   - The `on-main` job checks that the tagged commit is on `main` and that `CHANGELOG.md` has Unreleased entries.
   - The `pack-nuget` and `pack-npm` jobs find the packages that nuget.org or npmjs.com lacks at the version, with
     `scripts/find-unreleased-packages.sh` and `scripts/find-unreleased-npm-packages.sh`, and log them. If there are
     any, the jobs build, test, and pack them. Each NuGet package's release notes are its own entries, followed by the
     entries for every package.
   - `pack-npm` runs `npm run check`, as CI does, so it also fails on a formatting difference, or if the public API of
     `@meadowlark-software/angular` differs from its API reports.
4. Approve the `release` environment in the workflow run. The `publish` job pushes the NuGet packages to nuget.org and
   publishes the npm packages, with provenance, to npmjs.com. It fails if no package needs releasing. The `notes` job
   then publishes a GitHub Release for the tag with `scripts/write-release-notes.sh`: every Upgrading entry, followed by
   the Unreleased section.
5. On a branch, run `scripts/mark-released.sh`, and open a pull request with its changes. It takes the release's date as
   `yyyy-mm-dd`, which defaults to today in UTC, and refuses any other argument, such as the tag's name. If a registry
   does not list every package at the version yet, it names the missing packages and fails; run it again once they are
   listed. nuget.org can take a few minutes. The script:
   - gives the Unreleased entries the heading `## <version> (<date>)`;
   - moves the lines of each `PublicAPI.Unshipped.txt` to the end of its `PublicAPI.Shipped.txt`, so that the next
     version's API changes stand alone;
   - moves the rules in `src/Build.Analyzers/AnalyzerReleases.Unshipped.md` to `AnalyzerReleases.Shipped.md`, under a
     heading for the release;
   - sets `<PackageValidationBaselineVersion>` in `Directory.Build.props` to the version, so that a later breaking
     change fails `dotnet pack` unless the version is raised for it.

If a `publish` or `notes` job fails, rerun it; it skips what an earlier attempt published. Never move a released tag:
tag the next commit with a new name.

nuget.org validates a new version for a few minutes before it can be restored, and its symbol package for a little
longer. `dotnet new install` finds a new version of the templates a few minutes after that, once nuget.org's
registration index lists it. nuget.org accepts a package before the packages it depends on, so a release pushes them in
any order. Until all of them are validated, a consumer might fail to restore the newest ones.

A change with no changelog entry, such as a dependency that Dependabot updated, is released with the next version,
because every release packs every package.

## One-time setup

The maintainer, not an agent, does these steps, on nuget.org, npmjs.com, and GitHub.

1. **nuget.org organization.** Sign in to nuget.org, enable two-factor authentication, and create an organization (for
   example `Meadowlark`) that owns the packages.
2. **Trusted Publishing policy.** On nuget.org, choose your username, then **Trusted Publishing**, and add a policy that
   the organization owns:
   - Repository Owner: `Meadowlark-Software`
   - Repository: `foundation`
   - Workflow File: `release.yml`
   - Environment: `release`
3. **GitHub environment.** In the repository's **Settings** > **Environments**, create `release`:
   - add yourself as a required reviewer;
   - limit deployment tags to the pattern `release/*`;
   - add the environment secret `NUGET_USER`: your nuget.org username (profile name, not your email).
4. **npm organization.** Sign in to npmjs.com, enable two-factor authentication, and create the free organization
   `meadowlark-software`, which owns the `@meadowlark-software` scope.
5. **Who may tag a release.** In the repository's **Settings** > **Rules** > **Rulesets**, add a tag ruleset for
   `release/*` that restricts creation, update, and deletion, with yourself as the only bypass. The workflow already
   refuses a tag that is not on `main`. The ruleset also stops anyone else with write access from starting a release or
   moving a released tag.
6. **ID prefix reservation (optional).** Email `account@nuget.org` from the organization's account, asking to reserve
   the `Meadowlark.` prefix for the organization. Reserved IDs show a verified mark and cannot be taken by others.

## If the first push of a new package ID is refused

nuget.org's documentation does not say whether Trusted Publishing can create a package ID that does not exist yet. If
the first release of a package fails for that reason, push that one version by hand with an API key scoped to the
organization and the `Meadowlark.*` glob that expires in one day. Then delete the key, and rerun the `publish` job for
the other packages. Later versions go through the workflow.

## The first version of a new npm package

npm sets up Trusted Publishing on a package's own settings page, so a package that does not exist yet cannot be
published from the workflow. Publish its first version by hand, from a clean checkout of the commit to release, before
you tag the release. The workflow then finds it published and skips it:

```bash
cd angular
npm ci
npm run pack
npm publish ../artifacts/meadowlark-software-angular-0.1.0.tgz --access public
```

Then, on npmjs.com, open the package's **Settings**, add a Trusted Publisher for GitHub Actions (owner
`Meadowlark-Software`, repository `foundation`, workflow `release.yml`, environment `release`), and allow it to run
`npm publish`, not only `npm stage publish`, which a new trusted publisher may be limited to. Set publishing access to
require two-factor authentication and disallow tokens. Later versions go through the workflow.

npm checks a trusted publisher only when the workflow publishes, and its fields cannot be edited: to fix one, delete it
and add it again. If the `publish` job fails with "403 Forbidden ... OIDC permission denied for this action", the
trusted publisher does not allow `npm publish`, or one of its fields differs from the run's. Every field is
case-sensitive, and the workflow is the file name alone. Fix it, then rerun the failed jobs of the same run.
