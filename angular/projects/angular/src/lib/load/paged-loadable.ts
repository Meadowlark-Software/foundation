import type { Signal } from '@angular/core';
import { computed, signal, untracked } from '@angular/core';
import type { Observable } from 'rxjs';
import { catchError, defer, map, throwError } from 'rxjs';
import type { Failure } from './failure';
import { failureOf } from './failure';
import type { LoadState } from './loadable';
import { loadable } from './loadable';
import { problemOf } from './problem';

/** The code of the problem `OkOrBadCursor` in `Meadowlark.Foundation.Web` returns for a cursor that is not valid. */
const BAD_CURSOR = 'badCursor';

/** Represents one page of rows from the API. */
export interface Page<T> {
    /** The page's rows. */
    readonly items: readonly T[];
    /** The cursor of the next page, or `null` after the last page. */
    readonly next: string | null;
}

/** Represents rows loaded a page at a time, as signals. */
export interface PagedLoadable<T, A> {
    /**
     * The state of the rows: loading or failed for the first page, then ready with every row loaded so far.
     *
     * @remarks
     * It stays ready while a later page loads and after one fails, so {@link pageLoad} keeps showing the rows.
     */
    readonly state: Signal<LoadState<readonly T[]>>;
    /** The rows loaded so far, in the API's order, or none until the first page arrives. */
    readonly items: Signal<readonly T[]>;
    /** Whether the API has more rows. */
    readonly hasMore: Signal<boolean>;
    /** Whether a page after the first is loading. */
    readonly loadingMore: Signal<boolean>;
    /** The failure of the latest page after the first, or `null` if it did not fail. {@link PagedLoadable.loadMore} retries it. */
    readonly moreFailure: Signal<Failure | null>;
    /**
     * Loads the first page, clearing the rows and canceling any load in progress.
     *
     * @param argument - The argument to pass to the request, such as the sort order.
     */
    reload(argument: A): void;
    /**
     * Loads the next page, or retries it if it failed.
     *
     * @remarks
     * Does nothing while a page is loading, when there are no more rows, or when the first page failed; call
     * {@link PagedLoadable.reload} to retry the first page. If the API refuses the cursor as `badCursor`, such as after a
     * deploy that changed the order, the first page loads instead and replaces the rows.
     */
    loadMore(): void;
}

interface PageRequest<A> {
    readonly argument: A;
    readonly after: string | null;
}

/**
 * Creates a {@link PagedLoadable} that loads rows a page at a time from an API that pages by cursor, such as with
 * `ToPageAsync` in `Meadowlark.Foundation.Persistence.Postgres`.
 *
 * @remarks
 * Call it in an injection context; loading stops when the component is destroyed. Nothing loads until the first
 * {@link PagedLoadable.reload}. The API orders the rows: pass the order as the argument, such as from
 * {@link sortOrderFrom}, and reload when it changes, such as with {@link reloadOnChange}.
 *
 * @param request - A function that returns the request for an argument and the cursor of the page to load, or `null` for the first page, as an observable or a promise.
 * @returns The paged loadable.
 */
export function pagedLoadable<T, A = void>(
    request: ((argument: A, after: string | null) => Observable<Page<T>>) | ((argument: A, after: string | null) => Promise<Page<T>>),
): PagedLoadable<T, A> {
    const items = signal<readonly T[]>([]);
    const next = signal<string | null>(null);
    const current = signal<PageRequest<A> | null>(null);
    /** Whether the first page has arrived since the last reload. */
    const started = signal(false);
    const pageOf = ({ argument, after }: PageRequest<A>): Observable<{ readonly page: Page<T>; readonly after: string | null }> =>
        defer(() => request(argument, after)).pipe(
            map((page) => ({ page, after })),
            // The first page has no cursor to refuse, so this starts again only once.
            catchError((error: unknown) =>
                after !== null && problemOf(failureOf(error))?.code === BAD_CURSOR ? pageOf({ argument, after: null }) : throwError(() => error),
            ),
        );
    const pages = loadable(pageOf, {
        onReady: ({ page, after }) => {
            items.update((loaded) => (after === null ? page.items : [...loaded, ...page.items]));
            next.set(page.next);
            started.set(true);
        },
    });
    const state = computed((): LoadState<readonly T[]> => {
        if (started()) {
            return { state: 'ready', value: items() };
        }

        const first = pages.state();
        return first.state === 'failed' ? first : { state: 'loading' };
    });

    return {
        state,
        items: items.asReadonly(),
        hasMore: computed(() => next() !== null),
        loadingMore: computed(() => started() && pages.state().state === 'loading'),
        moreFailure: computed(() => {
            const latest = pages.state();
            return started() && latest.state === 'failed' ? latest.failure : null;
        }),
        reload: (argument: A) => {
            const first = { argument, after: null };
            current.set(first);
            items.set([]);
            next.set(null);
            started.set(false);
            pages.reload(first);
        },
        loadMore: () => {
            untracked(() => {
                const first = current();
                const after = next();
                if (first === null || after === null || pages.state().state === 'loading') {
                    return;
                }

                pages.reload({ argument: first.argument, after });
            });
        },
    };
}
