import { TestBed } from '@angular/core/testing';
import { beforeEach, describe, expect, it } from 'vitest';
import { ThemeService, applyStoredTheme } from './theme';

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
