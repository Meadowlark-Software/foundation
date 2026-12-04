<!-- Temporary copy of documents/agents/angular.md (branch main, 2026-12-03), until the sync script exists. Edit it there, not here. -->

# Angular rules

For every Angular client, with `AGENTS.md`. The compiler, lint and format settings are in `templates/angular/`.

## Build

1. **Every client uses the shared `tsconfig.json`, `eslint.config.js` and `.prettierrc.json` and does not weaken them.**
   **Enforced by.** `ng build` with `strictTemplates`; `ng lint`.

2. **Use no browser API newer than the build's target browsers.**
   **Enforced by.** ESLint's `no-restricted-properties` list, which grows as such APIs appear.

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

7. **A component file stays under 300 lines, and its template and styles move to their own files past 100 lines.**
   **Enforced by.** ESLint `max-lines`, for the 300.

## Types

8. **An expected failure is a case of a union discriminated by `outcome`, and every switch over it is exhaustive.**
   **Enforced by.** `switch-exhaustiveness-check`.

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

13. **Read the time from the project's injected clock; only the clock reads `Date`, with a suppression saying so.**
    **Enforced by.** ESLint bans on `Date.now`, `performance.now` and `new Date()`.
