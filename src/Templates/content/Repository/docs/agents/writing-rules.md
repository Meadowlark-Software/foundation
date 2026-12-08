<!-- Temporary copy of documents/agents/writing-rules.md (commit bffbe68, 2026-12-07), until the sync script exists. Edit it there, not here. -->

# Writing rules

How a rule is written, changed and retired, in the shared files and in each project's `AGENTS.md`. Read this before
changing a rule, not before following one.

## Shape

1. **A rule is one obligation, stated in its first sentence, in bold, and that sentence is the whole of what binds.**
   It must stand alone: a reader who stops there knows what to do. Obligations that are always applied together may
   share one sentence.

   **Why.** People skim the bold sentences and tools extract them. Anything after the bold sentence is context, and
   context that binds is a second rule.

2. **What follows the obligation is optional and comes in this order: detail, `**Why.**`, `**Enforced by.**`.**
   Detail narrows the obligation: exceptions and the model to copy. `**Why.**` gives the reason in a sentence or two.
   `**Enforced by.**` names the analyzer, setting or test that fails when the rule is broken.

3. **A rule with no `**Enforced by.**` line is enforced by review only.**

   **Why.** A rule enforced by neither the build nor a test drifts. The missing line keeps that gap visible without a
   marker on every rule.

4. **Prefer enforcement to prose: when an analyzer, compiler setting, lint rule or test can express a rule, add it, and
   reduce the rule to the obligation and a pointer to it.**
   A rule whose enforcement would block good code stays review-only, and says why.

5. **A rule belongs here only if it applies to every change.**
   A project's map, commands and boundaries go in its own `AGENTS.md`. How to run, deploy or regenerate goes in `docs/`,
   with a one-line pointer. History goes in decision records. Rationale too long for two sentences goes in a decision
   record, and the rule points to it.

## Wording

6. **Write concise American English: the shortest wording that fully states the rule, in plain technical words.**
   Brevity never drops a caveat, a warning or a step that affects correctness.

7. **State the obligation directly, in the present tense: "Seal classes by default", not "You should consider
   sealing".**
   Avoid "should", "try to", "where possible" and "generally". If a rule has exceptions, list them.

8. **Shared rules use generic examples; project rules name a real type or file as the model to copy.**

9. **A rule states what is true now, not how it came to be.**
   "Replaced the old X" and dates of past changes belong in decision records and commit messages.

## IDs

10. **Each file numbers its rules, and once the sync script first vendors a file, a number never changes or gets
    reused.**
    New rules are appended. A rule that belongs beside an existing one takes a letter suffix (`12a`) instead of shifting
    the rules after it. Cite a shared rule by file and number (`csharp 12`) and a project rule by number alone. A
    hand-copied draft does not freeze numbers.

11. **A retired rule keeps its number, its text becomes `**RESCINDED**`, and it names its replacement, if any.**
    The reason goes in the decision record that retired it.

## Changing rules

12. **Change a rule only with the maintainer's agreement, and change its enforcement in the same change.**
    A rule and its check that disagree are worse than either alone.

13. **A rule change that chooses between real alternatives gets a decision record**: the question, the choice and the
    reason.

14. **Code that breaks a rule is debt, not precedent: new and changed code follows the rule.**
    Known debt is listed in the project's "Existing code not to copy", which only shrinks. A test that enforces a rule
    may carry a list of exceptions that also only shrinks.

## Project overrides

15. **A project that differs from a shared rule says so in its `AGENTS.md`, under "Overrides", as
    "Differs from `<file> <number>`: <what it does instead>, because <reason>."**
    An override without a reason is not valid. A suppression that carries an override out gives the reason without the
    rule's ID, which `MF0005` refuses; the entry in `AGENTS.md` cites it.

16. **A general lesson learned in a project is proposed back to the shared set, not kept as a local rule.**
    Until it is adopted, the project keeps it as a project rule marked "Proposed for the shared set".

## Size

17. **The shared files a session loads (`AGENTS.md`, `csharp.md`, `typescript.md`, `angular.md`) stay under 16 KiB
    (16,384 bytes) together, and a project's `AGENTS.md` under 6 KiB (6,144 bytes).**
    They load into every agent session. This file, `commits.md`, `packages.md` and `conversion.md` are read only when
    needed, so they are outside the budget. A file over its budget is cut: move detail to `docs/` or an on-demand file,
    replace prose with enforcement, or remove rules that no longer catch anything. A project's map and its tables, of
    packages or dependencies, are detail: past the budget they move to `docs/`, which `AGENTS.md` links and sums up in a
    line each, and a check that reads a table reads it there.
