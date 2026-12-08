<!-- Temporary copy of documents/agents/typescript.md (commit bffbe68, 2026-12-07), until the sync script exists. Edit it there, not here. -->

# TypeScript rules

For every TypeScript project, with `AGENTS.md`; an Angular client adds `angular.md`.
`@meadowlark-software/typescript-config`'s peers are approved.

1. **Every project takes its compiler, lint and format settings from `@meadowlark-software/typescript-config`, or a
   framework's package built on it, and does not weaken them.**
   **Enforced by.** `tsc`; ESLint.

2. **An expected failure is a case of a union discriminated by `outcome`, and every switch over it is exhaustive.**
   **Enforced by.** `switch-exhaustiveness-check`.

3. **Conditions are booleans: compare strings and numbers explicitly.**
   **Enforced by.** `strict-boolean-expressions`.

4. **Identifiers are branded types, so one kind of ID cannot be passed as another.**

5. **Outside data goes through a decoder; only the project's own API is trusted at the types its committed OpenAPI
   document gives.**

6. **Code with an invariant gets a `fast-check` property test with a fixed number of runs.**

7. **Code takes the time from a clock and randomness as a dependency, so a test can set both.**
   **Enforced by.** The config package's bans on reading them.
