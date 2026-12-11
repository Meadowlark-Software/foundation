# @meadowlark-software/angular

What every Meadowlark Angular client shares. It shows no text of its own: the app words everything in its own messages.

```bash
npm install --save-exact @meadowlark-software/angular
```

- **Time.** `Clock` is the one place the time is read; inject it instead of calling `Date.now()`. `injectNow()` is the
  time as a signal that moves on every 30 seconds while the component lives. `{{ time | ago: now() }}` words a time as
  "12 minutes ago" or "in 2 days" in the app's `LOCALE_ID`, and `relativeTime(timeMs, nowMs, locale)` does the same in
  code. Tests provide a clock that stands still with `provideFakeClock(startMs)` from
  `@meadowlark-software/angular/testing`.
- **Loads.** `loadable(request)` turns one request into signals: `state` (loading, ready or failed) and `value`, the last
  value loaded, kept while it loads again. It asks nothing until the first `reload()`, and its state starts as
  loading, so a page calls `reload()` once, such as in its constructor, or shows its loading text for ever.
  `failureOf(error)` names why a request failed (`signIn`, `noAccess`, `gone`, `rateLimited`, `unavailable` and so
  on), for the page to word in its own messages. `problemOf(failure)` reads the
  problem details the API answered with: the `code` naming an expected failure, such as `orderShipped`, the codes for
  each field, and the `traceId`. A failure's `retryAfterSeconds` is the wait the API asked for, by `Retry-After` or the
  problem's own, as it sends a 429 or a 503, or null, for the page to say when to try again.
- **Actions.** `action((id: string) => api.deleteOrder(id), { done: () => orders.reload() })` is one thing a page asks
  the server to do, such as save or delete, as signals: `running`, `pending`, the argument of the run under way, so a
  row can say it is its own, `failure` and `problem`, the failure worded for the person. `run(id)` does nothing while a
  run is under way. `provideFailureWords((failure) => ...)` words every action's failure the same way across the app,
  by its `reason` or its `problemOf(failure)?.code`; a page's own `failed` words it instead, or says nothing by
  answering null.
- **Paged loads.** `pagedLoadable((order, after) => api.orders(order, after))` loads rows a page at a time from an API
  that answers `{ items, next }`, as `ToPageAsync` does. `items` holds every row so far, `loadMore()` asks for the next
  page, and `hasMore` and `loadingMore` drive the "more" button. Like `loadable`, it asks for nothing, and its state
  is loading, until the first `reload(order)`. The API orders the rows, so pass the order as the argument, read from
  the address with `sortOrderFrom`, and `reload` when it changes; `sortRows` is for a table that has every row.
- **Server errors on form fields.** With signal forms, `submit(form, async (f) => { ...; return serverErrorsOf(f,
error); })` shows each code the API gave a field as an error of that kind on it, such as `taken` on `email`, until
  the field changes. A failure that names no field the form has is an error on the form, of the problem's code or else
  the failure's reason. `@angular/forms` is an optional peer, needed only for this.
- **Sign-in.** `provideSession()` points at the API's `MapSession` endpoint, `/api/session`, and the app's sign-in
  page, `/sign-in`, as the repository template and the schematics have them; `provideSession({ url, signInPath })`
  points elsewhere. `canActivate: [signedInGuard]` opens a route only for a signed-in person and
  sends anyone else to `/sign-in?next=...`; `provideHttpClient(withInterceptors([sessionInterceptor]))` does the same
  when the API answers 401 because a session has ended; another site's 401 is left to whoever asked. `Session` holds the
  state as a signal, records a sign-in, and signs out. The sign-in page goes on to `placeAfterSignIn(next)`, which is
  never another site. With the API's `AddOpenIdSignIn`, the sign-in page's button calls
  `session.signInThroughProvider(next)`, which leaves the app for the API's `sign-in` and comes back signed in to
  `next`. In development with no provider, `await session.signsInByName()` is true, and the page shows a form whose
  name `session.signInByName(name)` signs in; a name the API refuses rejects with its answer, for `serverErrorsOf`.
  The session is asked for as the app starts in the browser, so a header can show `session.state()` at once;
  `loadOnStart: false` turns that off, and the guards ask anyway. When the API registers `AddSessionDetails`, the
  session carries its details of the person too, such as the app's own id for them: read them with
  `session.details(isPersonDetails)`, with a type guard of the app's own, which follows the session as `state` does. When the API cannot say who is signed in, such as a
  503 with its database down, a guard fails the navigation unless `whenUnavailable` says otherwise: `'signIn'` sends the
  person to sign in and come back, `'open'` opens the page for its own requests to show the failure.
- **The app's own sign-in.** An API that signs people in its own way, through an `ISessionSignIn` or a
  `[SessionSignIn("api/session")]` controller, answers under the session too, and the app calls it through its own
  client service. For one that sends the browser to another site and back, such as an OAuth provider's, the sign-in
  page calls `session.leaveToSignIn(() => client.start().pipe(map((s) => s.url)), next)`, which goes where the API
  answers, once however often it is clicked, and keeps `next` for the tab; a failure rejects, for the page to word.
  The page the provider comes back to calls `session.finishSignIn(() => client.finish(code, state))`, which gives back
  the API's answer, then asks the session endpoint for the name and roles, even when the call failed;
  `session.signingIn()` is true meanwhile, the guards wait for it, and an answer from before it, such as the one asked
  for on start, is dropped. Then it goes on to `session.takePlaceAfterSignIn()`, which is never the place a sign-in
  finished on, since its code is used. A 401 from anything under the session endpoint, such as that callback, is left
  to the page; the interceptor resolves addresses against the page's base, so `api/session/callback` counts as
  `/api/session`'s. It sees each request as it is when it runs, so list it after any interceptor that rewrites the
  address, such as one that adds the API's prefix: `withInterceptors([apiPrefix, sessionInterceptor])`.
- **Roles.** The signed-in state holds the roles the API answers, from its `AddPersonRoles` or its provider.
  `session.hasRole('admin')` shows only what the person may use, and `canActivate: [roleGuard('admin', 'owner')]`
  opens a route only to a person with one of those roles, sending anyone not signed in to sign in, and anyone else to
  `provideSession({ ..., noAccessPath: '/no-access' })`, or home. The API still checks every request. A guard of the
  app's own, such as one that wraps `signedInGuard`, sends the person to sign in and come back with
  `signInPage(state.url)`, called before its first `await`, as `inject` is.
- **Job board.** `JobOnBoard` is one job as the API's `MapJobBoard` answers it, for an operator's page behind a role:
  `http.get<readonly JobOnBoard[]>('/api/jobs')`.
- **Reload after a deploy.** A deploy renames the app's files, so a tab opened before it fails to load a page.
  `provideRouter(routes, withNavigationErrorHandler(reloadOnStaleChunk))` loads that address afresh, once, and never
  another site's.
- **Page titles.** `providePageTitles(m.app_name())` names each tab "Orders · Shop" from the route's `title`;
  `namePageAfter(() => order()?.number)` renames it once a page has loaded what it shows.
- **Theme.** `ThemeService` keeps the person's choice of light, dark or the system's in this browser and puts
  `theme-light` or `theme-dark` on the root element, for the styles to set `color-scheme` from. Call
  `applyStoredTheme()` first in `main.ts`, so the page is not drawn in the wrong theme first. The choice is kept under
  `meadowlark.theme`; an app that kept it under a key of its own before gives both `provideTheme({ storageKey })` and
  `applyStoredTheme({ storageKey })` that key, so no one's choice is lost.
- **Table sorting.** `nextOrder`, `sortRows` (text in the locale's order with numbers by size, empty values last, ties
  stable) and `sortParamOf` and `sortOrderFrom`, which keep the order in the address.

## Testing

`@meadowlark-software/angular/testing` holds what a client's tests need:

- **A clock that stands still.** `provideFakeClock(startMs)`, then `TestBed.inject(FakeClock).advance(60_000)`.
- **Problem answers.** With `provideHttpClientTesting()`, `flushProblem(http.expectOne('/api/orders'), 409, { code:
'orderShipped' })` answers a request as the API does when `Problems.Failed` refuses it, and `flushInvalid(request, {
email: ['taken'] })` as `Problems.Invalid` does: the same type, title, `code`, `errors` and `traceId`, as
  `application/problem+json`. `{ retryAfterSeconds: 5 }` sends the wait as the API does, as `Retry-After` and in the
  problem. `problemDetails(status, options)` is the body alone, typed as `ProblemDetails`.
- **Accessibility.** `await assertAccessible(fixture.nativeElement)` fails, naming each rule and where it is broken,
  when what a component renders breaks an [axe](https://github.com/dequelabs/axe-core) rule, such as a button with no
  name or an input with no label; `accessibilityViolations` returns them instead, and `{ skip: ['label'] }` leaves
  rules out. Checks run one at a time, since axe does. Under jsdom, which paints nothing, `color-contrast` is left out,
  so check contrast in a browser. Install `axe-core` as a dev dependency to use it:

    ```bash
    npm install --save-dev --save-exact axe-core
    ```

It works with server rendering: nothing touches the browser until it runs in one.
