# @meadowlark-software/angular

Provides shared services, signals, and guards for Meadowlark Angular clients, such as for loading data, sign-in, page
titles, and themes. The library has no display text of its own; the app supplies it. It works with server rendering.

```ts
// app.config.ts
export const appConfig: ApplicationConfig = {
    providers: [
        provideRouter(routes, withNavigationErrorHandler(reloadOnStaleChunk)),
        provideHttpClient(withInterceptors([sessionInterceptor])),
        provideSession(),
        providePageTitles(m.app_name()),
        provideFailureWords({ failed: m.went_wrong, unavailable: m.try_again_soon }),
    ],
};
```

Call `applyStoredTheme()` first in `main.ts`. `reloadOnStaleChunk` reloads the page when a deploy has removed one of its
lazy-loaded files.

## Loads and actions

`loadable` loads a value as signals. `action` runs a request the user starts, such as a save. Its `pending` signal holds
the request's argument, and its `problem` signal holds the failure's text. `failureOf` and `problemOf` return a failed request's `FailureReason` and the API's error codes.

```ts
readonly orders = loadable(() => this.api.orders());
readonly remove = action((id: string) => this.api.deleteOrder(id), { onDone: () => this.orders.reload() });

constructor() {
    this.orders.reload();
}
```

A request is an observable or a promise. `reloadOnChange` loads a value again whenever its argument changes, and waits
while the argument is `undefined`.

```ts
readonly order = loadable((id: string) => this.api.order(id));

constructor() {
    reloadOnChange(this.order, () => this.orderId());
}
```

`pagedLoadable` loads rows a page at a time from an API that returns a `Page`, as `ToPageAsync` in the .NET Postgres
package does. Use `loadMore()` and `hasMore` for a "more" button. Its state stays ready with the rows while a later page
loads or fails, and `moreFailure` holds that page's failure.

```ts
readonly orders = pagedLoadable((order: SortOrder<'placed' | 'total'>, after) => this.api.orders(order, after));
```

The `poll` option reloads a value at an interval. `pageLoad` provides a load of either kind as a page shows it: its
`PageLoadState`, its value while ready, and its `problem`, the failure's text. `debouncedRequest` sends a request when a signal has stopped changing.

```ts
readonly status = loadable(() => this.api.status(), { poll: { everyMs: 10_000 } });
readonly page = pageLoad(this.status, { signIn: m.status_sign_in, failed: m.status_failed });
readonly quote = debouncedRequest(this.settings, (settings) => this.api.quote(settings));
```

## Words for failures

`provideFailureWords` gives the app's text for a failure, by reason. `pageLoad` and `action` take the text for the
reasons they word differently. For each failure, the first of these that exists is shown: the page's text for the
reason, the app's text for the reason, the page's `failed`, and the app's `failed`. Creating an action or a page's load
throws an error if a failure would show nothing.

```ts
readonly page = pageLoad(this.orders, { signIn: m.orders_sign_in, failed: m.orders_failed });
readonly rename = action((name: string) => this.api.rename(name), {
    words: { conflict: (_, name) => m.name_taken({ name }), failed: () => m.rename_failed() },
});
```

`injectFailureWords` returns the same words as a function, such as for a form.

## Server errors on form fields

With signal forms, `serverErrorsOf` turns each error code the API returns for a field into an error on that field, such
as `taken` on `email`. A failure that names no field becomes an error on the form, with the text from `words`.

```ts
private readonly words = injectFailureWords({ failed: m.order_not_placed });

submit(this.form, async (form) => {
    try {
        await firstValueFrom(this.orders.place(this.model()));
        return undefined;
    } catch (error) {
        return serverErrorsOf(form, error, this.words);
    }
});
```

## Sign-in and roles

`Session` provides the signed-in user as a signal. `signedInGuard` and `sessionInterceptor` send a user who is not
signed in to the sign-in page, which navigates to `placeAfterSignIn(next)` afterward. Use `roleGuard` and
`Session.hasRole` to show only what the user is allowed to use, and `SessionSettings` to change the session endpoint and
the pages.

```ts
{ path: 'admin', canActivate: [roleGuard('admin')], loadComponent: () => import('./admin/admin-page') },
```

The sign-in page calls `signInThroughProvider(next)` for `AddOpenIdSignIn` in the .NET Web package, or `signInByName` in
development. If the app has its own sign-in through another site, call `leaveToSignIn`, then `finishSignIn` and
`takePlaceAfterSignIn` on the page the user returns to. `Session.details` returns what the API's `AddSessionDetails`
adds. `Session.signInFailed` is `true` when the browser has just come back from `AddOpenIdSignIn`'s provider without
signing in, so that the page can say so.

```ts
await this.session.finishSignIn(() => this.client.finish(code, state));
await this.router.navigateByUrl(this.session.takePlaceAfterSignIn());
```

## Time

Inject `Clock` to read the time. `injectNow()` returns the time as a signal that updates while the component exists. The
`ago` pipe and `relativeTime` format a time relative to it. Pass `RelativeTimeOptions` to either, or set them for every
pipe with `provideRelativeTime`.

```html
{{ order.placedAt | ago: now() : { numeric: 'always', missing: m.never() } }}
```

## Navigation and the clipboard

Call `focusHeadingOnNavigation()` in the constructor of the component that holds the router outlet. It moves the focus to
each new page's heading, so that a screen reader announces the page.

`clipboardCopy` copies text, and its `outcome` signal is `'copied'` or `'failed'` for a moment afterward.

```ts
readonly link = clipboardCopy();
```

```html
<button type="button" (click)="link.copy(url())">{{ link.outcome() === 'copied' ? m.copied() : m.copy_link() }}</button>
@if (link.outcome() === 'failed') {
    <p role="alert">{{ m.copy_failed() }}</p>
}
```

## Page titles and theme

`providePageTitles` sets each page's title from its route's `title`, such as "Orders · Shop". `namePageAfter` replaces
it with one from the page's content after it loads. `ThemeService` stores the user's choice of the light, dark, or
system theme, and sets the class `theme-light` or `theme-dark` on the root element.

```ts
namePageAfter(() => this.order.value()?.number);
this.theme.choose('dark');
```

## Table sorting

`SortHeaderComponent` adds a button to a `th` that sorts by its column. `nextOrder` returns the order after a click, and
`sortRows` sorts a table that holds every row. To keep the order in the address, convert it with `sortParamOf` and
`sortOrderFrom`, and write and read it with `keepInAddress` and `openedWith`.

```html
<th mdlSortHeader column="total" [order]="order()" (sort)="sortBy($event)">{{ m.total() }}</th>
```

```ts
readonly order = signal(sortOrderFrom(openedWith('sort'), COLUMNS, 'placed'));
constructor() {
    keepInAddress(() => ({ sort: sortParamOf(this.order(), 'placed') }));
}
```

`readStored` and `writeStored` read and write text in browser storage, and do not throw when it is blocked or full.

## Testing

`@meadowlark-software/angular/testing` provides test helpers. `provideFakeClock` sets the time, `provideFakeSession`
signs a user in or out with no request, in place of `provideSession`, and `provideFakeNavigation` records the full page
loads, which `TestBed.inject(FakeNavigation).visited` lists. `flushProblem` and `flushInvalid` respond with the API's problem
details, and `assertAccessible` checks an element with axe, which requires `axe-core`. `domOf`, `textOf`, and `wordsOf` read what a component rendered, and `keydown` creates a key press that the
Angular CDK recognizes.

```ts
TestBed.configureTestingModule({ providers: [provideFakeSession({ name: 'Ada', roles: ['admin'] }), provideFakeNavigation()] });
flushProblem(http.expectOne('/api/orders'), 409, { code: 'orderShipped' });
flushInvalid(http.expectOne('/api/people'), { email: ['taken'] });
await assertAccessible(fixture.nativeElement);
```
