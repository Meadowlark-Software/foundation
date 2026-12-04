import { TestBed } from '@angular/core/testing';
import { NavigationError } from '@angular/router';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { BrowserNavigation } from './browser-navigation';
import { reloadOnStaleChunk } from './stale-chunk';

const STALE = new TypeError('Failed to fetch dynamically imported module: https://shop.example/chunk-ABCDEFGH.js');

describe('reloadOnStaleChunk', () => {
    const goTo = vi.fn();

    beforeEach(() => {
        sessionStorage.clear();
        goTo.mockReset();
        TestBed.configureTestingModule({ providers: [{ provide: BrowserNavigation, useValue: { goTo } }] });
    });

    function fail(url: string, error: unknown): void {
        TestBed.runInInjectionContext(() => {
            reloadOnStaleChunk(new NavigationError(1, url, error));
        });
    }

    it('loads the address afresh once', () => {
        fail('/orders', STALE);
        fail('/orders', STALE);

        expect(goTo).toHaveBeenCalledExactlyOnceWith('/orders');
    });

    it('leaves any other error to the router', () => {
        fail('/orders', new Error('Cannot match any routes'));

        expect(goTo).not.toHaveBeenCalled();
    });

    it('never leaves the site', () => {
        fail('//evil.example/orders', STALE);

        expect(goTo).not.toHaveBeenCalled();
    });
});
