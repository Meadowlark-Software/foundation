# @meadowlark-software/angular

Shared services, signals and guards for Meadowlark Angular clients. It shows no text of its own; the app words
everything it shows.

```bash
npm install --save-exact @meadowlark-software/angular
```

It works with server rendering: nothing touches the browser until it runs in one.

## Time

Inject `Clock` instead of calling `Date.now()`. `injectNow()` returns the current time as a signal that updates every
30 seconds while the component lives. The `ago` pipe formats a time relative to it in the app's `LOCALE_ID`, such as
"12 minutes ago" or "in 2 days"; `relativeTime` does the same in code.

```html
{{ order.placedAt | ago: now() }}
```

## Loads

`loadable(request)` loads a value as signals: `state` (`loading`, `ready` or `failed`) and `value`, the last value
loaded, which is kept while reloading. Nothing loads until the first `reload()`, and the state stays `loading` until
then, so call `reload()` once, such as in the constructor.

`failureOf(error)` returns why a request failed as a `reason` (`signIn`, `noAccess`, `gone`, `rateLimited`,
`unavailable` and others), for the page to word. A failure's `retryAfterSeconds` is the wait the API asked for on a 429
or 503, or `null`. `problemOf(failure)` reads the API's problem details: the `code` of an expected failure, such as
`orderShipped`, the error codes of each field, and the `traceId`.

## Actions

`action(request, options)` runs a request the person starts, such as a save or delete, as signals: `running`,
`pending` (the running argument, so a row can tell it is its own), `failure`, and `problem`, the failure worded for the
person. `run()` does nothing while a run is in progress.

```ts
readonly remove = action((id: string) => this.api.deleteOrder(id), { done: () => this.orders.reload() });
```

`provideFailureWords((failure) => ...)` words every action's failure the same way across the app, by its `reason` or
its problem's `code`. An action's own `failed` option takes precedence, and can return `null` to show nothing.

## Paged loads

`pagedLoadable((order, after) => api.orders(order, after))` loads rows a page at a time from an API that returns
`{ items, next }`, as `ToPageAsync` does. `items` holds every row so far, `loadMore()` loads the next page, and `hasMore`
and `loadingMore` drive a "more" button. As with `loadable`, nothing loads until the first `reload(order)`.

The API orders the rows, so pass the order as the argument, read from the address with `sortOrderFrom`, and call
`reload` when it changes. Use `sortRows` only for a table that has every row.

## Server errors on form fields

With signal forms, `serverErrorsOf(form, error)` shows each code the API gave a field as an error of that kind on it,
such as `taken` on `email`, until the field changes. A failure that names no field of the form becomes an error on the
form, of the problem's code or else the failure's reason. `@angular/forms` is an optional peer dependency, needed only
for this.

```ts
submit(this.form, async (form) => {
    try {
        await firstValueFrom(this.orders.place(this.model()));
        return undefined;
    } catch (error) {
        return serverErrorsOf(form, error);
    }
});
```

## Sign-in

```ts
providers: [
    provideSession(),
    provideHttpClient(withInterceptors([sessionInterceptor])),
],
```

`provideSession()` uses the API's session endpoint at `/api/session` and the app's sign-in page at `/sign-in`, as the
repository template does; pass `{ url, signInPath }` to change them. The session loads when the app starts in the
browser, so a header can show `session.state()` at once; `loadOnStart: false` turns that off, and the guards load it
anyway.

- `canActivate: [signedInGuard]` allows a route only for a signed-in person and sends anyone else to
  `/sign-in?next=...`.
- `sessionInterceptor` does the same when a request to this site fails with 401. List it after any interceptor that
  rewrites the address: `withInterceptors([apiPrefix, sessionInterceptor])`. A 401 from another site, or from the
  session endpoint or under it, is left to the caller.
- `Session` holds the state as a signal and signs out. After signing in, the sign-in page navigates to
  `placeAfterSignIn(next)`, which is never on another site.
- With the API's `AddOpenIdSignIn`, the sign-in button calls `session.signInThroughProvider(next)`.
- In development with no provider, `await session.signsInByName()` is `true`, and the page shows a form that calls
  `session.signInByName(name)`. A name the API refuses rejects with its response, for `serverErrorsOf`.
- When the API registers `AddSessionDetails`, `session.details(isPersonDetails)` returns the person's details, given a
  type guard of the app's own. It updates with the session, as `state` does.
- When the API cannot say who is signed in, such as on a 503, the guards fail the navigation. Set `whenUnavailable` to
  `'signIn'` to send the person to sign in, or `'open'` to open the page and let it show its own failures.

## The app's own sign-in

An API that signs people in its own way, through an `ISessionSignIn` or a `[SessionSignIn("api/session")]` controller,
answers under the session endpoint, and the app calls it through its own client service. For a sign-in on another site,
such as an OAuth provider's:

1. The sign-in page calls `session.leaveToSignIn(() => client.start().pipe(map((s) => s.url)), next)`, which navigates
   to the address the API returns, once however often it is clicked, and stores `next` for the tab. A failure rejects,
   for the page to word.
2. The page the provider returns to calls `session.finishSignIn(() => client.finish(code, state))`, which returns the
   API's response and then reloads the session, even if the call failed. `session.signingIn()` is `true` meanwhile, and
   the guards wait for it.
3. It then navigates to `session.takePlaceAfterSignIn()`, which is never the page the sign-in finished on.

## Roles

The signed-in state holds the roles the API returns, from its `AddPersonRoles` or its provider.
`session.hasRole('admin')` shows only what the person may use, and `canActivate: [roleGuard('admin', 'owner')]` allows
a route only for a person with one of those roles. It sends anyone not signed in to sign in, and anyone else to
`provideSession({ noAccessPath: '/no-access' })`, or home. The API still checks every request.

An app's own guard, such as one that wraps `signedInGuard`, gets the sign-in page's address from
`signInPage(state.url)`, called before its first `await`.

## Job board

`JobOnBoard` is the type of each job the API's `MapJobBoard` returns, for an operator's page behind a role:

```ts
http.get<readonly JobOnBoard[]>('/api/jobs');
```

## Reload after a deploy

A deploy renames the app's files, so a tab opened before it fails to load a lazy page.
`provideRouter(routes, withNavigationErrorHandler(reloadOnStaleChunk))` reloads that address once, and never one on
another site.

## Page titles

`providePageTitles(m.app_name())` titles each page from its route's `title`, such as "Orders · Shop".
`namePageAfter(() => order()?.number)` replaces the title once the page has loaded what it shows.

## Theme

`ThemeService` stores the person's choice of light, dark or the system's theme in this browser and sets `theme-light`
or `theme-dark` on the root element, for the styles to set `color-scheme` from. Call `applyStoredTheme()` first in
`main.ts`, so the page is not first shown in the wrong theme.

The choice is stored under `meadowlark.theme`. An app that stored it under its own key before passes that key to both
`provideTheme({ storageKey })` and `applyStoredTheme({ storageKey })`, so no one's choice is lost.

## Table sorting

`nextOrder` returns the order after a heading is clicked, and `sortRows` sorts rows: text in the locale's order with
numbers by size, empty values last, and ties kept in order. `sortParamOf` and `sortOrderFrom` keep the order in the
address.

## Testing

`@meadowlark-software/angular/testing` holds what a client's tests need.

- **Clock.** `provideFakeClock(startMs)` provides a clock that stands still; move it with
  `TestBed.inject(FakeClock).advance(60_000)`.
- **Problem responses.** With `provideHttpClientTesting()`, `flushProblem` responds as the API does when
  `Problems.Failed` refuses a request, and `flushInvalid` as `Problems.Invalid` does. `{ retryAfterSeconds: 5 }` sends
  the wait as the API does. `problemDetails(status, options)` returns the body alone.

    ```ts
    flushProblem(http.expectOne('/api/orders'), 409, { code: 'orderShipped' });
    flushInvalid(http.expectOne('/api/people'), { email: ['taken'] });
    ```

- **Accessibility.** `await assertAccessible(fixture.nativeElement)` fails, naming each broken rule and where, when a
  component breaks an [axe](https://github.com/dequelabs/axe-core) rule, such as a button with no name.
  `accessibilityViolations` returns the violations instead, and `{ skip: ['label'] }` skips rules. Under jsdom,
  `color-contrast` is skipped, so check contrast in a browser. Install `axe-core` to use it:

    ```bash
    npm install --save-dev --save-exact axe-core
    ```
