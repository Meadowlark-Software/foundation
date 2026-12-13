import type { Signal } from '@angular/core';
import { signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import type { Observable } from 'rxjs';
import { Subject, catchError, defer, map, of, startWith, switchMap } from 'rxjs';
import type { Failure } from './failure';
import { failureOf } from './failure';

/** Where a load stands: under way, done, or failed. */
export type LoadState<T> =
    { readonly state: 'loading' } | { readonly state: 'ready'; readonly value: T } | { readonly state: 'failed'; readonly failure: Failure };

/** One thing a page loads, as signals. */
export interface Loadable<T, A> {
    /** Where the latest load stands. */
    readonly state: Signal<LoadState<T>>;
    /** The last value loaded, kept while it loads again and after a load fails, so a page does not empty; null until one arrives. */
    readonly value: Signal<T | null>;
    /** Loads again with the argument given, dropping any load still under way. */
    reload(argument: A): void;
}

export interface LoadableOptions<T> {
    /** Called with each value as it arrives, such as to set the page's "now" from the clock. */
    readonly onReady?: (value: T) => void;
}

/**
 * One thing a page loads from the server, as signals: where the load stands, and the last value that arrived. Nothing
 * is asked until the first `reload`, so a page can wait for what the request needs. Call it where `inject` may be
 * called; the load stops when the component goes. A request that throws before it returns is a failed load like any other.
 */
export function loadable<T, A = void>(request: (argument: A) => Observable<T>, options: LoadableOptions<T> = {}): Loadable<T, A> {
    const requests = new Subject<A>();
    const state = signal<LoadState<T>>({ state: 'loading' });
    const value = signal<T | null>(null);

    requests
        .pipe(
            switchMap((argument) =>
                defer(() => request(argument)).pipe(
                    map((loaded): LoadState<T> => ({ state: 'ready', value: loaded })),
                    catchError((error: unknown) => of<LoadState<T>>({ state: 'failed', failure: failureOf(error) })),
                    startWith<LoadState<T>>({ state: 'loading' }),
                ),
            ),
            takeUntilDestroyed(),
        )
        // the subscription is the loadable's own and ends with the component; pages read the signals
        .subscribe((next) => {
            state.set(next);
            if (next.state === 'ready') {
                value.set(next.value);
                options.onReady?.(next.value);
            }
        });

    return {
        state: state.asReadonly(),
        value: value.asReadonly(),
        reload: (argument: A) => {
            requests.next(argument);
        },
    };
}
