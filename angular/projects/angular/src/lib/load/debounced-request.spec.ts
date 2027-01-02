import { HttpErrorResponse } from '@angular/common/http';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Subject, of, throwError } from 'rxjs';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { REQUEST_DEBOUNCE_MS, debouncedRequest } from './debounced-request';

describe('debouncedRequest', () => {
    beforeEach(() => {
        vi.useFakeTimers();
    });

    afterEach(() => {
        vi.useRealTimers();
    });

    function settle(ms = REQUEST_DEBOUNCE_MS): void {
        TestBed.tick();
        vi.advanceTimersByTime(ms);
    }

    it('sends nothing while the input is undefined', () => {
        const send = vi.fn((term: string) => of(term));
        const request = TestBed.runInInjectionContext(() => debouncedRequest(signal<string | undefined>(undefined), send));

        settle();

        expect(send).not.toHaveBeenCalled();
        expect(request.state()).toEqual({ state: 'idle' });
    });

    it('cancels a waiting request and is idle again when the input becomes undefined', () => {
        const input = signal<string | undefined>('a');
        const send = vi.fn((term: string) => of(term));
        const request = TestBed.runInInjectionContext(() => debouncedRequest(input, send));
        TestBed.tick();
        vi.advanceTimersByTime(REQUEST_DEBOUNCE_MS - 1);

        input.set(undefined);
        settle();

        expect(send).not.toHaveBeenCalled();
        expect(request.state()).toEqual({ state: 'idle' });
    });

    // Null and undefined once counted as the same input, so a change from one to the other did nothing.
    it('sends null, which is an input, and is idle again when it becomes undefined', () => {
        const input = signal<string | null | undefined>(undefined);
        const send = vi.fn((term: string | null) => of(term ?? 'all'));
        const request = TestBed.runInInjectionContext(() => debouncedRequest(input, send));
        settle();

        input.set(null);
        settle();
        expect(send).toHaveBeenCalledExactlyOnceWith(null);
        expect(request.state()).toEqual({ state: 'ready', value: 'all' });

        input.set(undefined);
        settle();
        expect(request.state()).toEqual({ state: 'idle' });
    });

    it('works at once and sends the input only once it stays unchanged', () => {
        const input = signal<string | undefined>('a');
        const send = vi.fn((term: string) => of(term.toUpperCase()));
        const request = TestBed.runInInjectionContext(() => debouncedRequest(input, send));

        settle(REQUEST_DEBOUNCE_MS - 1);
        expect(request.state()).toEqual({ state: 'loading' });
        input.set('ab');
        settle();

        expect(send).toHaveBeenCalledExactlyOnceWith('ab');
        expect(request.state()).toEqual({ state: 'ready', value: 'AB' });
        expect(request.value()).toBe('AB');
    });

    it('sends an equal input only once, unless retried', () => {
        const input = signal<{ readonly term: string } | undefined>({ term: 'a' });
        const send = vi.fn(() => of(1));
        const request = TestBed.runInInjectionContext(() => debouncedRequest(input, send));
        settle();

        input.set({ term: 'a' });
        settle();
        expect(send).toHaveBeenCalledTimes(1);

        request.retry();
        settle();
        expect(send).toHaveBeenCalledTimes(2);
    });

    it('drops an answer a newer input has replaced', () => {
        const input = signal<string | undefined>('first');
        const answers = new Map([
            ['first', new Subject<string>()],
            ['second', new Subject<string>()],
        ]);
        const request = TestBed.runInInjectionContext(() => debouncedRequest(input, (term: string) => answers.get(term)!));
        settle();

        input.set('second');
        TestBed.tick();
        answers.get('first')!.next('stale');
        expect(request.state()).toEqual({ state: 'loading' });

        vi.advanceTimersByTime(REQUEST_DEBOUNCE_MS);
        answers.get('second')!.next('fresh');
        expect(request.value()).toBe('fresh');
    });

    it('fails with the failure and keeps the last answer', () => {
        const input = signal<number | undefined>(1);
        const request = TestBed.runInInjectionContext(() =>
            debouncedRequest(input, (n: number) => (n === 2 ? throwError(() => new HttpErrorResponse({ status: 404 })) : of(n))),
        );
        settle();

        input.set(2);
        settle();

        const state = request.state();
        expect(state.state === 'failed' ? state.failure.reason : state.state).toBe('gone');
        expect(request.value()).toBe(1);
    });
});
