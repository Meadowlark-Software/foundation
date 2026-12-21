import { DOCUMENT, isPlatformServer } from '@angular/common';
import type { Signal } from '@angular/core';
import { DestroyRef, PLATFORM_ID, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import type { Observable } from 'rxjs';
import { Subject, catchError, defer, map, of, startWith, switchMap } from 'rxjs';
import type { Failure } from './failure';
import { failureOf } from './failure';

/** Represents the state of a load: loading, ready with a value, or failed. */
export type LoadState<T> =
    { readonly state: 'loading' } | { readonly state: 'ready'; readonly value: T } | { readonly state: 'failed'; readonly failure: Failure };

/** Represents a value loaded from the server, as signals. */
export interface Loadable<T, A> {
    /** The state of the latest load. */
    readonly state: Signal<LoadState<T>>;
    /** The last value loaded, or `null` until one arrives. It is kept while reloading and after a failed load. */
    readonly value: Signal<T | null>;
    /**
     * Loads the value, canceling any load in progress.
     *
     * @param argument - The argument to pass to the request.
     */
    reload(argument: A): void;
}

/** Represents how a {@link loadable} keeps loading its value again. */
export interface LoadablePolling<T> {
    /** The time to wait after each load ends before the next starts, in milliseconds. */
    readonly everyMs: number;
    /**
     * Whether polling pauses while the browser tab is hidden, and polls at once when it shows again.
     *
     * @defaultValue `true`
     */
    readonly pauseWhenHidden?: boolean;
    /**
     * A function that says whether a poll that is due loads, such as only while a job runs; a poll it skips waits for the
     * next.
     *
     * @param value - The last value loaded, or `null` if none has arrived.
     * @returns `true` to load; otherwise, `false`.
     */
    readonly onlyWhile?: (value: T | null) => boolean;
}

/** Represents the options of a {@link loadable}. */
export interface LoadableOptions<T> {
    /** A callback invoked with each loaded value, such as to set the page's now from the clock. */
    readonly onReady?: (value: T) => void;
    /**
     * How to keep loading the value again with the last argument, after the first {@link Loadable.reload}.
     *
     * @remarks
     * A poll keeps the state as it is until its answer arrives, so the page does not show loading each time; a failed poll
     * keeps the last value. No poll runs during server rendering.
     */
    readonly poll?: LoadablePolling<T>;
}

interface LoadRequest<A> {
    readonly argument: A;
    readonly quiet: boolean;
}

/**
 * Creates a {@link Loadable} that loads a value from the server.
 *
 * @remarks
 * Call it in an injection context; loading and polling stop when the component is destroyed. Nothing loads until the
 * first {@link Loadable.reload}, and the state is `loading` until then, so call `reload` once, such as in the constructor.
 * A request that throws synchronously fails like any other.
 *
 * @param request - A function that returns the request for an argument.
 * @param options - The loadable's options.
 * @returns The loadable.
 */
export function loadable<T, A = void>(request: (argument: A) => Observable<T>, options: LoadableOptions<T> = {}): Loadable<T, A> {
    const requests = new Subject<LoadRequest<A>>();
    const state = signal<LoadState<T>>({ state: 'loading' });
    const value = signal<T | null>(null);
    const poller = options.poll === undefined || isPlatformServer(inject(PLATFORM_ID)) ? null : startPolling(options.poll, value, requests);

    requests
        .pipe(
            switchMap(({ argument, quiet }) => {
                const loaded = defer(() => request(argument)).pipe(
                    map((next): LoadState<T> => ({ state: 'ready', value: next })),
                    catchError((error: unknown) => of<LoadState<T>>({ state: 'failed', failure: failureOf(error) })),
                );
                return quiet ? loaded : loaded.pipe(startWith<LoadState<T>>({ state: 'loading' }));
            }),
            takeUntilDestroyed(),
        )
        // the subscription is the loadable's own and ends with the component; pages read the signals
        .subscribe((next) => {
            state.set(next);
            if (next.state === 'ready') {
                value.set(next.value);
                options.onReady?.(next.value);
            }
            if (next.state !== 'loading') {
                poller?.settled();
            }
        });

    return {
        state: state.asReadonly(),
        value: value.asReadonly(),
        reload: (argument: A) => {
            poller?.started(argument);
            requests.next({ argument, quiet: false });
        },
    };
}

interface Poller<A> {
    /** A load with this argument started; the next poll waits for it to end. */
    started(argument: A): void;
    /** The load in progress ended. */
    settled(): void;
}

function startPolling<T, A>(polling: LoadablePolling<T>, value: Signal<T | null>, requests: Subject<LoadRequest<A>>): Poller<A> {
    const document = inject(DOCUMENT);
    const pauseWhenHidden = polling.pauseWhenHidden ?? true;
    let last: { readonly argument: A } | null = null;
    let loading = false;
    let due: ReturnType<typeof setTimeout> | null = null;

    const hidden = (): boolean => pauseWhenHidden && document.visibilityState === 'hidden';
    const stop = (): void => {
        if (due !== null) {
            clearTimeout(due);
            due = null;
        }
    };
    const poll = (): void => {
        if (last === null) {
            return;
        }
        loading = true;
        requests.next({ argument: last.argument, quiet: true });
    };
    const wait = (): void => {
        stop();
        if (last === null || loading || hidden()) {
            return;
        }
        due = setTimeout(() => {
            due = null;
            if (!hidden()) {
                pollIfWanted();
            }
        }, polling.everyMs);
    };
    const pollIfWanted = (): void => {
        if (polling.onlyWhile?.(value()) ?? true) {
            poll();
        } else {
            wait();
        }
    };
    const shown = (): void => {
        if (hidden()) {
            stop();
        } else if (last !== null && !loading && due === null) {
            pollIfWanted();
        }
    };

    document.addEventListener('visibilitychange', shown);
    inject(DestroyRef).onDestroy(() => {
        stop();
        last = null;
        document.removeEventListener('visibilitychange', shown);
    });

    return {
        started: (argument) => {
            stop();
            last = { argument };
            loading = true;
        },
        settled: () => {
            loading = false;
            wait();
        },
    };
}
