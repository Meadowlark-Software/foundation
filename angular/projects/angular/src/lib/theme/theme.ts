import type { Provider } from '@angular/core';
import { DOCUMENT, Injectable, InjectionToken, computed, effect, inject, signal } from '@angular/core';

/** Light or dark as the system has it, or one of them whatever the system says. */
export type ThemeChoice = 'system' | 'light' | 'dark';

/** The theme the page is drawn in. */
export type Scheme = 'light' | 'dark';

/** How the theme is kept; each is optional, and unset it is the package's. */
export interface ThemeSettings {
    /**
     * The key the choice is kept under in this browser's local storage; `meadowlark.theme` unless set. An app that kept
     * its own choice before keeps its key here, so the people who chose a theme keep it.
     */
    readonly storageKey?: string;
}

const defaultStorageKey = 'meadowlark.theme';
const systemDark = '(prefers-color-scheme: dark)';

const THEME_SETTINGS = new InjectionToken<ThemeSettings>('How the theme is kept');

/**
 * Has {@link ThemeService} keep the choice as `settings` says. Give `applyStoredTheme` the same settings, as it runs
 * before the app has any providers.
 */
export function provideTheme(settings: ThemeSettings): Provider[] {
    return [{ provide: THEME_SETTINGS, useValue: settings }];
}

/** The theme chosen in this browser; the system's until one is chosen, or when storage cannot be read. */
function storedTheme(storageKey: string): ThemeChoice {
    try {
        const chosen = localStorage.getItem(storageKey);
        return chosen === 'light' || chosen === 'dark' ? chosen : 'system';
    } catch {
        return 'system';
    }
}

function storeTheme(storageKey: string, choice: ThemeChoice): void {
    try {
        if (choice === 'system') {
            localStorage.removeItem(storageKey);
        } else {
            localStorage.setItem(storageKey, choice);
        }
    } catch {
        // storage blocked, as in some private windows: the choice lasts for the page only
    }
}

/** Puts `theme-light` or `theme-dark` on the page's root element, for the styles to set `color-scheme` from; none for the system's. */
function markTheme(document: Document, choice: ThemeChoice): void {
    const classes = document.documentElement.classList;
    classes.toggle('theme-light', choice === 'light');
    classes.toggle('theme-dark', choice === 'dark');
}

/** The system's query for a dark theme, where the browser has one; a server render and jsdom have none. */
function systemQuery(document: Document): MediaQueryList | undefined {
    const view = document.defaultView;
    return view !== null && typeof view.matchMedia === 'function' ? view.matchMedia(systemDark) : undefined;
}

/**
 * Applies the theme chosen in this browser before the app starts, so the page is not drawn first in the system's and
 * then again. Call it first thing in `main.ts`.
 */
export function applyStoredTheme(settings: ThemeSettings = {}): void {
    markTheme(document, storedTheme(settings.storageKey ?? defaultStorageKey));
}

/**
 * The page's theme: the system's light or dark until the person chooses one, kept in this browser. The styles follow
 * the `theme-light` and `theme-dark` classes on the root element; what cannot, such as a chart on a canvas, reads
 * {@link ThemeService.scheme}. A phone's browser bar is given the page's background colour through `theme-color`.
 */
@Injectable({ providedIn: 'root' })
export class ThemeService {
    private readonly document = inject(DOCUMENT);
    private readonly storageKey = inject(THEME_SETTINGS, { optional: true })?.storageKey ?? defaultStorageKey;
    private readonly query = systemQuery(this.document);
    private readonly chosen = signal<ThemeChoice>(storedTheme(this.storageKey));
    private readonly systemIsDark = signal(this.query?.matches ?? false);

    readonly choice = this.chosen.asReadonly();

    /** The theme the page is drawn in now. */
    readonly scheme = computed<Scheme>(() => {
        const choice = this.chosen();
        return choice !== 'system' ? choice : this.systemIsDark() ? 'dark' : 'light';
    });

    constructor() {
        // the service lasts as long as the page, so the listener does too
        this.query?.addEventListener('change', (event) => {
            this.systemIsDark.set(event.matches);
        });

        effect(() => {
            markTheme(this.document, this.chosen());
            this.scheme();
            this.matchBrowserBar();
        });
    }

    choose(choice: ThemeChoice): void {
        this.chosen.set(choice);
        storeTheme(this.storageKey, choice);
    }

    private matchBrowserBar(): void {
        const surface = this.document.defaultView?.getComputedStyle(this.document.body).backgroundColor;
        if (surface === undefined || surface === '') {
            return;
        }

        for (const meta of this.document.querySelectorAll<HTMLMetaElement>('meta[name="theme-color"]')) {
            meta.content = surface;
        }
    }
}
