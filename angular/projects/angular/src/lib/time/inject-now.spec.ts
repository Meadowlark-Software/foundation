import { TestBed } from '@angular/core/testing';
import { FakeClock, provideFakeClock } from '@meadowlark-software/angular/testing';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { NOW_PERIOD_MS, injectNow } from './inject-now';

const START = Date.UTC(2026, 11, 3, 9, 30);

describe('injectNow', () => {
    beforeEach(() => {
        vi.useFakeTimers();
        TestBed.configureTestingModule({ providers: [provideFakeClock(START)] });
    });

    afterEach(() => {
        vi.useRealTimers();
    });

    it('starts at the clock’s time and moves on with it every period', () => {
        const now = TestBed.runInInjectionContext(() => injectNow());
        const clock = TestBed.inject(FakeClock);
        expect(now()).toBe(START);

        clock.advance(NOW_PERIOD_MS);
        vi.advanceTimersByTime(NOW_PERIOD_MS);

        expect(now()).toBe(START + NOW_PERIOD_MS);
    });

    it('stops when what it was injected into is destroyed', () => {
        const now = TestBed.runInInjectionContext(() => injectNow(1000));
        const clock = TestBed.inject(FakeClock);

        TestBed.resetTestingModule();
        clock.advance(5000);
        vi.advanceTimersByTime(5000);

        expect(now()).toBe(START);
    });
});
