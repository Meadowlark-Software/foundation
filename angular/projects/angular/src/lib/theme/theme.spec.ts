import { TestBed } from '@angular/core/testing';
import { beforeEach, describe, expect, it } from 'vitest';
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
