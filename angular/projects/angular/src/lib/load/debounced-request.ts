import type { Signal } from '@angular/core';
import { computed, signal } from '@angular/core';
import { takeUntilDestroyed, toObservable } from '@angular/core/rxjs-interop';
import type { Observable } from 'rxjs';
import { catchError, defer, distinctUntilChanged, map, of, startWith, switchMap, timer } from 'rxjs';
import type { Failure } from './failure';
import { failureOf } from './failure';

/** The default time, in milliseconds, a {@link debouncedRequest}'s input must stay unchanged before it is sent. */
export const REQUEST_DEBOUNCE_MS = 300;

/** Represents the state of a {@link debouncedRequest}: nothing to send, waiting or sent, answered, or failed. */
export type RequestState<T> =
    | { readonly state: 'idle' }
    | { readonly state: 'working' }
    | { readonly state: 'ready'; readonly value: T }
    | { readonly state: 'failed'; readonly failure: Failure };

/** Represents a request that follows an input, as signals. */
export interface DebouncedRequest<T> {
    /** The state of the latest request. */
    readonly state: Signal<RequestState<T>>;
    /** The last answer, or `null` until one arrives. It is kept while the next is under way and after a failure. */
    readonly value: Signal<T | null>;
    /** Sends the latest input again, such as after a failure. */
    retry(): void;
}

/**
 * Creates a {@link DebouncedRequest} that sends a request whenever its input changes, such as a search or a calculator's
 * settings.
 *
 * @remarks
 * Call it in an injection context; it stops when the component is destroyed. The state is `working` as soon as the input
 * changes, and the request is sent once the input has stayed unchanged for `debounceMs`; a new input cancels a request
 * still under way. Inputs are compared as JSON, so an input equal to the last sent is not sent again unless retried.
 * Nothing is sent while the input is `undefined`, such as before the page has what it needs; an input that becomes
 * `undefined` cancels any request waiting or under way, and the state is `idle` again.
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
            // a timer per input rather than debounceTime, so a new input, or none, also cancels a request already sent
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
        // the subscription is the request's own and ends with the component; pages read the signals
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
