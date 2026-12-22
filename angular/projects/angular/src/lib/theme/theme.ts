import type { Provider } from '@angular/core';
import { DOCUMENT, Injectable, InjectionToken, computed, effect, inject, signal } from '@angular/core';

/** Specifies the user's theme choice: the system's, light, or dark. */
export type ThemeChoice = 'system' | 'light' | 'dark';

/** Specifies the color scheme the page is shown in. */
export type Scheme = 'light' | 'dark';

/** Represents the settings of {@link ThemeService}. */
export interface ThemeSettings {
    /**
     * The local storage key the choice is stored under.
     *
     * @defaultValue `'meadowlark.theme'`
     */
    readonly storageKey?: string;
}

const defaultStorageKey = 'meadowlark.theme';
const systemDark = '(prefers-color-scheme: dark)';

const THEME_SETTINGS = new InjectionToken<ThemeSettings>('THEME_SETTINGS');

/**
 * Provides the settings of {@link ThemeService}.
 *
 * @remarks
 * Pass the same settings to {@link applyStoredTheme}, which cannot read the providers.
 *
 * @param settings - The theme settings.
 * @returns The providers to add to the app's configuration.
 */
export function provideTheme(settings: ThemeSettings): Provider[] {
    return [{ provide: THEME_SETTINGS, useValue: settings }];
}

/** Returns the stored choice, or `system` if there is none or storage cannot be read. */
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
        // Storage can be blocked, as in some private windows. The choice then lasts only as long as the page.
    }
}

/** Sets the class `theme-light` or `theme-dark` on the root element, or neither for `system`. */
function markTheme(document: Document, choice: ThemeChoice): void {
    const classes = document.documentElement.classList;
    classes.toggle('theme-light', choice === 'light');
    classes.toggle('theme-dark', choice === 'dark');
}

/** Returns the system's dark-theme media query, or `undefined` where there is none, as in server rendering or jsdom. */
function systemQuery(document: Document): MediaQueryList | undefined {
    const view = document.defaultView;
    return view !== null && typeof view.matchMedia === 'function' ? view.matchMedia(systemDark) : undefined;
}

/**
 * Applies the stored theme before the app starts, so the page does not first appear in the wrong theme.
 *
 * @remarks
 * Call it first in `main.ts`.
 *
 * @param settings - The theme settings, which must match those given to {@link provideTheme}.
 */
export function applyStoredTheme(settings: ThemeSettings = {}): void {
    markTheme(document, storedTheme(settings.storageKey ?? defaultStorageKey));
}

/**
 * Provides the page's theme, which follows the system's until the user chooses one. The choice is stored in the
 * browser.
 *
 * @remarks
 * Sets the class `theme-light` or `theme-dark` on the root element, or neither while the system's theme is followed,
 * and sets each `theme-color` meta element to the page's background color. In code that cannot use the classes, such as
 * a chart on a canvas, read {@link ThemeService.scheme}.
 */
@Injectable({ providedIn: 'root' })
export class ThemeService {
    private readonly document = inject(DOCUMENT);
    private readonly storageKey = inject(THEME_SETTINGS, { optional: true })?.storageKey ?? defaultStorageKey;
    private readonly query = systemQuery(this.document);
    private readonly chosen = signal<ThemeChoice>(storedTheme(this.storageKey));
    private readonly systemIsDark = signal(this.query?.matches ?? false);

    /** The user's theme choice. */
    readonly choice = this.chosen.asReadonly();

    /** The color scheme the page is shown in. */
    readonly scheme = computed<Scheme>(() => {
        const choice = this.chosen();
        return choice !== 'system' ? choice : this.systemIsDark() ? 'dark' : 'light';
    });

    constructor() {
        // The listener is never removed, because the service lasts as long as the page.
        this.query?.addEventListener('change', (event) => {
            this.systemIsDark.set(event.matches);
        });

        effect(() => {
            markTheme(this.document, this.chosen());
            this.scheme();
            this.matchBrowserBar();
        });
    }

    /**
     * Sets and stores the user's theme choice.
     *
     * @param choice - The theme choice.
     */
    choose(choice: ThemeChoice): void {
        this.chosen.set(choice);
        storeTheme(this.storageKey, choice);
    }

    /** Sets each `theme-color` to the page's background color. It is one function, so the browser adds it as a `load` listener only once. */
    private readonly matchBrowserBar = (): void => {
        const view = this.document.defaultView;
        if (view === null) {
            return;
        }

        // Reading the color before the page has loaded makes Firefox lay it out early and warn of a flash of unstyled
        // content.
        if (this.document.readyState !== 'complete') {
            view.addEventListener('load', this.matchBrowserBar, { once: true });
            return;
        }

        const surface = view.getComputedStyle(this.document.body).backgroundColor;
        if (surface === '') {
            return;
        }

        for (const meta of this.document.querySelectorAll<HTMLMetaElement>('meta[name="theme-color"]')) {
            meta.content = surface;
        }
    };
}
