import { HttpErrorResponse } from '@angular/common/http';
import { effect, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import type { Observable } from 'rxjs';
import { EMPTY, Subject, firstValueFrom, map, throwError } from 'rxjs';
import { describe, expect, it, vi } from 'vitest';
import type { Action } from './action';
import { action } from './action';
import type { Failure } from './failure';

const WORDS = { failed: () => 'No.' };
const UNAVAILABLE = new HttpErrorResponse({ status: 503 });

describe('action', () => {
    it('is pending with its argument while it runs, and tells onDone when the server has done it', () => {
        const answer = new Subject<string>();
        const done = vi.fn();
        const deleting = TestBed.runInInjectionContext(() =>
            action((id: string) => answer.pipe(map((said) => `${id} ${said}`)), { onDone: done, words: WORDS }),
        );

        deleting.run('order-17');

        expect(deleting.pending()).toBe('order-17');
        expect(deleting.running()).toBe(true);

        answer.next('deleted');

        expect(deleting.running()).toBe(false);
        expect(deleting.pending()).toBeNull();
        expect(done).toHaveBeenCalledWith('order-17 deleted', 'order-17');
    });

    it('runs a request that returns a promise', async () => {
        const done = vi.fn();
        const saving = TestBed.runInInjectionContext(() => action((id: string) => Promise.resolve(`${id} saved`), { onDone: done, words: WORDS }));

        saving.run('order-17');
        expect(saving.running()).toBe(true);

        await vi.waitFor(() => {
            expect(done).toHaveBeenCalledWith('order-17 saved', 'order-17');
        });
        expect(saving.running()).toBe(false);
    });

    it('fails with words when the promise is rejected', async () => {
        const saving = TestBed.runInInjectionContext(() => action(() => firstValueFrom(throwError(() => UNAVAILABLE)), { words: WORDS }));

        saving.run();

        await vi.waitFor(() => {
            expect(saving.problem()).toBe('No.');
        });
        expect(saving.failure()?.reason).toBe('unavailable');
    });

    it('run in an effect, does not run the effect again when it ends', () => {
        const chosen = signal('order-17');
        const answer = new Subject<void>();
        const request = vi.fn<(id: string) => Subject<void>>(() => answer);
        TestBed.runInInjectionContext(() => {
            const opening = action(request, { words: WORDS });
            effect(() => {
                opening.run(chosen());
            });
        });
        TestBed.tick();

        answer.next();
        TestBed.tick();

        expect(request).toHaveBeenCalledExactlyOnceWith('order-17');
    });

    it('ignores a run while another is under way', () => {
        const request = vi.fn(() => new Subject<void>());
        const saving = TestBed.runInInjectionContext(() => action(request, { words: WORDS }));

        saving.run();
        saving.run();

        expect(request).toHaveBeenCalledTimes(1);
    });

    it('counts a run whose argument is null as one', () => {
        const request = vi.fn<(reason: string | null) => Subject<void>>(() => new Subject<void>());
        const clearing = TestBed.runInInjectionContext(() => action((reason: string | null) => request(reason), { words: WORDS }));

        clearing.run(null);
        clearing.run(null);

        expect(clearing.running()).toBe(true);
        expect(request).toHaveBeenCalledExactlyOnceWith(null);
    });

    it('keeps the failure and its words until the next run, and tells onFailed', () => {
        let failing = true;
        const answer = new Subject<void>();
        const onFailed = vi.fn();
        const words = { failed: (_: Failure, id: string) => `${id} could not be saved.` };
        const saving = TestBed.runInInjectionContext(() =>
            action((id: string) => (failing ? throwError(() => UNAVAILABLE) : answer.pipe(map(() => id))), { words, onFailed }),
        );

        saving.run('order-17');

        expect(saving.failure()).toMatchObject({ reason: 'unavailable', status: 503 });
        expect(saving.problem()).toBe('order-17 could not be saved.');
        expect(onFailed).toHaveBeenCalledExactlyOnceWith(expect.objectContaining({ reason: 'unavailable' }), 'order-17', UNAVAILABLE);

        failing = false;
        saving.run('order-17');

        expect(saving.failure()).toBeNull();
        expect(saving.problem()).toBeNull();
    });

    // A failed action once showed nothing when no one had worded it, so the page looked as if nothing had been asked.
    it('is refused when a failure would show nothing', () => {
        expect(() => TestBed.runInInjectionContext(() => action(() => EMPTY))).toThrow('provideFailureWords');
        expect(() => TestBed.runInInjectionContext(() => action(() => EMPTY, { words: { conflict: () => 'Taken.' } }))).toThrow('provideFailureWords');
    });

    it('needs no words when onFailed tells of the failure', () => {
        const onFailed = vi.fn();
        const saving = TestBed.runInInjectionContext(() => action(() => throwError(() => UNAVAILABLE), { onFailed }));

        saving.run();

        expect(onFailed).toHaveBeenCalledOnce();
        expect(saving.problem()).toBeNull();
        expect(saving.failure()?.reason).toBe('unavailable');
    });

    it('forgets the last failure when asked', () => {
        const saving = TestBed.runInInjectionContext(() => action(() => throwError(() => UNAVAILABLE), { words: WORDS }));
        saving.run();

        saving.clearProblem();

        expect(saving.problem()).toBeNull();
        expect(saving.failure()).toBeNull();
    });

    it('ends when the request gives no value, without telling onDone', () => {
        const done = vi.fn();
        const deleting = TestBed.runInInjectionContext(() => action((id: string) => EMPTY.pipe(map(() => id)), { onDone: done, words: WORDS }));

        deleting.run('order-17');

        expect(deleting.running()).toBe(false);
        expect(deleting.failure()).toBeNull();
        expect(done).not.toHaveBeenCalled();
    });

    it('keeps the run that onDone started under way when the first request completes', () => {
        const answers = [new Subject<string>(), new Subject<string>()];
        const saving: Action<number> = TestBed.runInInjectionContext(() =>
            action((step: number) => answers[step] ?? EMPTY, {
                words: WORDS,
                onDone: (_, step) => {
                    saving.run(step + 1);
                },
            }),
        );

        saving.run(0);
        answers[0]?.next('saved');
        answers[0]?.complete();

        expect(saving.pending()).toBe(1);
    });

    it('fails when the request throws before it returns, and can run again', () => {
        const refused = new Error('order-17 is not saved yet');
        const request = vi.fn<(id: string) => Observable<string>>(() => {
            throw refused;
        });
        const onFailed = vi.fn();
        const deleting = TestBed.runInInjectionContext(() => action(request, { words: { failed: () => 'Choose an order.' }, onFailed }));

        deleting.run('order-17');

        expect(deleting.running()).toBe(false);
        expect(deleting.problem()).toBe('Choose an order.');
        expect(onFailed).toHaveBeenCalledWith(expect.anything(), 'order-17', refused);

        deleting.run('order-17');
        expect(request).toHaveBeenCalledTimes(2);
    });
});
