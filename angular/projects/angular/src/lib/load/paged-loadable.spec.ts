import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { Subject } from 'rxjs';
import { describe, expect, it, vi } from 'vitest';
import type { Page } from './paged-loadable';
import { pagedLoadable } from './paged-loadable';

interface Asked {
    readonly argument: string;
    readonly after: string | null;
    readonly answer: Subject<Page<number>>;
}

function setUp() {
    const asked: Asked[] = [];
    const request = vi.fn((argument: string, after: string | null) => {
        const answer = new Subject<Page<number>>();
        asked.push({ argument, after, answer });
        return answer;
    });
    const load = TestBed.runInInjectionContext(() => pagedLoadable(request));
    return { asked, request, load };
}

function answer(asked: Asked | undefined, items: number[], next: string | null): void {
    asked?.answer.next({ items, next });
}

describe('pagedLoadable', () => {
    it('asks nothing until the first reload', () => {
        const { request, load } = setUp();

        expect(request).not.toHaveBeenCalled();
        expect(load.state()).toEqual({ state: 'loading' });
        expect(load.items()).toEqual([]);
    });

    it('keeps each page after the ones before, asking with the last cursor', () => {
        const { asked, load } = setUp();

        load.reload('-placed');
        answer(asked[0], [1, 2], 'c2');
        expect(load.items()).toEqual([1, 2]);
        expect(load.hasMore()).toBe(true);

        load.loadMore();
        expect(load.loadingMore()).toBe(true);
        expect(load.state()).toEqual({ state: 'ready', value: [1, 2] });
        expect(asked[1]).toMatchObject({ argument: '-placed', after: 'c2' });
        answer(asked[1], [3], null);

        expect(load.items()).toEqual([1, 2, 3]);
        expect(load.state()).toEqual({ state: 'ready', value: [1, 2, 3] });
        expect(load.hasMore()).toBe(false);
        expect(load.loadingMore()).toBe(false);
    });

    it('asks for no more when none is left, or while a page loads', () => {
        const { asked, load } = setUp();

        load.reload('-placed');
        load.loadMore();
        answer(asked[0], [1], 'c1');
        load.loadMore();
        load.loadMore();
        answer(asked[1], [2], null);
        load.loadMore();

        expect(asked).toHaveLength(2);
    });

    it('keeps the rows when a later page fails, and asks for the same page again', () => {
        const { asked, load } = setUp();

        load.reload('-placed');
        answer(asked[0], [1, 2], 'c2');
        load.loadMore();
        asked[1]?.answer.error(new HttpErrorResponse({ status: 503 }));

        expect(load.moreFailure()).toMatchObject({ reason: 'unavailable' });
        expect(load.state()).toEqual({ state: 'ready', value: [1, 2] });

        load.loadMore();
        expect(load.moreFailure()).toBeNull();
        expect(asked[2]).toMatchObject({ after: 'c2' });
    });

    // The same refused cursor was once sent again on every retry, so the list could never load more.
    it('starts again from the first page when the API refuses the cursor, keeping the rows until it arrives', () => {
        const { asked, load } = setUp();

        load.reload('-placed');
        answer(asked[0], [1, 2], 'c2');
        load.loadMore();
        asked[1]?.answer.error(new HttpErrorResponse({ status: 400, error: { status: 400, code: 'badCursor' } }));

        expect(asked[2]).toMatchObject({ argument: '-placed', after: null });
        expect(load.loadingMore()).toBe(true);
        expect(load.items()).toEqual([1, 2]);

        answer(asked[2], [3, 4], 'c4');
        expect(load.items()).toEqual([3, 4]);
        expect(load.state()).toEqual({ state: 'ready', value: [3, 4] });
        load.loadMore();
        expect(asked[3]).toMatchObject({ after: 'c4' });
    });

    it('fails when the API refuses a first page, without asking again', () => {
        const { asked, load } = setUp();

        load.reload('-placed');
        asked[0]?.answer.error(new HttpErrorResponse({ status: 400, error: { status: 400, code: 'badCursor' } }));

        expect(asked).toHaveLength(1);
        expect(load.state().state).toBe('failed');
    });

    it('reports a failed first page with no rows, and asks again only when reloaded', () => {
        const { asked, load } = setUp();

        load.reload('-placed');
        asked[0]?.answer.error(new HttpErrorResponse({ status: 503 }));

        expect(load.state()).toMatchObject({ state: 'failed', failure: { reason: 'unavailable' } });
        expect(load.items()).toEqual([]);
        expect(load.hasMore()).toBe(false);
        expect(load.loadingMore()).toBe(false);
        expect(load.moreFailure()).toBeNull();

        load.loadMore();
        expect(asked).toHaveLength(1);

        load.reload('-placed');
        expect(load.state()).toEqual({ state: 'loading' });
        expect(asked[1]).toMatchObject({ argument: '-placed', after: null });
    });

    it('starts again from the first page when reloaded with another order, dropping a page under way', () => {
        const { asked, load } = setUp();

        load.reload('-placed');
        answer(asked[0], [1, 2], 'c2');
        load.loadMore();
        load.reload('customer');
        answer(asked[1], [9], null);

        expect(asked[2]).toMatchObject({ argument: 'customer', after: null });
        expect(load.items()).toEqual([]);
        answer(asked[2], [7, 8], null);
        expect(load.items()).toEqual([7, 8]);
    });
});
