import { HttpErrorResponse, HttpHeaders } from '@angular/common/http';
import { effect, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Subject, firstValueFrom, of, throwError } from 'rxjs';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { loadable } from './loadable';

const ORDER = { id: 'order-17', total: 42 };
const EVERY = 10_000;

describe('loadable', () => {
    it('asks nothing until the first reload', () => {
        const request = vi.fn(() => new Subject<typeof ORDER>());

        const load = TestBed.runInInjectionContext(() => loadable(request));

        expect(request).not.toHaveBeenCalled();
        expect(load.state()).toEqual({ state: 'loading' });
    });

    it('is ready with the value when the request answers, and tells onReady', () => {
        const answer = new Subject<typeof ORDER>();
        const onReady = vi.fn();
        const load = TestBed.runInInjectionContext(() => loadable(() => answer, { onReady }));

        load.reload();
        answer.next(ORDER);

        expect(load.state()).toEqual({ state: 'ready', value: ORDER });
        expect(load.value()).toEqual(ORDER);
        expect(onReady).toHaveBeenCalledWith(ORDER);
    });

    it('keeps the last value when a later load fails', () => {
        const answers = [new Subject<typeof ORDER>()];
        let failing = false;
        const load = TestBed.runInInjectionContext(() => loadable(() => (failing ? throwError(() => new HttpErrorResponse({ status: 503 })) : answers[0]!)));
        load.reload();
        answers[0]!.next(ORDER);

        failing = true;
        load.reload();

        const state = load.state();
        expect(state.state === 'failed' ? state.failure.reason : state.state).toBe('unavailable');
        expect(load.value()).toEqual(ORDER);
    });

    it('drops a load still under way when asked again', () => {
        const answers = new Map<string, Subject<string>>([
            ['first', new Subject<string>()],
            ['second', new Subject<string>()],
        ]);
        const load = TestBed.runInInjectionContext(() => loadable((key: string) => answers.get(key)!));

        load.reload('first');
        load.reload('second');
        answers.get('first')!.next('stale');

        expect(load.state()).toEqual({ state: 'loading' });
        answers.get('second')!.next('fresh');
        expect(load.value()).toBe('fresh');
    });

    it('fails when the request throws before it returns, and loads when asked again', () => {
        const request = vi
            .fn(() => of(ORDER))
            .mockImplementationOnce(() => {
                throw new Error('no order is chosen');
            });
        const load = TestBed.runInInjectionContext(() => loadable(request));

        load.reload();
        expect(load.state().state).toBe('failed');

        load.reload();
        expect(load.state()).toEqual({ state: 'ready', value: ORDER });
    });

    it('loads from a promise, and fails when it is rejected', async () => {
        const answers = [of(ORDER), throwError(() => new HttpErrorResponse({ status: 503 }))];
        const load = TestBed.runInInjectionContext(() => loadable((attempt: number) => firstValueFrom(answers[attempt]!)));

        load.reload(0);
        await vi.waitFor(() => {
            expect(load.state()).toEqual({ state: 'ready', value: ORDER });
        });

        load.reload(1);
        await vi.waitFor(() => {
            const state = load.state();
            expect(state.state === 'failed' ? state.failure.reason : state.state).toBe('unavailable');
        });
    });

    it('ignores the answer of a promise it no longer waits for', async () => {
        const answers = { first: new Subject<string>(), second: new Subject<string>() };
        const load = TestBed.runInInjectionContext(() => loadable((key: 'first' | 'second') => firstValueFrom(answers[key])));

        load.reload('first');
        load.reload('second');
        answers.second.next('fresh');
        answers.first.next('stale');
        await vi.waitFor(() => {
            expect(load.state().state).toBe('ready');
        });

        expect(load.value()).toBe('fresh');
    });

    it('reloaded in an effect, does not run the effect again for a signal its request reads', () => {
        const chosen = signal('order-17');
        const language = signal('en');
        const request = vi.fn((id: string) => of(`${id} ${language()}`));
        TestBed.runInInjectionContext(() => {
            const load = loadable(request);
            effect(() => {
                load.reload(chosen());
            });
        });
        TestBed.tick();

        language.set('fr');
        TestBed.tick();
        expect(request).toHaveBeenCalledTimes(1);

        chosen.set('order-18');
        TestBed.tick();
        expect(request).toHaveBeenCalledTimes(2);
    });
});

describe('loadable with polling', () => {
    let visibility: DocumentVisibilityState = 'visible';

    beforeEach(() => {
        vi.useFakeTimers();
        visibility = 'visible';
        vi.spyOn(document, 'visibilityState', 'get').mockImplementation(() => visibility);
    });

    afterEach(() => {
        vi.useRealTimers();
        vi.restoreAllMocks();
    });

    function show(state: DocumentVisibilityState): void {
        visibility = state;
        document.dispatchEvent(new Event('visibilitychange'));
    }

    it('loads again with the last argument each period after a load ends, without showing loading', () => {
        const asked: string[] = [];
        const answers: Subject<number>[] = [];
        const load = TestBed.runInInjectionContext(() =>
            loadable(
                (key: string) => {
                    asked.push(key);
                    const answer = new Subject<number>();
                    answers.push(answer);
                    return answer;
                },
                { poll: { everyMs: EVERY } },
            ),
        );

        load.reload('orders');
        vi.advanceTimersByTime(EVERY * 3);
        expect(asked).toEqual(['orders']);

        answers[0]!.next(1);
        vi.advanceTimersByTime(EVERY);
        expect(asked).toEqual(['orders', 'orders']);
        expect(load.state()).toEqual({ state: 'ready', value: 1 });

        answers[1]!.next(2);
        expect(load.value()).toBe(2);
    });

    it('keeps the last value when a poll fails, and polls on', () => {
        let failing = false;
        const load = TestBed.runInInjectionContext(() =>
            loadable(() => (failing ? throwError(() => new HttpErrorResponse({ status: 503 })) : of(ORDER)), { poll: { everyMs: EVERY } }),
        );
        load.reload();

        failing = true;
        vi.advanceTimersByTime(EVERY);
        expect(load.state().state).toBe('failed');
        expect(load.value()).toEqual(ORDER);

        failing = false;
        vi.advanceTimersByTime(EVERY);
        expect(load.state()).toEqual({ state: 'ready', value: ORDER });
    });

    // Polling once kept its own pace, so a rate-limited page kept adding to the requests it was refused for.
    it('waits as long as a refused poll says to, even when the tab is hidden and shown', () => {
        let refused = false;
        const refusal = new HttpErrorResponse({ status: 429, headers: new HttpHeaders({ 'Retry-After': String((EVERY * 4) / 1000) }) });
        const request = vi.fn(() => (refused ? throwError(() => refusal) : of(ORDER)));
        const load = TestBed.runInInjectionContext(() => loadable(request, { poll: { everyMs: EVERY } }));
        load.reload();

        refused = true;
        vi.advanceTimersByTime(EVERY);
        expect(request).toHaveBeenCalledTimes(2);

        refused = false;
        show('hidden');
        show('visible');
        vi.advanceTimersByTime(EVERY * 4 - 1);
        expect(request).toHaveBeenCalledTimes(2);

        vi.advanceTimersByTime(1);
        expect(request).toHaveBeenCalledTimes(3);
        vi.advanceTimersByTime(EVERY);
        expect(request).toHaveBeenCalledTimes(4);
    });

    it('loads at once when the tab shows again after the wait a refused poll asked for', () => {
        const refusal = new HttpErrorResponse({ status: 429, headers: new HttpHeaders({ 'Retry-After': String((EVERY * 4) / 1000) }) });
        const request = vi.fn(() => throwError(() => refusal));
        const load = TestBed.runInInjectionContext(() => loadable(request, { poll: { everyMs: EVERY } }));
        load.reload();

        show('hidden');
        vi.advanceTimersByTime(EVERY * 5);
        expect(request).toHaveBeenCalledTimes(1);

        show('visible');
        expect(request).toHaveBeenCalledTimes(2);
    });

    it('pauses while the tab is hidden and loads at once when it shows again', () => {
        const request = vi.fn(() => of(ORDER));
        const load = TestBed.runInInjectionContext(() => loadable(request, { poll: { everyMs: EVERY } }));
        load.reload();

        show('hidden');
        vi.advanceTimersByTime(EVERY * 5);
        expect(request).toHaveBeenCalledTimes(1);

        show('visible');
        expect(request).toHaveBeenCalledTimes(2);
        vi.advanceTimersByTime(EVERY);
        expect(request).toHaveBeenCalledTimes(3);
    });

    it('keeps polling while the tab is hidden when asked to', () => {
        const request = vi.fn(() => of(ORDER));
        const load = TestBed.runInInjectionContext(() => loadable(request, { poll: { everyMs: EVERY, pauseWhenHidden: false } }));
        load.reload();

        show('hidden');
        vi.advanceTimersByTime(EVERY * 2);

        expect(request).toHaveBeenCalledTimes(3);
    });

    it('skips a poll its condition refuses, and asks again the next period', () => {
        let running = true;
        const request = vi.fn(() => of(running));
        const load = TestBed.runInInjectionContext(() => loadable(request, { poll: { everyMs: EVERY, onlyWhile: (value) => value === true } }));
        load.reload();

        running = false;
        vi.advanceTimersByTime(EVERY);
        vi.advanceTimersByTime(EVERY * 3);
        expect(request).toHaveBeenCalledTimes(2);

        load.reload();
        expect(request).toHaveBeenCalledTimes(3);
    });

    it('asks its condition before polling when the tab shows again', () => {
        const request = vi.fn(() => of(false));
        const load = TestBed.runInInjectionContext(() => loadable(request, { poll: { everyMs: EVERY, onlyWhile: (value) => value === true } }));
        load.reload();

        show('hidden');
        show('visible');
        vi.advanceTimersByTime(EVERY * 3);

        expect(request).toHaveBeenCalledTimes(1);
    });

    it('polls nothing before the first reload, and stops when destroyed', () => {
        const request = vi.fn(() => of(ORDER));
        const load = TestBed.runInInjectionContext(() => loadable(request, { poll: { everyMs: EVERY } }));
        vi.advanceTimersByTime(EVERY * 2);
        show('visible');
        expect(request).not.toHaveBeenCalled();

        load.reload();
        TestBed.resetTestingModule();
        vi.advanceTimersByTime(EVERY * 2);
        show('visible');

        expect(request).toHaveBeenCalledTimes(1);
    });
});
