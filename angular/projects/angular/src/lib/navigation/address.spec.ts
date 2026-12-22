import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { describe, expect, it } from 'vitest';
import { keepInAddress, openedWith, wholeNumberOf } from './address';

@Component({ template: '' })
class OrdersPage {
    readonly search = signal<string | null>(openedWith('search'));
    readonly page = signal<number>(wholeNumberOf(openedWith('page')) ?? 1);

    constructor() {
        keepInAddress(() => ({ search: this.search(), page: this.page() === 1 ? null : this.page() }));
    }
}

@Component({ template: '' })
class WholePage {
    readonly search = signal('hauler');

    constructor() {
        keepInAddress(() => ({ search: this.search() }), { whole: true });
    }
}

async function open(url: string): Promise<{ readonly page: unknown; readonly router: Router; readonly harness: RouterTestingHarness }> {
    TestBed.configureTestingModule({
        providers: [
            provideRouter([
                { path: 'orders', component: OrdersPage },
                { path: 'whole', component: WholePage },
            ]),
        ],
    });
    const harness = await RouterTestingHarness.create();
    const page = await harness.navigateByUrl(url);
    await harness.fixture.whenStable();
    return { page, router: TestBed.inject(Router), harness };
}

describe('keepInAddress', () => {
    it('starts from the address and writes each change to it, keeping its other parameters', async () => {
        const { page, router, harness } = await open('/orders?search=hauler&page=3&tab=lines');
        const orders = page as OrdersPage;
        expect(orders.search()).toBe('hauler');
        expect(orders.page()).toBe(3);

        orders.page.set(1);
        orders.search.set('miner');
        await harness.fixture.whenStable();

        expect(router.url).toBe('/orders?search=miner&tab=lines');
    });

    it('makes the parameters the whole query when asked', async () => {
        const { router } = await open('/whole?tab=lines');

        expect(router.url).toBe('/whole?search=hauler');
    });
});

describe('wholeNumberOf', () => {
    it.each<[string | null, number | null]>([
        ['12', 12],
        ['0', 0],
        ['-1', null],
        ['1.5', null],
        ['', null],
        [null, null],
    ])('reads %s as %s', (text, expected) => {
        expect(wholeNumberOf(text)).toBe(expected);
    });
});
