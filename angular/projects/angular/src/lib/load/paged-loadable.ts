import type { Signal } from '@angular/core';
import { computed, signal } from '@angular/core';
import type { Observable } from 'rxjs';
import { map } from 'rxjs';
import type { Failure } from './failure';
import { loadable } from './loadable';

/** One page of rows as the API answers it: the rows, and the cursor to the next page, or null after the last. */
export interface Page<T> {
    readonly items: readonly T[];
    readonly next: string | null;
}

/** Where the latest page's load stands: under way, done, or failed. */
export type PageState = { readonly state: 'loading' } | { readonly state: 'ready' } | { readonly state: 'failed'; readonly failure: Failure };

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
    /** Loads the page after the rows so far, again if it failed; does nothing while one loads, when none is left, or when the first page failed, which `reload` asks for again. */
    loadMore(): void;
}

interface PageRequest<A> {
    readonly argument: A;
    readonly after: string | null;
}

/**
 * Rows the API pages through by cursor, as `ToPageAsync` in Meadowlark.Foundation.Persistence.Postgres answers, loaded a page at a time and
 * kept together. The API orders them: pass the order as the argument, such as `sortOrderFrom` of the address, and
 * reload when it changes, since rows sorted in the browser would not be in order with the pages still to come. Nothing
 * is asked until the first `reload`. Call it where `inject` may be called; loads stop when the component goes.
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
