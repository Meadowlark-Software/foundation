import type { Signal } from '@angular/core';
import { computed, signal } from '@angular/core';
import { takeUntilDestroyed, toObservable } from '@angular/core/rxjs-interop';
import type { Observable } from 'rxjs';
import { catchError, defer, distinctUntilChanged, map, of, startWith, switchMap, timer } from 'rxjs';
import type { Failure } from './failure';
import { failureOf } from './failure';

/** The default time, in milliseconds, a {@link debouncedRequest}'s input must stay unchanged before it is sent. */
export const REQUEST_DEBOUNCE_MS = 300;

/** Represents the state of a {@link debouncedRequest}: no input to send, waiting or in progress, ready with a value, or failed. */
export type RequestState<T> =
    | { readonly state: 'idle' }
    | { readonly state: 'working' }
    | { readonly state: 'ready'; readonly value: T }
    | { readonly state: 'failed'; readonly failure: Failure };

/** Represents a request that is sent when its input changes, as signals. */
export interface DebouncedRequest<T> {
    /** The state of the latest request. */
    readonly state: Signal<RequestState<T>>;
    /** The last value received, or `null` until one arrives. It is kept while a request is in progress and after a failure. */
    readonly value: Signal<T | null>;
    /** Sends the latest input again, such as after a failure. */
    retry(): void;
}

/**
 * Creates a {@link DebouncedRequest} that sends a request whenever its input changes, such as a search or a calculator's
 * settings.
 *
 * @remarks
 * Call it in an injection context; it stops when the component is destroyed. The state is `working` as soon as the
 * input changes, and the request is sent when the input has stayed unchanged for `debounceMs`. A new input cancels a
 * request in progress. Inputs are compared as JSON, and an input equal to the previous one is not sent again unless
 * retried.
 *
 * Nothing is sent while the input is `undefined`, such as before the page has loaded what it needs. An input that
 * becomes `undefined` cancels any request waiting or in progress and returns the state to `idle`.
 *
 * @param input - The input to send.
 * @param send - A function that returns the request for an input.
 * @param debounceMs - The time the input must stay unchanged, in milliseconds. The default is {@link REQUEST_DEBOUNCE_MS}.
 * @returns The request.
 */
export function debouncedRequest<I, T>(
    input: Signal<I | undefined>,
    send: (input: I) => Observable<T>,
    debounceMs: number = REQUEST_DEBOUNCE_MS,
): DebouncedRequest<T> {
    const state = signal<RequestState<T>>({ state: 'idle' });
    const value = signal<T | null>(null);
    const attempt = signal(0);
    const asked = computed(() => ({ input: input(), attempt: attempt() }));

    toObservable(asked)
        .pipe(
            map((next) => ({ key: `${String(next.attempt)}:${JSON.stringify(next.input ?? null)}`, input: next.input })),
            distinctUntilChanged((a, b) => a.key === b.key),
            map((next) => next.input),
            // A timer per input, unlike debounceTime, lets a new or undefined input also cancel a request already sent.
            switchMap((next) =>
                next === undefined
                    ? of<RequestState<T>>({ state: 'idle' })
                    : timer(debounceMs).pipe(
                          switchMap(() => defer(() => send(next))),
                          map((answer): RequestState<T> => ({ state: 'ready', value: answer })),
                          catchError((error: unknown) => of<RequestState<T>>({ state: 'failed', failure: failureOf(error) })),
                          startWith<RequestState<T>>({ state: 'working' }),
                      ),
            ),
            takeUntilDestroyed(),
        )
        // This subscription ends with the component. Pages read the signals.
        .subscribe((next) => {
            state.set(next);
            if (next.state === 'ready') {
                value.set(next.value);
            }
        });

    return {
        state: state.asReadonly(),
        value: value.asReadonly(),
        retry: () => {
            attempt.update((count) => count + 1);
        },
    };
}
