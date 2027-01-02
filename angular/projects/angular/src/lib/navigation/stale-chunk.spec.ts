import { TestBed } from '@angular/core/testing';
import { NavigationError } from '@angular/router';
import { FakeNavigation, provideFakeNavigation } from '@meadowlark-software/angular/testing';
import { beforeEach, describe, expect, it } from 'vitest';
import { reloadOnStaleChunk } from './stale-chunk';

const STALE = new TypeError('Failed to fetch dynamically imported module: https://shop.example/chunk-ABCDEFGH.js');

describe('reloadOnStaleChunk', () => {
    beforeEach(() => {
        sessionStorage.clear();
        TestBed.configureTestingModule({ providers: [provideFakeNavigation()] });
    });

    function fail(url: string, error: unknown): void {
        TestBed.runInInjectionContext(() => {
            reloadOnStaleChunk(new NavigationError(1, url, error));
        });
    }

    it('loads the address afresh once', () => {
        fail('/orders', STALE);
        fail('/orders', STALE);

        expect(TestBed.inject(FakeNavigation).visited).toEqual(['/orders']);
    });

    it('leaves any other error to the router', () => {
        fail('/orders', new Error('Cannot match any routes'));

        expect(TestBed.inject(FakeNavigation).visited).toEqual([]);
    });

    it('never leaves the site', () => {
        fail('//evil.example/orders', STALE);

        expect(TestBed.inject(FakeNavigation).visited).toEqual([]);
    });
});
