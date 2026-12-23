# Every package shares one version and one changelog

**Question.** `packages 1` and `3` now give a repository's packages one version and one changelog. Where does Foundation
keep them, and which of the per-package machinery can go?

**Choice.**

- The version is `<Version>` in `Directory.Build.props`, for every project under `src/` that packs. npm reads a
  package's version from its `package.json`, so each one under `angular/projects/` repeats it, as does
  `angular-config`'s dependency on `typescript-config`; `VersionTests` holds them equal. The first shared version is
  0.11.0, past every package's own, the highest of which was Web's 0.10.0.
- `CHANGELOG.md` is at the root, with a `### <package ID>` heading per package under each release, and one heading for
  a change to every package. The 21 changelogs it replaces are kept below it, under `## Before 0.11.0`. Every package
  packs it, and a NuGet package's release notes are its own entries, then those for every package.
- The templates pin every Meadowlark package to `MeadowlarkFoundationVersion`, a property in the new repository's
  `Directory.Packages.props`, so it upgrades them by changing one number.
- `PackageValidationBaselineVersion` stays in each project until the first shared release, since each package was last
  released at a version of its own. `mark-released.sh` then sets it once, in `Directory.Build.props`.
- The Build package no longer compares a package packed at its released version with that release. That check caught
  a package whose dependencies had moved on while its own version stayed, which a shared version rules out: a release
  packs every package at a version none was released at.

**Reason.** Raising one package's version meant raising every package that depends on it and the templates' pins, and
`check-templates.sh` and an MSBuild target existed to catch the ones missed. One version makes that bookkeeping
disappear, at the cost of releasing unchanged packages under a new number. The npm copies are a cost of npm, which has
no way to read a version from elsewhere when it packs.

**Revisit** if the npm packages come to be released on a cadence of their own.
