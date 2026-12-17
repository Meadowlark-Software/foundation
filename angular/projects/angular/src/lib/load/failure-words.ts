import type { EnvironmentProviders } from '@angular/core';
import { InjectionToken, makeEnvironmentProviders } from '@angular/core';
import type { Failure } from './failure';

/**
 * Represents a function that words a failure for the person, or returns `null` to show nothing.
 *
 * @remarks
 * An action's own {@link ActionOptions.failed} takes precedence.
 */
export type FailureWords = (failure: Failure) => string | null;

/** The injection token for the app's {@link FailureWords}, which {@link provideFailureWords} provides. */
export const FAILURE_WORDS = new InjectionToken<FailureWords>('FAILURE_WORDS');

/**
 * Provides the words every {@link action} uses for its failures, such as
 * `provideFailureWords((failure) => failure.reason === 'unavailable' ? m.try_again_soon() : m.went_wrong())`.
 *
 * @param words - The function that words a failure.
 * @returns The providers to add to the app's configuration.
 */
export function provideFailureWords(words: FailureWords): EnvironmentProviders {
    return makeEnvironmentProviders([{ provide: FAILURE_WORDS, useValue: words }]);
}
