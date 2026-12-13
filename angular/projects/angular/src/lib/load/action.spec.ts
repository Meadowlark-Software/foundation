import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import type { Observable } from 'rxjs';
import { EMPTY, Subject, map, throwError } from 'rxjs';
import { describe, expect, it, vi } from 'vitest';
import type { Action } from './action';
import { action } from './action';
import { provideFailureWords } from './failure-words';

const UNAVAILABLE = new HttpErrorResponse({ status: 503 });

describe('action', () => {
    it('is pending with its argument while it runs, and tells done when the server has done it', () => {
        const answer = new Subject<string>();
        const done = vi.fn();
        const deleting = TestBed.runInInjectionContext(() => action((id: string) => answer.pipe(map((said) => `${id} ${said}`)), { done }));

        deleting.run('order-17');

        expect(deleting.pending()).toBe('order-17');
        expect(deleting.running()).toBe(true);

        answer.next('deleted');

        expect(deleting.running()).toBe(false);
        expect(deleting.pending()).toBeNull();
        expect(done).toHaveBeenCalledWith('order-17 deleted', 'order-17');
    });

    it('ignores a run while another is under way', () => {
        const request = vi.fn(() => new Subject<void>());
        const saving = TestBed.runInInjectionContext(() => action(request));

        saving.run();
        saving.run();

        expect(request).toHaveBeenCalledTimes(1);
    });

    it('counts a run whose argument is null as one', () => {
        const request = vi.fn<(reason: string | null) => Subject<void>>(() => new Subject<void>());
        const clearing = TestBed.runInInjectionContext(() => action((reason: string | null) => request(reason)));

        clearing.run(null);
        clearing.run(null);

        expect(clearing.running()).toBe(true);
        expect(request).toHaveBeenCalledExactlyOnceWith(null);
    });

    it('keeps the failure and the words the page gives it, until the next run', () => {
        let failing = true;
        const answer = new Subject<void>();
        const failed = vi.fn(() => 'The order could not be saved.');
        const saving = TestBed.runInInjectionContext(() => action(() => (failing ? throwError(() => UNAVAILABLE) : answer), { failed }));

        saving.run();

        expect(saving.failure()).toMatchObject({ reason: 'unavailable', status: 503 });
        expect(saving.problem()).toBe('The order could not be saved.');
        expect(failed).toHaveBeenCalledWith(expect.objectContaining({ reason: 'unavailable' }), undefined, UNAVAILABLE);

        failing = false;
        saving.run();

        expect(saving.failure()).toBeNull();
        expect(saving.problem()).toBeNull();
    });

    it('words a failure as the app does, unless the page words it itself, even as nothing', () => {
        TestBed.configureTestingModule({ providers: [provideFailureWords((failure) => `Failed: ${failure.reason}`)] });
        const fail = () => throwError(() => UNAVAILABLE);
        const app = TestBed.runInInjectionContext(() => action(fail));
        const page = TestBed.runInInjectionContext(() => action(fail, { failed: () => null }));

        app.run();
        page.run();

        expect(app.problem()).toBe('Failed: unavailable');
        expect(page.problem()).toBeNull();
        expect(page.failure()).not.toBeNull();
    });

    it('says nothing of a failure when neither the app nor the page words it', () => {
        const saving = TestBed.runInInjectionContext(() => action(() => throwError(() => UNAVAILABLE)));

        saving.run();

        expect(saving.problem()).toBeNull();
        expect(saving.failure()?.reason).toBe('unavailable');
    });

    it('forgets the last failure when asked', () => {
        const saving = TestBed.runInInjectionContext(() => action(() => throwError(() => UNAVAILABLE), { failed: () => 'No.' }));
        saving.run();

        saving.clearProblem();

        expect(saving.problem()).toBeNull();
        expect(saving.failure()).toBeNull();
    });

    it('ends when the request gives no value, without telling done', () => {
        const done = vi.fn();
        const deleting = TestBed.runInInjectionContext(() => action((id: string) => EMPTY.pipe(map(() => id)), { done }));

        deleting.run('order-17');

        expect(deleting.running()).toBe(false);
        expect(deleting.failure()).toBeNull();
        expect(done).not.toHaveBeenCalled();
    });

    it('keeps the run that done started under way when the first request completes', () => {
        const answers = [new Subject<string>(), new Subject<string>()];
        const saving: Action<number> = TestBed.runInInjectionContext(() =>
            action((step: number) => answers[step] ?? EMPTY, {
                done: (_, step) => {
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
        const failed = vi.fn(() => 'Choose an order.');
        const deleting = TestBed.runInInjectionContext(() => action(request, { failed }));

        deleting.run('order-17');

        expect(deleting.running()).toBe(false);
        expect(deleting.problem()).toBe('Choose an order.');
        expect(failed).toHaveBeenCalledWith(expect.anything(), 'order-17', refused);

        deleting.run('order-17');
        expect(request).toHaveBeenCalledTimes(2);
    });
});
