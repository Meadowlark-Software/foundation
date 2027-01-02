import type { Provider } from '@angular/core';
import { BrowserNavigation } from '@meadowlark-software/angular';

/** Represents a browser location that records each page load, instead of leaving the test's page. */
export class FakeNavigation implements Pick<BrowserNavigation, keyof BrowserNavigation> {
    /** The addresses loaded, in order. */
    readonly visited: string[] = [];

    /** The browser's current path and query, which a page load does not change. */
    place: string;

    /**
     * Initializes a new instance of the {@link FakeNavigation} class.
     *
     * @param place - The browser's current path and query.
     */
    constructor(place: string) {
        this.place = place;
    }

    goTo(url: string): void {
        this.visited.push(url);
    }

    currentPlace(): string {
        return this.place;
    }
}

/**
 * Provides a {@link FakeNavigation} as the app's `BrowserNavigation`.
 *
 * @param place - The browser's current path and query. The default is `/`.
 * @returns The providers to add to the test module.
 */
export function provideFakeNavigation(place = '/'): Provider[] {
    const navigation = new FakeNavigation(place);
    return [
        { provide: FakeNavigation, useValue: navigation },
        { provide: BrowserNavigation, useValue: navigation },
    ];
}
