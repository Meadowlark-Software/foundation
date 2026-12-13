import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { Subject, of, throwError } from 'rxjs';
import { describe, expect, it, vi } from 'vitest';
import { loadable } from './loadable';

const ORDER = { id: 'order-17', total: 42 };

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
});
