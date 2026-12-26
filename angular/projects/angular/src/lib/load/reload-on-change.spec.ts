import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import type { Observable } from 'rxjs';
import { of } from 'rxjs';
import { describe, expect, it, vi } from 'vitest';
import { loadable } from './loadable';
import { pagedLoadable } from './paged-loadable';
import { reloadOnChange } from './reload-on-change';

interface Choice {
    readonly customer: string;
}

function following(first: Choice | undefined) {
    const choice = signal(first);
    const request = vi.fn((asked: Choice) => of(`orders of ${asked.customer}`));
    const orders = TestBed.runInInjectionContext(() => {
        const load = loadable(request);
        reloadOnChange(load, () => choice());
        return load;
    });
    TestBed.tick();
    return { choice, request, orders };
}

describe('reloadOnChange', () => {
    it('loads at once, and again when the argument changes', () => {
        const { choice, orders } = following({ customer: 'Ada' });
        expect(orders.value()).toBe('orders of Ada');

        choice.set({ customer: 'Grace' });
        TestBed.tick();

        expect(orders.value()).toBe('orders of Grace');
    });

    it('waits for an argument, and keeps the last load while there is none', () => {
        const { choice, request, orders } = following(undefined);
        expect(request).not.toHaveBeenCalled();

        choice.set({ customer: 'Ada' });
        TestBed.tick();
        choice.set(undefined);
        TestBed.tick();

        expect(request).toHaveBeenCalledTimes(1);
        expect(orders.state()).toEqual({ state: 'ready', value: 'orders of Ada' });
    });

    it('does not load again for an equal argument', () => {
        const { choice, request } = following({ customer: 'Ada' });

        choice.set({ customer: 'Ada' });
        TestBed.tick();

        expect(request).toHaveBeenCalledTimes(1);
    });

    it('loads with an argument that is null', () => {
        const request = vi.fn<(customer: string | null) => Observable<string>>(() => of('every order'));

        TestBed.runInInjectionContext(() => {
            reloadOnChange(loadable(request), () => null);
        });
        TestBed.tick();

        expect(request).toHaveBeenCalledExactlyOnceWith(null);
    });

    it('reloads a paged load from its first page', () => {
        const order = signal<'placed' | 'total'>('placed');
        const orders = TestBed.runInInjectionContext(() => {
            const load = pagedLoadable((by: 'placed' | 'total', after) => Promise.resolve({ items: [`${by} ${after ?? 'first'}`], next: null }));
            reloadOnChange(load, order);
            return load;
        });
        TestBed.tick();
        order.set('total');
        TestBed.tick();

        return vi.waitFor(() => {
            expect(orders.items()).toEqual(['total first']);
        });
    });
});
