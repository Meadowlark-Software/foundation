<!-- Temporary copy of documents/agents/angular.md (commit 19d3c4b, 2026-12-07), until the sync script exists. Edit it there, not here. -->

# Angular rules

For every Angular client, with `AGENTS.md`. Packages `ng new` installs and `@meadowlark-software/angular-config`'s
peers are approved.

## Build

1. **Every client takes its compiler, lint and format settings from `@meadowlark-software/angular-config` and does not
   weaken them.**
   **Enforced by.** `ng build` with `strictTemplates`; `ng lint`.

2. **Use no browser API newer than the build's target browsers.**
   **Enforced by.** The config package's list.

## Structure

3. **`core/` holds singletons, `shared/` holds UI, and each feature has its own folder; `core/` and `shared/` never
   import features, and features never import each other.**

4. **Only `*-client.service.ts` files use `HttpClient`, typed from the API's committed OpenAPI document.**
   Responses from the project's own API are trusted at those types; other outside data goes through a decoder.

## Components

5. **Components never opt out of `OnPush`, take dependencies with `inject()`, and use signal inputs, outputs and
   queries.**
   **Enforced by.** `prefer-on-push-component-change-detection`, `prefer-inject`, `prefer-signals`.

6. **The app is zoneless: state reaches templates through signals, such as `toSignal`, never a `subscribe` that sets a
   field.**

6a. **Templates use `@if`, `@for` and `@switch`, and every route but the root loads lazily.**

7. **A component file stays under 300 lines, and its template and styles move to their own files past 100 lines.**
   **Enforced by.** ESLint `max-lines`, for the 300.

## Types

8. **An expected failure is a case of a union discriminated by `outcome`, and every switch over it is exhaustive.**
   **Enforced by.** `switch-exhaustiveness-check`.

8a. **Conditions are booleans: compare strings and numbers explicitly.**
    **Enforced by.** `strict-boolean-expressions`.

9. **Identifiers are branded types, so one kind of ID cannot be passed as another.**

## Text

10. **Every visible string is a message: a sentence is one message with parameters, a count uses plural forms, and
    numbers and dates use the user's locale.**
    Call messages as `m.key()`, never by a computed key. The API sends codes and data, never sentences to display.
    **Enforced by.** `paraglide/no-dynamic-message-access`; the project's message checks.

## Tests

11. **Tests run with Vitest through `ng test`; components are tested through Testing Library, by role and text, and
    checked with axe.**

12. **Code with an invariant gets a `fast-check` property test with a fixed number of runs.**

## Time

13. **Read the time from `Clock` in `@meadowlark-software/angular`; tests use `provideFakeClock`.**
    **Enforced by.** The config package's bans on reading the time.
