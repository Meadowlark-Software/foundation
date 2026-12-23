import type { EnvironmentProviders } from '@angular/core';
import { InjectionToken, inject, makeEnvironmentProviders } from '@angular/core';
import type { Failure, FailureReason } from './failure';

/**
 * Represents the text to show for a failure, by reason, as one page or action words it.
 *
 * @remarks
 * Each function receives the failure, such as to read {@link Failure.retryAfterSeconds} when rate limited, and an
 * action's also receives the run's argument. A reason without a function uses the app's from
 * {@link provideFailureWords}, then `failed` here, then the app's `failed`.
 */
export type OwnFailureWords<A extends readonly unknown[] = []> = Readonly<Partial<Record<FailureReason, (failure: Failure, ...argument: A) => string>>>;

/** Represents the text an app shows for any failure, by reason. A reason without a function uses `failed`. */
export type FailureWords = OwnFailureWords & Required<Pick<OwnFailureWords, 'failed'>>;

const FAILURE_WORDS = new InjectionToken<FailureWords>('FAILURE_WORDS');

/**
 * Provides the text every {@link action} and {@link pageLoad} shows for a failure that it does not word itself, such as
 * `provideFailureWords({ failed: m.went_wrong, unavailable: m.try_again_soon })`.
 *
 * @param words - The text for each reason.
 * @returns The providers to add to the app's configuration.
 */
export function provideFailureWords(words: FailureWords): EnvironmentProviders {
    return makeEnvironmentProviders([{ provide: FAILURE_WORDS, useValue: words }]);
}

/** Returns the function that words a failure, or `null` if neither `own` nor the app has words for every reason. */
export function failureWordsOrNull<A extends readonly unknown[]>(own: OwnFailureWords<A>): ((failure: Failure, ...argument: A) => string) | null {
    const app = inject(FAILURE_WORDS, { optional: true });
    const otherwise = own.failed ?? app?.failed;
    return otherwise === undefined ? null : (failure, ...argument) => (own[failure.reason] ?? app?.[failure.reason] ?? otherwise)(failure, ...argument);
}

/**
 * Returns the function that words a failure as {@link action} and {@link pageLoad} do, such as to pass to
 * {@link serverErrorsOf}.
 *
 * @remarks
 * Call it in an injection context. It throws if neither `own` nor {@link provideFailureWords} gives the text for `failed`,
 * because some failures would then show nothing.
 *
 * @param own - The text for the reasons to word differently from the app.
 * @returns A function that returns the text for a failure.
 */
export function injectFailureWords(own: OwnFailureWords = {}): (failure: Failure) => string {
    const words = failureWordsOrNull(own);
    if (words === null) {
        throw new Error(NO_WORDS);
    }

    return words;
}

/** The message of the error thrown when a failure could show nothing. */
export const NO_WORDS = 'A failure here would show nothing. Give it words for `failed`, or call provideFailureWords in the app’s configuration.';
