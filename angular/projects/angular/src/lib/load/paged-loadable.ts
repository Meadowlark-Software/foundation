import type { Signal } from '@angular/core';
import { computed, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import type { Observable } from 'rxjs';
import { Subject, catchError, map, of, startWith, switchMap } from 'rxjs';
import type { Failure } from './failure';
import { failureOf } from './failure';

/** One page of rows as the API answers it: the rows, and the cursor to the next page, or null after the last. */
export interface Page<T> {
    readonly items: readonly T[];
    readonly next: string | null;
}

/** Where the latest page's load stands: under way, done, or failed. */
export type PageState =
    | { readonly state: 'loading' }
    | { readonly state: 'ready' }
    | { readonly state: 'failed'; readonly failure: Failure };

/** Rows a page loads a page at a time, as signals. */
export interface PagedLoadable<T, A> {
    /** Where the latest page's load stands, the first or a later one. */
    readonly state: Signal<PageState>;
    /** Every row loaded so far, in the API's order, kept while more load and after a load fails. */
    readonly items: Signal<readonly T[]>;
    /** Whether the API has rows after these. */
    readonly hasMore: Signal<boolean>;
    /** Whether a page after the first is loading, for a "more" button to show. */
    readonly loadingMore: Signal<boolean>;
    /** Loads the first page with the argument given, such as the order from the address, dropping the rows and any load under way. */
    reload(argument: A): void;
    /** Loads the page after the rows so far, or tries again after a failure; does nothing while one loads or when none is left. */
    loadMore(): void;
}

interface PageRequest<A> {
    readonly argument: A;
    readonly after: string | null;
}

interface Step<T> {
    readonly page: Page<T> | null;
    readonly state: PageState;
    readonly after: string | null;
}

/**
 * Rows the API pages through by cursor, as `ToPageAsync` in Meadowlark.Foundation.Persistence.Postgres answers, loaded a page at a time and
 * kept together. The API orders them: pass the order as the argument, such as `sortOrderFrom` of the address, and
 * reload when it changes, since rows sorted in the browser would not be in order with the pages still to come. Nothing
 * is asked until the first `reload`. Call it where `inject` may be called; loads stop when the component goes.
 */
export function pagedLoadable<T, A = void>(
    request: (argument: A, after: string | null) => Observable<Page<T>>,
): PagedLoadable<T, A> {
    const requests = new Subject<PageRequest<A>>();
    const state = signal<PageState>({ state: 'loading' });
    const items = signal<readonly T[]>([]);
    const next = signal<string | null>(null);
    const current = signal<PageRequest<A> | null>(null);

    requests
        .pipe(
            switchMap((asked) =>
                request(asked.argument, asked.after).pipe(
                    map((page): Step<T> => ({ page, state: { state: 'ready' }, after: asked.after })),
                    catchError((error: unknown) =>
                        of<Step<T>>({
                            page: null,
                            state: { state: 'failed', failure: failureOf(error) },
                            after: asked.after,
                        }),
                    ),
                    startWith<Step<T>>({ page: null, state: { state: 'loading' }, after: asked.after }),
                ),
            ),
            takeUntilDestroyed(),
        )
        // the subscription is the loadable's own and ends with the component; pages read the signals
        .subscribe((step) => {
            state.set(step.state);
            if (step.page !== null) {
                const page = step.page;
                items.update((loaded) => (step.after === null ? page.items : [...loaded, ...page.items]));
                next.set(page.next);
            }
        });

    return {
        state: state.asReadonly(),
        items: items.asReadonly(),
        hasMore: computed(() => next() !== null),
        loadingMore: computed(() => state().state === 'loading' && items().length > 0),
        reload: (argument: A) => {
            const asked = { argument, after: null };
            current.set(asked);
            items.set([]);
            next.set(null);
            requests.next(asked);
        },
        loadMore: () => {
            const asked = current();
            const after = next();
            if (asked === null || after === null || state().state === 'loading') {
                return;
            }

            requests.next({ argument: asked.argument, after });
        },
    };
}
