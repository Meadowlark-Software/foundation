# Feedback on the shared agent rules

Shared rules found to be unclear, contradictory, missing, or wrong for a library repository. Each entry cites the rule,
says what happened, and suggests a change. Take each entry back to `documents`, and remove it once it is resolved there.

- **`csharp 13`, changing a limit.** The rule does not say that an `.editorconfig` section can set a limit, such as
  for a repository's tests. Nor does it say that a type that cannot be split yet records its debt as a ceiling for its
  file, instead of suppressing the limit; `MF0015` then requires lowering the ceiling as the code shrinks. Suggestion:
  say both, once the 16 KiB budget has room.
- **Missing from `AGENTS.md`: look for a package's own before writing one.** Quartermaster has a run-once job of its own
  that `AddRunOnceJob` covers, and Finch has test sites and an OpenAPI check that Web.Testing covers. No rule sends an
  agent to look. [`docs/finding.md`](../docs/finding.md) now lists what the packages offer by task. Suggestion: a rule to
  read it before adding a helper to a service, with its address, because a consumer has no copy.
- **`packages 1`, a change that takes effect without a word.** The rule raises the version for a change of behavior, and
  asks nothing about how a consumer finds out. In 0.21, `WithClient` returned the service instead of the client, so
  Quartermaster's settings moved to another resource and everything still built. Suggestion: a change that alters what a
  consumer's existing code or settings do must fail their build, or their start if only a setting is involved, such as
  by renaming what changed; if neither can be done, its `**Upgrading**` entry says so.
- **`packages 3`, what an addition replaces.** An **Added** entry says what is new, but not which handwritten code it
  makes unnecessary, so services keep code that a package has covered for several versions. `CHANGELOG.md` now ends such
  an entry with **Replaces** and that code. Suggestion: the rule asks for it.
- **`csharp 4`, the check that no longer exists.** The rule is enforced by "the dependency table, solution and package-free
  checks". The dependency table check now reads "no package" from the table itself, and `PackageFreeCheck` is gone.
  Suggestion: name only the dependency table and solution checks.
