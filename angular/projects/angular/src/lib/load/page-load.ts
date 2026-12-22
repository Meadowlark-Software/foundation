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

/** Specifies the state of a page's load: loading, ready, or the reason it failed. */
export type PageLoadState = 'loading' | 'ready' | PageStop;

/**
 * Returns the {@link PageStop} for a failure reason.
 *
 * @param reason - The failure's reason.
 * @returns `signIn` or `noAccess` for those reasons; otherwise, `failed`.
 */
export function pageStopOf(reason: FailureReason): PageStop {
    return reason === 'signIn' || reason === 'noAccess' ? reason : 'failed';
}

/**
 * Returns the page state for a load.
 *
 * @param load - The load's state.
 * @returns The load's state, or the {@link PageStop} for its failure.
 */
export function pageStateOf(load: LoadState<unknown>): PageLoadState {
    return load.state === 'failed' ? pageStopOf(load.failure.reason) : load.state;
}

/**
 * Represents the text a page shows for a failed load, by reason.
 *
 * @remarks
 * A reason without a function uses {@link LoadFailureWords.failed}. Each function receives the failure, such as to read
 * {@link Failure.retryAfterSeconds} when rate limited.
 */
export interface LoadFailureWords {
    /** The text for any other failure, such as "Your orders could not be loaded." */
    readonly failed: (failure: Failure) => string;
    /** The text for no response. */
    readonly unreachable?: (failure: Failure) => string;
    /** The text for a user who is not signed in, such as "Sign in to see your orders." */
    readonly signIn?: (failure: Failure) => string;
    /** The text for a user who is not allowed access. */
    readonly noAccess?: (failure: Failure) => string;
    /** The text for a resource that does not exist. */
    readonly gone?: (failure: Failure) => string;
    /** The text for a request refused because of the resource's state. */
    readonly conflict?: (failure: Failure) => string;
    /** The text for too many requests. */
    readonly rateLimited?: (failure: Failure) => string;
    /** The text for a service the API depends on that did not respond. */
    readonly unavailable?: (failure: Failure) => string;
}

/**
 * Returns the text to show for a failure.
 *
 * @param failure - The failure.
 * @param words - The page's text for each reason.
 * @returns The text for the failure's reason, or from {@link LoadFailureWords.failed} if the reason has none.
 */
export function describeFailure(failure: Failure, words: LoadFailureWords): string {
    return (words[failure.reason] ?? words.failed)(failure);
}

/**
 * Returns the text to show for a load's failure.
 *
 * @param load - The load's state.
 * @param words - The page's text for each reason.
 * @returns The text for the failure, or an empty string if the load did not fail.
 */
export function describeLoadFailure(load: LoadState<unknown>, words: LoadFailureWords): string {
    return load.state === 'failed' ? describeFailure(load.failure, words) : '';
}

/** Represents a load as a page shows it, as signals. */
export interface PageLoad<T> {
    /** The page's state. */
    readonly state: Signal<PageLoadState>;
    /** The loaded value while the latest load is ready; otherwise, `null`. To keep showing the last value, read {@link Loadable.value}. */
    readonly ready: Signal<T | null>;
    /** The text to show for the failure, or an empty string if the latest load did not fail. */
    readonly failure: Signal<string>;
}

/**
 * Returns a load as a page shows it, such as `pageLoad(this.orders, { signIn: m.orders_sign_in, failed: m.orders_failed })`.
 *
 * @param load - The loadable.
 * @param words - The page's text for each failure reason.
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
