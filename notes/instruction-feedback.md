# Feedback on the shared agent rules

Rules found unclear, contradictory, missing or wrong for a library repository while working here. Each entry cites the
rule, says what happened, and suggests a change. To be taken back to `documents`, and removed once folded in there.

## `AGENTS 10` and `11`: decision records have no named home

**What happened.** The batch release and the package changelogs each chose between real alternatives, so `AGENTS 11`
asks for a decision record, but no rule says where one goes, and this repository has none. The other repositories
differ: Quartermaster keeps `docs/decisions/decision-*.md`, Factor keeps `docs/decision-*.md`, and `documents` keeps
`notes/`. The reasons for both changes are only in their pull requests.

**Suggestion.** `AGENTS 10` names the folder: "reasons in `docs/decisions/`", which costs one byte of the 15 KiB
budget.

## `writing-rules 16` and `17`: the session files have no room for rules proposed back

**What happened.** Project rules 1, 3 and 4 (raise the version for a consumer-visible change, release only from a tag on
`main`, keep a changelog) are marked "Proposed for the shared set", as `writing-rules 16` asks. They apply to every
repository that publishes a package. But `AGENTS.md`, `csharp.md` and `angular.md` already total 15,345 of their 15,360
bytes, so `writing-rules 17` leaves no room to adopt them there.

**Suggestion.** An on-demand `packages.md`, read before changing a package's version or releasing it, as `commits.md`
is read before committing, holding the three rules; outside the budget like `commits.md`.

## `writing-rules 17`: a library repository's `AGENTS.md` cannot fit 6 KiB

**What happened.** This repository's `AGENTS.md` is 16.8 KB, almost three times its budget. Most of it is the map, the
two package tables and the dependency table, which `RepositoryArchitectureTests` reads, for twelve NuGet packages and
three npm packages; the rules and overrides are a small part. Factor moved its dependency table to `docs/` for the
same reason, but here the check reads it from `AGENTS.md`.

**Suggestion.** Say whether a library repository's map and tables may live in `docs/`, linked from `AGENTS.md`, with
the dependency check pointed at that file, or whether the budget is larger for a repository of packages.
