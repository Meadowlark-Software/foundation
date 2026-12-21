# @meadowlark-software/angular

Shared services, signals and guards for Meadowlark Angular clients, from loading data to sign-in, page titles and theme.
It shows no text of its own, so the app words everything, and it works with server rendering.

```ts
// app.config.ts
export const appConfig: ApplicationConfig = {
    providers: [
        provideRouter(routes, withNavigationErrorHandler(reloadOnStaleChunk)),
        provideHttpClient(withInterceptors([sessionInterceptor])),
        provideSession(),
        providePageTitles(m.app_name()),
        provideFailureWords((failure) => (failure.reason === 'unavailable' ? m.try_again_soon() : m.went_wrong())),
    ],
};
```

Call `applyStoredTheme()` first in `main.ts`. `reloadOnStaleChunk` reloads a page whose lazy files a deploy removed.

## Loads and actions

`loadable` loads a value as signals, and `action` runs a request the person starts, such as a save, with its `pending`
argument and the `problem` worded by `provideFailureWords` or its own `failed` option. `failureOf` and `problemOf` read
a failed request's `FailureReason` and the API's error codes.

```ts
readonly orders = loadable(() => this.api.orders());
readonly remove = action((id: string) => this.api.deleteOrder(id), { done: () => this.orders.reload() });

constructor() {
    this.orders.reload();
}
```

`pagedLoadable` loads rows a page at a time from an API that returns a `Page`, as the .NET Postgres package's
`ToPageAsync` does, with `loadMore()` and `hasMore` for a "more" button.

```ts
readonly orders = pagedLoadable((order: SortOrder<'placed' | 'total'>, after) => this.api.orders(order, after));
```

The `poll` option loads a value again every period while the tab shows. `pageLoad` gives a page its `PageLoadState`
and the failure in the page's own `LoadFailureWords`, and `debouncedRequest` sends a request whenever a signal settles.

```ts
readonly status = loadable(() => this.api.status(), { poll: { everyMs: 10_000 } });
readonly page = pageLoad(this.status, { signIn: m.status_sign_in, failed: m.status_failed });
readonly quote = debouncedRequest(this.settings, (settings) => this.api.quote(settings));
```

## Server errors on form fields

With signal forms, `serverErrorsOf` shows each code the API gave a field as an error on it, such as `taken` on `email`.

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

## Sign-in and roles

`Session` holds who is signed in as a signal. `signedInGuard` and `sessionInterceptor` send anyone not signed in to the
sign-in page, which navigates to `placeAfterSignIn(next)` afterwards, and `roleGuard` and `Session.hasRole` show only
what the person may use. `SessionSettings` changes the session endpoint and the pages.

```ts
{ path: 'admin', canActivate: [roleGuard('admin')], loadComponent: () => import('./admin/admin-page') },
```

The sign-in page calls `signInThroughProvider(next)` for the .NET Web package's `AddOpenIdSignIn`, or `signInByName`
in development. An app that signs in its own way through another site uses `leaveToSignIn`, then `finishSignIn` and
`takePlaceAfterSignIn` on the page it returns to. `Session.details` reads what the API's `AddSessionDetails` adds.

```ts
await this.session.finishSignIn(() => this.client.finish(code, state));
await this.router.navigateByUrl(this.session.takePlaceAfterSignIn());
```

## Time

Inject `Clock` instead of reading the time. `injectNow()` returns the time as a signal that moves on while the
component lives, and the `ago` pipe and `relativeTime` word a time relative to it, with `RelativeTimeOptions` from
the pipe or `provideRelativeTime`.

```html
{{ order.placedAt | ago: now() : { numeric: 'always', missing: m.never() } }}
```

## Page titles and theme

`providePageTitles` titles each page from its route's `title`, such as "Orders · Shop", and `namePageAfter` replaces it
once the page has loaded what it shows. `ThemeService` stores the person's choice of light, dark or the system's theme
and sets `theme-light` or `theme-dark` on the root element.

```ts
namePageAfter(() => this.order.value()?.number);
this.theme.choose('dark');
```

## Table sorting

`SortHeaderComponent` makes a `th` a button that sorts by its column, `nextOrder` returns the order after it is
clicked, and `sortRows` sorts a table that holds every row. `sortParamOf` and `sortOrderFrom` keep the order in the
address, which `keepInAddress` and `openedWith` write and read.

```html
<th mdlSortHeader column="total" [order]="order()" (sort)="sortBy($event)">{{ m.total() }}</th>
```

```ts
readonly order = signal(sortOrderFrom(openedWith('sort'), COLUMNS, 'placed'));
constructor() {
    keepInAddress(() => ({ sort: sortParamOf(this.order(), 'placed') }));
}
```

`readStored` and `writeStored` keep text in browser storage that may be blocked or full.

## Job board

`JobOnBoard` types each job the .NET Web package's `MapJobBoard` returns, as in `http.get<readonly JobOnBoard[]>`.

## Testing

`@meadowlark-software/angular/testing` provides `provideFakeClock`, responds as the API does with `flushProblem` and
`flushInvalid`, and checks a component against axe with `assertAccessible`, which needs `axe-core` installed. `domOf`,
`textOf` and `wordsOf` read what a component rendered, and `keydown` presses a key as the Angular CDK reads it.

```ts
flushProblem(http.expectOne('/api/orders'), 409, { code: 'orderShipped' });
flushInvalid(http.expectOne('/api/people'), { email: ['taken'] });
await assertAccessible(fixture.nativeElement);
```
