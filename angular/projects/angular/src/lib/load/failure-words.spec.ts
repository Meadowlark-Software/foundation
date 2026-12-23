import { TestBed } from '@angular/core/testing';
import { describe, expect, it } from 'vitest';
import type { Failure, FailureReason } from './failure';
import type { FailureWords, OwnFailureWords } from './failure-words';
import { injectFailureWords, provideFailureWords } from './failure-words';

const APP: FailureWords = {
    failed: () => 'Something went wrong.',
    rateLimited: (failure) => `Wait ${String(failure.retryAfterSeconds)} seconds.`,
};

function failure(reason: FailureReason): Failure {
    return { reason, status: 0, body: null, retryAfterSeconds: 30 };
}

function wordsOf(own?: OwnFailureWords) {
    return TestBed.runInInjectionContext(() => injectFailureWords(own));
}

describe('injectFailureWords', () => {
    it('takes a page’s words for the reason, then the app’s, then the page’s for any failure', () => {
        TestBed.configureTestingModule({ providers: [provideFailureWords(APP)] });
        const words = wordsOf({ failed: () => 'Your orders could not be loaded.', signIn: () => 'Sign in to see your orders.' });

        expect(words(failure('signIn'))).toBe('Sign in to see your orders.');
        expect(words(failure('rateLimited'))).toBe('Wait 30 seconds.');
        expect(words(failure('conflict'))).toBe('Your orders could not be loaded.');
        expect(words(failure('failed'))).toBe('Your orders could not be loaded.');
    });

    it('takes the app’s words for any failure when the page has none', () => {
        TestBed.configureTestingModule({ providers: [provideFailureWords(APP)] });

        expect(wordsOf()(failure('conflict'))).toBe('Something went wrong.');
    });

    it('needs none from the app when the page words any failure', () => {
        expect(wordsOf({ failed: () => 'No.' })(failure('gone'))).toBe('No.');
    });

    it('is refused when some failure would have no words', () => {
        expect(() => wordsOf({ signIn: () => 'Sign in.' })).toThrow('provideFailureWords');
    });
});
