<!-- Temporary copy of documents/agents/packages.md (commit c529556, 2026-12-05), until the sync script exists. Edit it there, not here. -->

# Packages

Read before changing a package's version, its changelog or how it is released. Only a repository that publishes
packages to a registry, such as nuget.org or npmjs.com, needs this file, and its `AGENTS.md` says when to read it.

1. **A change that can fail a consumer's build or change its behavior raises the package's version: the minor version
   before 1.0, the major after.**
   Each package's version is set in its own project file or `package.json`. For a package of build settings, a new
   banned API or a stricter analyzer severity is such a change; a looser one is not.
   **Enforced by.** The project's pack check, which compares a package still at its released version with that release.

2. **A package is released only by CI, from a tag on a commit of the default branch, never by `dotnet nuget push` or
   `npm publish` from a machine.**
   Exception: the first version of a package the registry will not yet let CI publish; the project's `docs/` says how.
   **Why.** A release is then built from reviewed code and published by Trusted Publishing, with no key stored
   anywhere.
   **Enforced by.** The release workflow, which rejects a tag on a commit that is not on the default branch.

3. **A change to what a package ships adds an entry under `## Unreleased` in that package's `CHANGELOG.md`, and a
   breaking change adds an `**Upgrading**` entry saying what a consumer changes.**
   Each entry starts with `**Added**`, `**Changed**`, `**Fixed**`, `**Removed**` or `**Upgrading**`. A change no
   consumer can notice, such as a refactor, needs no entry. Release publishes the Unreleased section as the release's
   notes, then gives it the version's heading.
   **Why.** An upgrade is then a read, not a search: the consumer, or the agent upgrading it, follows the Upgrading
   entries instead of finding the breaks by building.
   **Enforced by.** The project's changelog check on each pull request.
