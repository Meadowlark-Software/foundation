import { DOCUMENT, isPlatformServer } from '@angular/common';
import type { Signal } from '@angular/core';
import { DestroyRef, PLATFORM_ID, inject, signal, untracked } from '@angular/core';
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

/** Represents the polling options of a {@link loadable}. */
export interface LoadablePolling<T> {
    /**
     * The time to wait after each load ends before the next starts, in milliseconds.
     *
     * @remarks
     * If a load fails with a longer `Retry-After`, the next poll waits that long, even if the tab is hidden and shown.
     */
    readonly everyMs: number;
    /**
     * Whether polling pauses while the browser tab is hidden. When the tab is visible again, a poll is due at once.
     *
     * @defaultValue `true`
     */
    readonly pauseWhenHidden?: boolean;
    /**
     * A function that determines whether a poll that is due loads the value, such as only while a job runs. After a
     * skipped poll, the next is due after {@link LoadablePolling.everyMs}.
     *
     * @param value - The last value loaded, or `null` if none has arrived.
     * @returns `true` to load; otherwise, `false`.
     */
    readonly onlyWhile?: (value: T | null) => boolean;
}

/** Represents the options of a {@link loadable}. */
export interface LoadableOptions<T> {
    /** A callback invoked with each loaded value, such as to update the page's current time from the clock. */
    readonly onReady?: (value: T) => void;
    /**
     * The options for polling, which reloads the value with the last argument after the first {@link Loadable.reload}.
     * The default is no polling.
     *
     * @remarks
     * A poll does not set the state to `loading`, and a failed poll keeps the last value. No poll runs during server
     * rendering.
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
 * first {@link Loadable.reload}, although the state is `loading`, so call `reload` once, such as in the constructor. A
 * request that throws synchronously fails like any other. The request of a load that is canceled is aborted if it is an
 * observable from `HttpClient`; a promise runs on, and its answer is ignored.
 *
 * {@link Loadable.reload} can be called in an effect: the signals the request reads do not run the effect again. To
 * reload whenever the argument changes, use {@link reloadOnChange}.
 *
 * @param request - A function that returns the request for an argument, as an observable or a promise.
 * @param options - The loadable's options.
 * @returns The loadable.
 */
export function loadable<T, A = void>(
    request: ((argument: A) => Observable<T>) | ((argument: A) => Promise<T>),
    options: LoadableOptions<T> = {},
): Loadable<T, A> {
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
        // This subscription ends with the component. Pages read the signals.
        .subscribe((next) => {
            state.set(next);
            if (next.state === 'ready') {
                value.set(next.value);
                options.onReady?.(next.value);
            }
            if (next.state !== 'loading') {
                poller?.settled(next.state === 'failed' ? next.failure.retryAfterSeconds : null);
            }
        });

    return {
        state: state.asReadonly(),
        value: value.asReadonly(),
        reload: (argument: A) => {
            untracked(() => {
                poller?.started(argument);
                requests.next({ argument, quiet: false });
            });
        },
    };
}

interface Poller<A> {
    /** Records that a load with this argument started. The next poll waits for it to end. */
    started(argument: A): void;
    /** Records that the load in progress ended, and the seconds the API asked to wait, or `null` if it did not. */
    settled(retryAfterSeconds: number | null): void;
}

/** The longest delay `setTimeout` accepts, in milliseconds. It fires at once for a longer one. */
const LONGEST_DELAY_MS = 2_147_483_647;

function startPolling<T, A>(polling: LoadablePolling<T>, value: Signal<T | null>, requests: Subject<LoadRequest<A>>): Poller<A> {
    const document = inject(DOCUMENT);
    const pauseWhenHidden = polling.pauseWhenHidden ?? true;
    let last: { readonly argument: A } | null = null;
    let loading = false;
    let due: ReturnType<typeof setTimeout> | null = null;
    /** Whether `due` is a wait the API asked for, which hiding and showing the tab must not cut short. */
    let asked = false;

    const hidden = (): boolean => pauseWhenHidden && document.visibilityState === 'hidden';
    const stop = (): void => {
        if (due !== null) {
            clearTimeout(due);
            due = null;
        }
        asked = false;
    };
    const poll = (): void => {
        if (last === null) {
            return;
        }
        loading = true;
        requests.next({ argument: last.argument, quiet: true });
    };
    const wait = (retryAfterMs = 0): void => {
        stop();
        const longer = retryAfterMs > polling.everyMs;
        if (last === null || loading || (hidden() && !longer)) {
            return;
        }
        asked = longer;
        due = setTimeout(
            () => {
                due = null;
                asked = false;
                if (!hidden()) {
                    pollIfWanted();
                }
            },
            Math.min(Math.max(polling.everyMs, retryAfterMs), LONGEST_DELAY_MS),
        );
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
            if (!asked) {
                stop();
            }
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
        settled: (retryAfterSeconds) => {
            loading = false;
            wait((retryAfterSeconds ?? 0) * 1000);
        },
    };
}
