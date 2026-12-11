<!-- Temporary copy of documents/agents/packages.md (commit 0b6c871, 2026-12-10), until the sync script exists. Edit it there, not here. -->

# Packages

Read before changing a package's version, its changelog or how it is released. Only a repository that publishes
packages to a registry, such as nuget.org or npmjs.com, needs this file, and its `AGENTS.md` says when to read it.

1. **A change that can fail a consumer's build or change its behavior raises the repository's version: the minor
   version before 1.0, the major after.**
   Every package the repository publishes, to any registry, shares that one version, set in one place, and a release
   publishes them all at it. A manifest that must carry the version itself, such as a `package.json`, repeats it, and a
   test holds the copies equal. For a package of build settings, a new banned API or a stricter analyzer severity is
   such a change; a looser one is not.
   **Why.** A consumer upgrades every package to one number, and no package depends on another of the repository's at a
   version the two were never built together at.
   **Enforced by.** The project's pack check, which compares each package's public API with the last release's.

2. **A package is released only by CI, from a tag on a commit of the default branch, never by `dotnet nuget push` or
   `npm publish` from a machine.**
   Exception: the first version of a package the registry will not yet let CI publish; the project's `docs/` says how.
   **Why.** A release is then built from reviewed code and published by Trusted Publishing, with no key stored
   anywhere.
   **Enforced by.** The release workflow, which rejects a tag on a commit that is not on the default branch.

3. **A change to what a package ships adds an entry under `## Unreleased` in the repository's one `CHANGELOG.md`,
   under the package's own heading, and a breaking change adds an `**Upgrading**` entry saying what a consumer
   changes.**
   Each entry starts with `**Added**`, `**Changed**`, `**Fixed**`, `**Removed**` or `**Upgrading**`. A change no
   consumer can notice, such as a refactor, needs no entry. A change to every package goes under one heading for them
   all. Release publishes the Unreleased section as the release's notes, then gives it the version's heading; a
   package with no heading under it is released unchanged.
   **Why.** An upgrade is then a read, not a search: the consumer, or the agent upgrading it, follows the Upgrading
   entries instead of finding the breaks by building.
   **Enforced by.** The project's changelog check on each pull request.
