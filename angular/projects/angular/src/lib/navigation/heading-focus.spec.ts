import { ChangeDetectionStrategy, Component } from '@angular/core';
import type { ComponentFixture } from '@angular/core/testing';
import { TestBed } from '@angular/core/testing';
import { Router, RouterOutlet, provideRouter } from '@angular/router';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { focusHeadingOnNavigation } from './heading-focus';

@Component({ selector: 'mdl-orders', template: '<h1>Orders</h1>', changeDetection: ChangeDetectionStrategy.OnPush })
class OrdersPage {}

@Component({ selector: 'mdl-people', template: '<h1>People</h1>', changeDetection: ChangeDetectionStrategy.OnPush })
class PeoplePage {}

@Component({ selector: 'mdl-loading', template: '<p>Loading</p>', changeDetection: ChangeDetectionStrategy.OnPush })
class LoadingPage {}

const onNewPage = vi.fn();

@Component({
    selector: 'mdl-shell',
    imports: [RouterOutlet],
    template: '<h1>Shop</h1><main><router-outlet /></main>',
    changeDetection: ChangeDetectionStrategy.OnPush,
})
class Shell {
    constructor() {
        focusHeadingOnNavigation(onNewPage);
    }
}

let fixture: ComponentFixture<Shell>;

async function open(...addresses: readonly string[]): Promise<void> {
    TestBed.configureTestingModule({
        providers: [
            provideRouter([
                { path: 'orders', component: OrdersPage },
                { path: 'people', component: PeoplePage },
                { path: 'loading', component: LoadingPage },
            ]),
        ],
    });
    fixture = TestBed.createComponent(Shell);
    document.body.append(fixture.nativeElement as HTMLElement);
    for (const address of addresses) {
        await TestBed.inject(Router).navigateByUrl(address);
        await fixture.whenStable();
    }
}

describe('focusHeadingOnNavigation', () => {
    afterEach(() => {
        (fixture.nativeElement as HTMLElement).remove();
        onNewPage.mockReset();
    });

    it('focuses the new page’s own heading, not the shell’s, and calls back first', async () => {
        onNewPage.mockImplementation(() => {
            expect(document.activeElement).toBe(document.body);
        });

        await open('/orders', '/people');

        expect(document.activeElement?.textContent).toBe('People');
        expect(document.activeElement?.getAttribute('tabindex')).toBe('-1');
        expect(onNewPage).toHaveBeenCalledTimes(1);
    });

    it('leaves the focus alone on the first page', async () => {
        await open('/orders');

        expect(document.activeElement).toBe(document.body);
    });

    it('leaves the focus alone when only the query or the fragment changes', async () => {
        await open('/orders', '/orders?sort=total', '/orders?sort=total#late');

        expect(document.activeElement).toBe(document.body);
        expect(onNewPage).not.toHaveBeenCalled();
    });

    it('focuses main while the page has no heading yet', async () => {
        await open('/orders', '/loading');

        expect(document.activeElement?.tagName).toBe('MAIN');
    });
});
