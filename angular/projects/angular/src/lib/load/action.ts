import type { Signal } from '@angular/core';
import { DestroyRef, computed, inject, signal, untracked } from '@angular/core';
import type { Observable, Subscription } from 'rxjs';
import { defer } from 'rxjs';
import type { Failure } from './failure';
import { failureOf } from './failure';
import type { OwnFailureWords } from './failure-words';
import { NO_WORDS, failureWordsOrNull } from './failure-words';

/** Represents the options of an {@link action}. */
export interface ActionOptions<A, T> {
    /** A callback invoked after a run succeeds, such as to reload a list. */
    readonly onDone?: (value: T, argument: A) => void;
    /** A callback invoked after a run fails, such as to tell the page around this one. The last argument is the original error. */
    readonly onFailed?: (failure: Failure, argument: A, error: unknown) => void;
    /** The text to show for a failed run, by reason, where it differs from the app's from {@link provideFailureWords}. */
    readonly words?: OwnFailureWords<[A]>;
}

/** Represents a server action, such as a save or delete, as signals. */
export interface Action<A> {
    /** The argument of the run in progress, such as the ID of the row being deleted, or `null` if there is none. */
    readonly pending: Signal<A | null>;
    /** Whether a run is in progress. */
    readonly running: Signal<boolean>;
    /** The failure of the last run, or `null` if it did not fail. */
    readonly failure: Signal<Failure | null>;
    /** The text to show for the last run's failure, or `null` if it did not fail. */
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
 * completes without a value ends the run without calling `onDone`. A run in progress is canceled when the component is
 * destroyed; if the request is a promise, it runs on, and its result is ignored.
 *
 * {@link Action.run} can be called in an effect: neither the signals the request reads nor the action's own run the
 * effect again.
 *
 * It throws if a failure would show nothing: if there is no text for `failed` in {@link ActionOptions.words} or from
 * {@link provideFailureWords}, and no {@link ActionOptions.onFailed}. With only `onFailed`, `problem` is always `null`.
 *
 * @param request - A function that returns the request for an argument, as an observable or a promise.
 * @param options - The action's options.
 * @returns The action.
 */
export function action<A = void, T = unknown>(
    request: ((argument: A) => Observable<T>) | ((argument: A) => Promise<T>),
    options: ActionOptions<NoInfer<A>, T> = {},
): Action<A> {
    const words = failureWordsOrNull<[A]>(options.words ?? {});
    if (words === null && options.onFailed === undefined) {
        throw new Error(NO_WORDS);
    }

    // The argument is wrapped so a run whose argument is null still counts as one.
    const under = signal<{ readonly argument: A } | null>(null);
    const last = signal<{ readonly failure: Failure; readonly problem: string | null } | null>(null);
    let current: Subscription | null = null;
    inject(DestroyRef).onDestroy(() => {
        current?.unsubscribe();
    });

    const run = (argument: A): void => {
        if (under() !== null) {
            return;
        }

        const mine = { argument };
        under.set(mine);
        last.set(null);
        current = defer(() => request(argument)).subscribe({
            next: (value) => {
                under.set(null);
                options.onDone?.(value, argument);
            },
            error: (error: unknown) => {
                under.set(null);
                const failure = failureOf(error);
                last.set({ failure, problem: words?.(failure, argument) ?? null });
                options.onFailed?.(failure, argument, error);
            },
            complete: () => {
                // Only a run that returned no value is in progress here. `onDone` may have started the next run.
                if (under() === mine) {
                    under.set(null);
                }
            },
        });
    };

    return {
        pending: computed(() => under()?.argument ?? null),
        running: computed(() => under() !== null),
        failure: computed(() => last()?.failure ?? null),
        problem: computed(() => last()?.problem ?? null),
        run: (argument: A) => {
            untracked(() => {
                run(argument);
            });
        },
        clearProblem: () => {
            last.set(null);
        },
    };
}
