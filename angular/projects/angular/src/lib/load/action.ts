import type { Signal } from '@angular/core';
import { DestroyRef, computed, inject, signal } from '@angular/core';
import type { Observable, Subscription } from 'rxjs';
import { defer } from 'rxjs';
import type { Failure } from './failure';
import { failureOf } from './failure';
import { FAILURE_WORDS } from './failure-words';

export interface ActionOptions<A, T> {
    /** What follows once the server has done it, such as reloading the list or telling the parent. */
    readonly done?: (value: T, argument: A) => void;
    /**
     * What to tell the person when it failed, in the app's words; null to say nothing, as when the failure is handled
     * some other way, such as a delete of something already gone. Without it, the app's `provideFailureWords` words it,
     * or nothing is said. The error itself comes last, for a request that fails with more than an HTTP error says.
     */
    readonly failed?: (failure: Failure, argument: A, error: unknown) => string | null;
}

/** One thing a page asks the server to do, as signals. */
export interface Action<A> {
    /** The argument of the run under way, or null when none is: a row can say it is being deleted while it is its own. */
    readonly pending: Signal<A | null>;
    /** Whether a run is under way; the buttons that would start another are disabled meanwhile. */
    readonly running: Signal<boolean>;
    /** Why the last run failed, for a page that acts on it, such as reading a form's errors with `problemOf`; null when it did not. */
    readonly failure: Signal<Failure | null>;
    /** What went wrong with the last run, worded for the person; null when it went well or nothing was said. */
    readonly problem: Signal<string | null>;
    /** Asks the server to do it, unless a run is already under way, as after a second click: that one is ignored. */
    run(argument: A): void;
    /** Forgets the last failure, as when the person starts again. */
    clearProblem(): void;
}

/**
 * One thing a page asks the server to do when the person says so, such as save, delete or send, as signals: whether
 * it is under way, and what went wrong. Only one run at a time; a click while one is under way does nothing. The last
 * failure is forgotten when another run starts. A request that throws before it returns has failed like any other, and
 * one that ends without a value ends the run, with `done` not told. Call it where `inject` may be called; a run still
 * under way when the component goes is dropped, its answer unheard.
 */
export function action<A = void, T = unknown>(request: (argument: A) => Observable<T>, options: ActionOptions<A, T> = {}): Action<A> {
    const words = inject(FAILURE_WORDS, { optional: true });
    // Wrapped, so that a run whose argument is null still counts as one.
    const under = signal<{ readonly argument: A } | null>(null);
    const last = signal<{ readonly failure: Failure; readonly problem: string | null } | null>(null);
    let current: Subscription | null = null;
    inject(DestroyRef).onDestroy(() => {
        current?.unsubscribe();
    });

    return {
        pending: computed(() => under()?.argument ?? null),
        running: computed(() => under() !== null),
        failure: computed(() => last()?.failure ?? null),
        problem: computed(() => last()?.problem ?? null),
        run: (argument: A) => {
            if (under() !== null) {
                return;
            }

            const mine = { argument };
            under.set(mine);
            last.set(null);
            current = defer(() => request(argument)).subscribe({
                next: (value) => {
                    under.set(null);
                    options.done?.(value, argument);
                },
                error: (error: unknown) => {
                    under.set(null);
                    const failure = failureOf(error);
                    const problem = options.failed === undefined ? (words?.(failure) ?? null) : options.failed(failure, argument, error);
                    last.set({ failure, problem });
                },
                complete: () => {
                    // Only a run that gave no value is still under way here; `done` may have started the next one.
                    if (under() === mine) {
                        under.set(null);
                    }
                },
            });
        },
        clearProblem: () => {
            last.set(null);
        },
    };
}
