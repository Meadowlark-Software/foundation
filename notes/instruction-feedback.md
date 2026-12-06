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

## `csharp 14`: whether a test's `!` needs a comment

**What happened.** Factor's tests hold about a thousand null-forgiving `!` with no comment, mostly on a value the test
has just set up or asserted, such as `result.Value!` after `Assert.NotNull(result.Value)`. A comment on each would say
what the line above already shows, so Factor turned `MF0003` off in all its tests, which also stops it reporting
`ThrowIfNull` there. Backlog item 9, that `MF0003` misses `!` in local functions, came from this: a bare `!` in a local
function is reported, and Factor saw none only because the analyzer was off.

**Suggestion.** Add "14's comment on `!`" to the rules that do not apply to tests, and have `MF0003` skip that part in
test code, so tests still drop null guards.
