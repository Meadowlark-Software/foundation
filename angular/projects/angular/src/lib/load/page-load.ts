import type { Signal } from '@angular/core';
import { computed } from '@angular/core';
import type { FailureReason } from './failure';
import type { OwnFailureWords } from './failure-words';
import { injectFailureWords } from './failure-words';
import type { LoadState } from './loadable';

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

/** Represents a load as a page shows it, as signals. */
export interface PageLoad<T> {
    /** The page's state. */
    readonly state: Signal<PageLoadState>;
    /** The loaded value while the latest load is ready; otherwise, `null`. To keep showing the last value, read {@link Loadable.value}. */
    readonly ready: Signal<T | null>;
    /** The text to show for the failure, or `null` if the latest load did not fail. */
    readonly problem: Signal<string | null>;
}

/**
 * Returns a load as a page shows it, such as `pageLoad(this.orders, { signIn: m.orders_sign_in, failed: m.orders_failed })`.
 *
 * @remarks
 * Call it in an injection context. It throws if neither `words` nor {@link provideFailureWords} gives the text for
 * `failed`.
 *
 * @param load - The load, such as a {@link Loadable} or a {@link PagedLoadable}.
 * @param words - The page's text for each failure reason, where it differs from the app's.
 * @returns The page's view of the load.
 */
export function pageLoad<T>(load: { readonly state: Signal<LoadState<T>> }, words: OwnFailureWords = {}): PageLoad<T> {
    const wordsOf = injectFailureWords(words);
    return {
        state: computed(() => pageStateOf(load.state())),
        ready: computed(() => {
            const latest = load.state();
            return latest.state === 'ready' ? latest.value : null;
        }),
        problem: computed(() => {
            const latest = load.state();
            return latest.state === 'failed' ? wordsOf(latest.failure) : null;
        }),
    };
}
