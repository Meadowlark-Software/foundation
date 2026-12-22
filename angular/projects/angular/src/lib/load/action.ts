import type { Signal } from '@angular/core';
import { DestroyRef, computed, inject, signal } from '@angular/core';
import type { Observable, Subscription } from 'rxjs';
import { defer } from 'rxjs';
import type { Failure } from './failure';
import { failureOf } from './failure';
import { FAILURE_WORDS } from './failure-words';

/** Represents the options of an {@link action}. */
export interface ActionOptions<A, T> {
    /** A callback invoked after a run succeeds, such as to reload a list. */
    readonly done?: (value: T, argument: A) => void;
    /**
     * A function that returns the text to show for a failed run, or `null` to show none.
     *
     * @remarks
     * When omitted, the function from {@link provideFailureWords} is used, if any. The last argument is the original
     * error.
     */
    readonly failed?: (failure: Failure, argument: A, error: unknown) => string | null;
}

/** Represents a server action, such as a save or delete, as signals. */
export interface Action<A> {
    /** The argument of the run in progress, such as the ID of the row being deleted, or `null` if there is none. */
    readonly pending: Signal<A | null>;
    /** Whether a run is in progress. */
    readonly running: Signal<boolean>;
    /** The failure of the last run, or `null` if it did not fail. */
    readonly failure: Signal<Failure | null>;
    /** The text to show for the last run's failure, or `null` if there is none. */
    readonly problem: Signal<string | null>;
    /**
     * Starts a run, unless one is already in progress.
     *
     * @param argument - The argument to pass to the request.
     */
    run(argument: A): void;
    /** Clears the last run's failure and problem. */
    clearProblem(): void;
}

/**
 * Creates an {@link Action} that runs a request on demand, such as a save or delete.
 *
 * @remarks
 * Call it in an injection context. Only one run is in progress at a time; {@link Action.run} does nothing meanwhile.
 * Starting a run clears the last failure. A request that throws synchronously fails like any other. A request that
 * completes without a value ends the run without calling `done`. A run in progress is canceled when the component is
 * destroyed.
 *
 * @param request - A function that returns the request for an argument.
 * @param options - The action's options.
 * @returns The action.
 */
export function action<A = void, T = unknown>(request: (argument: A) => Observable<T>, options: ActionOptions<A, T> = {}): Action<A> {
    const words = inject(FAILURE_WORDS, { optional: true });
    // The argument is wrapped so a run whose argument is null still counts as one.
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
                    // Only a run that returned no value is in progress here. `done` may have started the next run.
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
