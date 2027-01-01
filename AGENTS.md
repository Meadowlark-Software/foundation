# Foundation

Shared .NET libraries, published as NuGet packages, and shared Angular libraries, published as npm packages, that must
behave the same in every Meadowlark repository. The shared agent rules are also tried out here first.

Read [`docs/agents/AGENTS.md`](docs/agents/AGENTS.md) and [`docs/agents/csharp.md`](docs/agents/csharp.md) before
changing anything; they bind here, with the project rules and overrides below. Read
[`docs/agents/commits.md`](docs/agents/commits.md) before committing,
[`docs/agents/typescript.md`](docs/agents/typescript.md) and [`docs/agents/angular.md`](docs/agents/angular.md) before
changing anything under `angular/`, [`docs/agents/packages.md`](docs/agents/packages.md) before changing a
package's version, its changelog or how it is released, and
[`docs/agents/writing-rules.md`](docs/agents/writing-rules.md) before changing a rule. The files in `docs/agents/` are
temporary copies from the `documents` repository: change them there, never here.

When a shared rule is unclear, contradictory, missing or wrong for a library repository, add an entry to
[`notes/instruction-feedback.md`](notes/instruction-feedback.md) citing its ID, instead of working around it silently.

## Map

Projects under `experiments/` are for experimenting and learning, not packages;
[`experiments/README.md`](experiments/README.md) says which rules they may relax.

[`docs/map.md`](docs/map.md) says what each folder holds: the NuGet packages under `src/` and their tests under `test/`,
the npm workspace under `angular/`, and `scripts/`, `assets/`, `docs/`, and `notes/`. Read it before adding a project or
folder, and add a row for it there.

## Packages

[`docs/packages.md`](docs/packages.md) lists the NuGet and npm packages, what each is for, and how a consumer adds them.

Packages are MIT licensed and published to nuget.org and npmjs.com; see [`docs/releasing.md`](docs/releasing.md). Each
project under `src/` except `Build.Analyzers` and `Build.CodeFixes`, which ship inside the Build package, is a package
and needs a `README.md` beside it, which is packed, and `PublicAPI.Shipped.txt` and `PublicAPI.Unshipped.txt`, which
PublicApiAnalyzers checks against the package's public surface. `@meadowlark-software/angular` declares its surface
the same way, in the API Extractor reports under `angular/projects/angular/api/`. Each npm package under
`angular/projects/` has a `README.md` too. Every package packs the root `CHANGELOG.md`. Write XML docs, messages,
comments, READMEs, and descriptions as [`docs/documentation-style.md`](docs/documentation-style.md) says.

Every package shares the version in `Directory.Build.props`, which each `package.json` repeats; `VersionTests` holds
them equal. For `packages 1`, `dotnet pack` fails a breaking change the version does not allow; for `Build`, a new
banned symbol or a stricter severity is a breaking change. `release.yml` enforces `packages 2`: a `release/<name>` tag
on `main` releases every package at the version, if nuget.org or npmjs.com lacks it
([`docs/releasing.md`](docs/releasing.md)). `changelogs.yml` and `ChangelogTests` enforce `packages 3`; a pull request
that changes nothing a consumer can notice takes the `no changelog` label.

## Dependencies

[`docs/dependencies.md`](docs/dependencies.md) holds the table of which project may reference which, and
`RepositoryArchitectureTests` enforces it there. Read it before adding a project or a reference, and change it in the
same pull request.

## Finish commands

```bash
dotnet build
dotnet test
dotnet pack -o artifacts
```

In `angular/`:

```bash
npm ci
npm run check
```

Then, from the root:

```bash
scripts/check-templates.sh
scripts/check-native.sh
scripts/check-changelogs.sh origin/main
shellcheck --external-sources --severity=warning actions/*/*.sh scripts/*.sh src/Templates/content/Repository/scripts/*.sh
```

`dotnet build` must report zero warnings. `dotnet pack` checks that each package still packs and that its breaking
changes since the last release match the version.
`npm run check` lints, checks formatting, runs the tests, builds the library and the schematics, packs the npm packages
into `artifacts/`, and fails when `@meadowlark-software/angular`'s public API differs from its reports in `api/`;
`npm run api:update` rewrites them, and the change shows in review.
`scripts/check-templates.sh` creates a repository with the templates and its client with the schematics, checks both,
adds a second slice, and checks them again, all against the packages in `artifacts/`. It needs Docker or Podman.
`scripts/check-native.sh` publishes `test/Web.SignIn.Native` with native AOT and checks its answers. It needs the
platform's C toolchain.
Install `shellcheck` yourself; CI's `build` job runs it too.

## Project rules

1. **RESCINDED.** Replaced by `packages 1`.

2. **Analyzer severities and build settings are set only in `src/Build/build/`, never in `Directory.Build.props`, a
   project file or `.editorconfig`.**
   **Why.** This repository must build under exactly the settings it publishes.

3. **RESCINDED.** Replaced by `packages 2`.

4. **RESCINDED.** Replaced by `packages 3`.

## Overrides

- Differs from `csharp 1`: this repository imports the build package's files from `src/Build/build/` instead of
  referencing `Meadowlark.Foundation.Build`, because the package is built here.
- Differs from `typescript 1` and `angular 1`: the workspace takes its settings from
  `angular/projects/typescript-config/` and `angular/projects/angular-config/` instead of the published packages, for
  the same reason.
- Differs from `angular 3`, `4`, and `10`: they are about an app's folders, its API and its own words. A library has
  no `core/`, `shared/`, or features, calls no API, and shows no text, so the app words everything it shows.

## Existing code not to copy

None.
