import type { EnvironmentProviders } from '@angular/core';
import { InjectionToken, makeEnvironmentProviders } from '@angular/core';
import type { Failure } from './failure';

/**
 * How the app words a failure for the person, in its own words, such as by its `reason`; null to say nothing. A page
 * that words a failure itself, as `action`'s `failed` does, says what this would have said otherwise.
 */
export type FailureWords = (failure: Failure) => string | null;

/** The app's words for a failure, as {@link provideFailureWords} gives them; none unless given. */
export const FAILURE_WORDS = new InjectionToken<FailureWords>('FAILURE_WORDS');

/**
 * Words every failure an `action` meets the same way across the app, such as
 * `provideFailureWords((failure) => failure.reason === 'unavailable' ? m.try_again_soon() : m.went_wrong())`, so a
 * page words only the failures it means differently.
 */
export function provideFailureWords(words: FailureWords): EnvironmentProviders {
    return makeEnvironmentProviders([{ provide: FAILURE_WORDS, useValue: words }]);
}
