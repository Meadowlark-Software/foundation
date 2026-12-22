import { TestBed } from '@angular/core/testing';
import { signal } from '@angular/core';
import { describe, expect, it } from 'vitest';
import type { Failure, FailureReason } from './failure';
import type { LoadState } from './loadable';
import type { OwnFailureWords } from './failure-words';
import { pageLoad, pageStateOf, pageStopOf } from './page-load';

function failure(reason: FailureReason): Failure {
    return { reason, status: 0, body: null, retryAfterSeconds: null };
}

const WORDS: OwnFailureWords = {
    failed: () => 'Your orders could not be loaded.',
    signIn: () => 'Sign in to see your orders.',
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

describe('pageLoad', () => {
    function pageOf(state: LoadState<number>, words: OwnFailureWords = WORDS) {
        return TestBed.runInInjectionContext(() => pageLoad({ state: signal(state) }, words));
    }

    it('shows the value only while ready, and the failure in the page’s words', () => {
        const ready = pageOf({ state: 'ready', value: 7 });
        expect(ready.state()).toBe('ready');
        expect(ready.ready()).toBe(7);
        expect(ready.problem()).toBeNull();

        const failed = pageOf({ state: 'failed', failure: failure('signIn') });
        expect(failed.state()).toBe('signIn');
        expect(failed.ready()).toBeNull();
        expect(failed.problem()).toBe('Sign in to see your orders.');
    });
});
