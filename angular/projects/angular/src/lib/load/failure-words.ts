import type { EnvironmentProviders } from '@angular/core';
import { InjectionToken, makeEnvironmentProviders } from '@angular/core';
import type { Failure } from './failure';

/**
 * Represents a function that returns the text to show for a failure, or `null` to show none.
 *
 * @remarks
 * An action's own {@link ActionOptions.failed} takes precedence.
 */
export type FailureWords = (failure: Failure) => string | null;

/** The injection token of the {@link FailureWords} that {@link provideFailureWords} provides. */
export const FAILURE_WORDS = new InjectionToken<FailureWords>('FAILURE_WORDS');

/**
 * Provides the function every {@link action} uses for the text of its failures, such as
 * `provideFailureWords((failure) => failure.reason === 'unavailable' ? m.try_again_soon() : m.went_wrong())`.
 *
 * @param words - The function that returns a failure's text.
 * @returns The providers to add to the app's configuration.
 */
export function provideFailureWords(words: FailureWords): EnvironmentProviders {
    return makeEnvironmentProviders([{ provide: FAILURE_WORDS, useValue: words }]);
}
