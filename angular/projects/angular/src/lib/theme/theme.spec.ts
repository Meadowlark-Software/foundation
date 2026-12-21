import { TestBed } from '@angular/core/testing';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { ThemeService, applyStoredTheme, provideTheme } from './theme';

const root = document.documentElement.classList;

describe('ThemeService', () => {
    beforeEach(() => {
        localStorage.clear();
        root.remove('theme-light', 'theme-dark');
    });

    it('follows the system until a theme is chosen', () => {
        const theme = TestBed.inject(ThemeService);
        TestBed.tick();

        expect(theme.choice()).toBe('system');
        expect(theme.scheme()).toBe('light');
        expect(root.contains('theme-dark')).toBe(false);
    });

    it('draws the page in the theme chosen, and keeps the choice', () => {
        const theme = TestBed.inject(ThemeService);

        theme.choose('dark');
        TestBed.tick();

        expect(theme.scheme()).toBe('dark');
        expect(root.contains('theme-dark')).toBe(true);
        expect(localStorage.getItem('meadowlark.theme')).toBe('dark');
    });

    it('forgets the choice when the system’s is chosen again', () => {
        const theme = TestBed.inject(ThemeService);
        theme.choose('light');

        theme.choose('system');
        TestBed.tick();

        expect(localStorage.getItem('meadowlark.theme')).toBeNull();
        expect(root.contains('theme-light')).toBe(false);
    });
});

describe('the browser bar', () => {
    let meta: HTMLMetaElement;

    beforeEach(() => {
        localStorage.clear();
        root.remove('theme-light', 'theme-dark');
        meta = document.createElement('meta');
        meta.name = 'theme-color';
        document.head.append(meta);
        document.body.style.backgroundColor = 'rgb(255, 255, 255)';
    });

    afterEach(() => {
        meta.remove();
        document.body.style.backgroundColor = '';
        vi.restoreAllMocks();
    });

    it('takes the page’s color at once when the page has loaded', () => {
        TestBed.inject(ThemeService);
        TestBed.tick();

        expect(meta.content).toBe('rgb(255, 255, 255)');
    });

    it('waits once for the page to load, then takes the color of the theme chosen by then', () => {
        vi.spyOn(document, 'readyState', 'get').mockReturnValue('interactive');
        const listen = vi.spyOn(window, 'addEventListener');
        const theme = TestBed.inject(ThemeService);
        TestBed.tick();
        theme.choose('dark');
        TestBed.tick();
        theme.choose('light');
        TestBed.tick();

        const loads = listen.mock.calls.filter(([type]) => type === 'load');
        expect(new Set(loads.map(([, listener]) => listener)).size).toBe(1);
        expect(meta.content).toBe('');

        vi.spyOn(document, 'readyState', 'get').mockReturnValue('complete');
        document.body.style.backgroundColor = 'rgb(20, 20, 20)';
        window.dispatchEvent(new Event('load'));

        expect(meta.content).toBe('rgb(20, 20, 20)');
    });
});

describe('applyStoredTheme', () => {
    it('applies the kept choice before the app starts', () => {
        localStorage.setItem('meadowlark.theme', 'dark');

        applyStoredTheme();

        expect(root.contains('theme-dark')).toBe(true);
    });
});

describe("a theme kept under a key of the app's own", () => {
    beforeEach(() => {
        localStorage.clear();
        root.remove('theme-light', 'theme-dark');
    });

    it('is applied before the app starts and kept under that key', () => {
        localStorage.setItem('orders.theme', 'light');

        applyStoredTheme({ storageKey: 'orders.theme' });
        TestBed.configureTestingModule({ providers: [provideTheme({ storageKey: 'orders.theme' })] });
        const theme = TestBed.inject(ThemeService);
        theme.choose('dark');

        expect(theme.choice()).toBe('dark');
        expect(localStorage.getItem('orders.theme')).toBe('dark');
        expect(localStorage.getItem('meadowlark.theme')).toBeNull();
    });
});
