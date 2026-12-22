import type { Signal } from '@angular/core';
import { computed } from '@angular/core';
import type { Failure, FailureReason } from './failure';
import type { LoadState, Loadable } from './loadable';

/**
 * Specifies why a page could not load what it shows: not signed in, not allowed, or any other failure.
 *
 * @remarks
 * A page shows each differently, such as a sign-in link for `signIn`.
 */
export type PageStop = 'signIn' | 'noAccess' | 'failed';

/** Specifies where a page stands with what it shows: loading, ready, or stopped. */
export type PageLoadState = 'loading' | 'ready' | PageStop;

/**
 * Returns why a page stops for a failure.
 *
 * @param reason - The failure's reason.
 * @returns `signIn` or `noAccess` for those reasons; otherwise, `failed`.
 */
export function pageStopOf(reason: FailureReason): PageStop {
    return reason === 'signIn' || reason === 'noAccess' ? reason : 'failed';
}

/**
 * Returns where a page stands with a load.
 *
 * @param load - The load's state.
 * @returns The load's state, or the {@link PageStop} for its failure.
 */
export function pageStateOf(load: LoadState<unknown>): PageLoadState {
    return load.state === 'failed' ? pageStopOf(load.failure.reason) : load.state;
}

/**
 * Represents a page's words for a failed load, each naming what the page could not load.
 *
 * @remarks
 * A reason with no words of its own uses {@link LoadFailureWords.failed}. Each function receives the failure, such as for
 * {@link Failure.retryAfterSeconds} when rate limited.
 */
export interface LoadFailureWords {
    /** The words for any failure the others do not word, such as "Your orders could not be loaded." */
    readonly failed: (failure: Failure) => string;
    /** The words when no response arrived. */
    readonly unreachable?: (failure: Failure) => string;
    /** The words when the person is not signed in, such as "Sign in to see your orders." */
    readonly signIn?: (failure: Failure) => string;
    /** The words when the person may not see it. */
    readonly noAccess?: (failure: Failure) => string;
    /** The words when it does not exist. */
    readonly gone?: (failure: Failure) => string;
    /** The words when the server refused because of its state. */
    readonly conflict?: (failure: Failure) => string;
    /** The words when the person asked too often. */
    readonly rateLimited?: (failure: Failure) => string;
    /** The words when a service the API depends on did not respond. */
    readonly unavailable?: (failure: Failure) => string;
}

/**
 * Words a failed load for the person.
 *
 * @param failure - The failure.
 * @param words - The page's words.
 * @returns The words for the failure's reason, or {@link LoadFailureWords.failed} if there are none.
 */
export function describeFailure(failure: Failure, words: LoadFailureWords): string {
    return (words[failure.reason] ?? words.failed)(failure);
}

/**
 * Words a load's failure for the person.
 *
 * @param load - The load's state.
 * @param words - The page's words.
 * @returns The words for the failure, or an empty string if the load did not fail.
 */
export function describeLoadFailure(load: LoadState<unknown>, words: LoadFailureWords): string {
    return load.state === 'failed' ? describeFailure(load.failure, words) : '';
}

/** Represents a load as a page shows it, as signals. */
export interface PageLoad<T> {
    /** Where the page stands with the load. */
    readonly state: Signal<PageLoadState>;
    /** The loaded value while the latest load is ready; otherwise, `null`. Read {@link Loadable.value} to keep showing the last one. */
    readonly ready: Signal<T | null>;
    /** The failure in the page's words, or an empty string if the latest load did not fail. */
    readonly failure: Signal<string>;
}

/**
 * Returns a load as a page shows it, such as `pageLoad(this.orders, { signIn: m.orders_sign_in, failed: m.orders_failed })`.
 *
 * @param load - The loadable.
 * @param words - The page's words for a failed load.
 * @returns The page's view of the load.
 */
export function pageLoad<T>(load: Pick<Loadable<T, never>, 'state' | 'value'>, words: LoadFailureWords): PageLoad<T> {
    const state = computed(() => pageStateOf(load.state()));
    return {
        state,
        ready: computed(() => (state() === 'ready' ? load.value() : null)),
        failure: computed(() => describeLoadFailure(load.state(), words)),
    };
}
