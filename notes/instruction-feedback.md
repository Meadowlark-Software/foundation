# Feedback on the shared agent rules

Rules found unclear, contradictory, missing or wrong for a library repository while working here. Each entry cites the
rule, says what happened, and suggests a change. To be taken back to `documents`, and removed once folded in there.

## Unclear

43. **`csharp 4`, which projects are package-free.** The rule says a project "the table marks package-free" references
    no package, but the dependency table has no such mark. Here the table writes "No project and no package" for
    `Hosting`, `Platform` and `Templates`, and the package-free check takes its own list, `Hosting` and `Platform`, in
    `RepositoryArchitectureTests`, so the table and the check can disagree without either failing. Numbered after
    the 42 items already folded into `documents`.
    **Suggested.** Either word the rule after the table's own phrase, "a project the table gives no package references
    none", or have the package-free check read the table and treat each "no package" row as package-free, so the
    table is the one list.
