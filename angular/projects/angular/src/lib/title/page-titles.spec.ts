import { ChangeDetectionStrategy, Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Title } from '@angular/platform-browser';
import { provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { describe, expect, it } from 'vitest';
import { namePageAfter, providePageTitles } from './page-titles';

const orderNumber = signal<string | undefined>(undefined);

@Component({ selector: 'mdl-blank', template: '', changeDetection: ChangeDetectionStrategy.OnPush })
class BlankPage {}

@Component({ selector: 'mdl-order', template: '', changeDetection: ChangeDetectionStrategy.OnPush })
class OrderPage {
    constructor() {
        namePageAfter(() => orderNumber());
    }
}

let harness: RouterTestingHarness;

async function navigate(url: string): Promise<string> {
    TestBed.configureTestingModule({
        providers: [
            provideRouter([
                { path: '', component: BlankPage },
                { path: 'orders', component: BlankPage, title: 'Orders' },
                { path: 'order', component: OrderPage, title: 'Order' },
            ]),
            providePageTitles('Shop'),
        ],
    });
    harness = await RouterTestingHarness.create();
    await harness.navigateByUrl(url);
    return TestBed.inject(Title).getTitle();
}

describe('providePageTitles', () => {
    it('names the tab after the route and the application', async () => {
        expect(await navigate('/orders')).toBe('Orders · Shop');
    });

    it('names a route without a title after the application alone', async () => {
        expect(await navigate('/')).toBe('Shop');
    });
});

describe('namePageAfter', () => {
    it('renames the tab once the page knows what it shows', async () => {
        orderNumber.set(undefined);
        expect(await navigate('/order')).toBe('Order · Shop');

        orderNumber.set('Order 17');
        harness.detectChanges();

        expect(TestBed.inject(Title).getTitle()).toBe('Order 17 · Shop');
    });
});
