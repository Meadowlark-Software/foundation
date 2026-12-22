import type { Signal } from '@angular/core';
import { computed, signal } from '@angular/core';
import type { Observable } from 'rxjs';
import { map } from 'rxjs';
import type { Failure } from './failure';
import { loadable } from './loadable';

/** Represents one page of rows from the API. */
export interface Page<T> {
    /** The page's rows. */
    readonly items: readonly T[];
    /** The cursor of the next page, or `null` after the last page. */
    readonly next: string | null;
}

/** Represents the state of a page's load: loading, ready, or failed. */
export type PageState = { readonly state: 'loading' } | { readonly state: 'ready' } | { readonly state: 'failed'; readonly failure: Failure };

/** Represents rows loaded a page at a time, as signals. */
export interface PagedLoadable<T, A> {
    /** The state of the latest page's load. */
    readonly state: Signal<PageState>;
    /** The rows loaded so far, in the API's order. They are kept while the next page loads and after it fails. */
    readonly items: Signal<readonly T[]>;
    /** Whether the API has more rows. */
    readonly hasMore: Signal<boolean>;
    /** Whether a page after the first is loading. */
    readonly loadingMore: Signal<boolean>;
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
     * {@link PagedLoadable.reload} to retry the first page.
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
 * {@link sortOrderFrom}, and reload when it changes.
 *
 * @param request - A function that returns the request for an argument and the cursor of the page to load, or `null` for the first page.
 * @returns The paged loadable.
 */
export function pagedLoadable<T, A = void>(request: (argument: A, after: string | null) => Observable<Page<T>>): PagedLoadable<T, A> {
    const items = signal<readonly T[]>([]);
    const next = signal<string | null>(null);
    const current = signal<PageRequest<A> | null>(null);
    const pages = loadable((asked: PageRequest<A>) => request(asked.argument, asked.after).pipe(map((page) => ({ page, after: asked.after }))), {
        onReady: ({ page, after }) => {
            items.update((loaded) => (after === null ? page.items : [...loaded, ...page.items]));
            next.set(page.next);
        },
    });
    const state = computed((): PageState => {
        const loaded = pages.state();
        switch (loaded.state) {
            case 'loading':
                return { state: 'loading' };
            case 'ready':
                return { state: 'ready' };
            case 'failed':
                return { state: 'failed', failure: loaded.failure };
        }
    });

    return {
        state,
        items: items.asReadonly(),
        hasMore: computed(() => next() !== null),
        loadingMore: computed(() => state().state === 'loading' && items().length > 0),
        reload: (argument: A) => {
            const first = { argument, after: null };
            current.set(first);
            items.set([]);
            next.set(null);
            pages.reload(first);
        },
        loadMore: () => {
            const first = current();
            const after = next();
            if (first === null || after === null || state().state === 'loading') {
                return;
            }

            pages.reload({ argument: first.argument, after });
        },
    };
}
