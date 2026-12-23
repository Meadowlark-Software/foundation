# Each package keeps a hand-written changelog

**Question.** Nothing told a consumer what a release changed or what to change for it: Factor's upgrade to Build 0.4.0,
Architecture 0.5.0, and Platform 0.1.1 found the breaking changes only by building. Where should release notes come
from?

**Choice.** Each package keeps a `CHANGELOG.md` beside its project, written in the pull request that changes it: an
entry under `## Unreleased` starting with Added, Changed, Fixed, Removed, or Upgrading, and an Upgrading entry for a
breaking change saying what a consumer changes. The release publishes the Unreleased sections as a GitHub Release,
Upgrading entries first, and as each NuGet package's release notes. It packs the changelog into every package.
`scripts/mark-released.sh` then gives the entries their version's heading. `changelogs.yml` fails a pull request that
changes a package without an entry, unless it is labeled "no changelog", and `ChangelogTests` holds that a package has
Unreleased entries exactly when its version is past its last release.

The alternative was generating notes from the commit subjects since each package's last release. It costs nothing per
pull request, but a commit touching three packages appears under all three, and nothing records what a consumer has to
do, which matters most before 1.0, when every minor version may break.

**Reason.** The Upgrading entries are what an upgrade needs, and only the author of the change knows them. Writing
them beside the code, like `PublicAPI.Unshipped.txt`, puts them in review with the change. Tying entries to the version
also catches a code change whose version was not raised, which package validation cannot see for an assembly.

**Revisit** if entries prove to restate commit subjects and no Upgrading entries are written, so generated notes would
lose nothing; or after 1.0, if breaking changes become rare enough that a release-time note serves.
