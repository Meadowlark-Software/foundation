<!-- Temporary copy of documents/agents/AGENTS.md (commit 33bf1ac, 2026-12-04), until the sync script exists. Edit it there, not here. -->

# Shared agent rules

**Optimize for the cost of the next change.** Every rule serves this, and it decides what no rule covers.

These apply to every project, with `csharp.md` and `angular.md` for each stack; the project's `AGENTS.md` adds its own
rules and overrides. The bold sentence binds, and `writing-rules.md` says how rules change.

## Before changing anything

1. **Code that breaks a rule is debt, not precedent: new and changed code follows the rule.**
   Known debt is in the project's "Existing code not to copy".

2. **Ask before adding a package, a call to an outside service, or a project reference that changes a boundary.**
   Packages a shared rule names are already approved.

2a. **Pin every dependency: packages and tools by exact version, and third-party CI actions by commit SHA with the
    version in a comment.**

## Design

3. **Expected failures are values a caller can branch on; exceptions are for bugs and broken infrastructure.**
   A seam over a framework API keeps that API's exceptions, so it can replace the API without changing behavior.

4. **Fail loudly where meaning is at stake: reject unknown or corrupt input with an error naming the actual and expected
   values.**
   Be lenient only where it cannot change meaning, with a comment saying so.

5. **Validate data from outside the process where it enters; the rest of the code sees only validated types.**
   Outside means requests, responses, storage, files, configuration, URLs and messages.

6. **Time, randomness and the environment come in as dependencies, never from ambient statics.**
   **Enforced by.** `BannedSymbols.txt` (csharp); ESLint bans on `Date` and `Math.random` (angular).

7. **Never hand-edit generated code: regenerate it and commit it with its source.**
   **Enforced by.** The project's generation check.

8. **Secrets never go in tracked files, logs, messages or error text.**

## Comments and documents

9. **A comment records only what the code cannot (a constraint, an invariant or a rejected alternative) and cites no
   plan, decision, rule ID or ticket.**
   Never restate the code or tell how it evolved. Messages and test names cite nothing either.
   Test inputs for a check that finds citations are exempt.
   **Enforced by.** `MF0005` (csharp), for citations.

10. **Each kind of fact has one home and is linked, not copied: rules in `AGENTS.md`, reasons in decision records,
    operations in `docs/`, upcoming work in plans.**

11. **A choice between real alternatives, or a change to a boundary, gets a decision record: the question, the choice,
    the reason, and when to revisit it.**

## Tests

12. **New or changed behavior gets a test, and a test that guards a shipped bug says what the bug was.**

13. **A test name is a sentence about the property it checks, with no underscores.**
    **Enforced by.** CA1707, in tests too (csharp).

14. **Test a contract where it can break: real files for a file format, a real database engine for persistence.**
    Reach real files through the real implementation of the project's file seam. Substitute a dependency only to test
    the code above it.

15. **Tests never touch the network or depend on files outside the repository; third-party responses are recorded in
    it.**

16. **A boundary test asserts it found what it checks, so a rename fails it.**

## Warnings

17. **Fix warnings; a suppression covers one rule at the narrowest scope, with its reason beside it.**
    **Enforced by.** `TreatWarningsAsErrors` (csharp); ESLint `--max-warnings 0` (angular).

## Commits

18. **Read `commits.md` before committing, pushing, or opening or merging a pull request.**

## Finishing work

19. **Before calling work done, run the project's finish commands, run a change that crosses processes end to end, and
    say what was not checked.**
    For a package, end to end means building a consumer against the packed package. Say in the pull request that the
    commands passed. If a step could not run or needs a live system, say so.
    **Enforced by.** CI, for the finish commands, where the project runs it.
