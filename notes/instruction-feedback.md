# Feedback on the shared agent rules

Rules found unclear, contradictory, missing or wrong for a library repository while working here. Each entry cites the
rule, says what happened, and suggests a change. To be taken back to `documents`, and removed once folded in there.

## `writing-rules 17`: a library repository's `AGENTS.md` cannot fit 6 KiB

**What happened.** This repository's `AGENTS.md` is 16.8 KB, almost three times its budget. Most of it is the map, the
two package tables and the dependency table, which `RepositoryArchitectureTests` reads, for twelve NuGet packages and
three npm packages; the rules and overrides are a small part. Factor moved its dependency table to `docs/` for the
same reason, but here the check reads it from `AGENTS.md`.

**Suggestion.** Say whether a library repository's map and tables may live in `docs/`, linked from `AGENTS.md`, with
the dependency check pointed at that file, or whether the budget is larger for a repository of packages.

## `AGENTS 9`: name `MF0010` as enforcing plan and decision citations

**What happened.** `Meadowlark.Foundation.Build` 0.5.0 adds `MF0010`, which reports a comment citing a plan or decision
record by its file, such as `docs/plan-deletion.md`. It is separate from `MF0005`, which reports rule IDs, so a
repository with many such comments, as Factor has about 760, can turn it off while it rewrites them.

**Suggestion.** Change the rule's line to "**Enforced by.** `MF0005` (csharp), for rule citations, and `MF0010`
(csharp), for plan and decision files."
