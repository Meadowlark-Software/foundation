import { TestBed } from '@angular/core/testing';
import { signal } from '@angular/core';
import { describe, expect, it } from 'vitest';
import type { Failure, FailureReason } from './failure';
import type { LoadState } from './loadable';
import type { LoadFailureWords } from './page-load';
import { describeFailure, describeLoadFailure, pageLoad, pageStateOf, pageStopOf } from './page-load';

function failure(reason: FailureReason, retryAfterSeconds: number | null = null): Failure {
    return { reason, status: 0, body: null, retryAfterSeconds };
}

const WORDS: LoadFailureWords = {
    failed: () => 'Your orders could not be loaded.',
    signIn: () => 'Sign in to see your orders.',
    rateLimited: (failed) => `Wait ${String(failed.retryAfterSeconds)} seconds.`,
};

describe('pageStopOf', () => {
    it.each<[FailureReason, string]>([
        ['signIn', 'signIn'],
        ['noAccess', 'noAccess'],
        ['gone', 'failed'],
        ['unavailable', 'failed'],
        ['unreachable', 'failed'],
    ])('stops a page for %s as %s', (reason, stop) => {
        expect(pageStopOf(reason)).toBe(stop);
    });
});

describe('pageStateOf', () => {
    it('is the load’s state until it fails, then why the page stops', () => {
        expect(pageStateOf({ state: 'loading' })).toBe('loading');
        expect(pageStateOf({ state: 'ready', value: 1 })).toBe('ready');
        expect(pageStateOf({ state: 'failed', failure: failure('noAccess') })).toBe('noAccess');
    });
});

describe('describeFailure', () => {
    it('says the page’s words for the reason, passing the failure on', () => {
        expect(describeFailure(failure('signIn'), WORDS)).toBe('Sign in to see your orders.');
        expect(describeFailure(failure('rateLimited', 30), WORDS)).toBe('Wait 30 seconds.');
    });

    it('says the words for any failure when the reason has none', () => {
        expect(describeFailure(failure('conflict'), WORDS)).toBe('Your orders could not be loaded.');
    });

    it('says nothing for a load that did not fail', () => {
        expect(describeLoadFailure({ state: 'ready', value: 1 }, WORDS)).toBe('');
    });
});

describe('pageLoad', () => {
    it('shows the value only while ready, and the failure in the page’s words', () => {
        const state = signal<LoadState<number>>({ state: 'ready', value: 7 });
        const value = signal<number | null>(7);
        const page = TestBed.runInInjectionContext(() => pageLoad({ state, value }, WORDS));
        expect(page.state()).toBe('ready');
        expect(page.ready()).toBe(7);
        expect(page.failure()).toBe('');

        state.set({ state: 'failed', failure: failure('signIn') });

        expect(page.state()).toBe('signIn');
        expect(page.ready()).toBeNull();
        expect(page.failure()).toBe('Sign in to see your orders.');
    });
});
