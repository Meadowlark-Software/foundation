import { DOCUMENT, Injectable, inject } from '@angular/core';

/** Provides access to the browser's location, so a test can replace it. */
@Injectable({ providedIn: 'root' })
export class BrowserNavigation {
    private readonly document = inject(DOCUMENT);

    /**
     * Loads an address in a full page load.
     *
     * @param url - The address to load.
     */
    goTo(url: string): void {
        this.document.location.assign(url);
    }

    /**
     * Returns the browser's current path and query.
     *
     * @returns The path and query, such as `/orders?page=2`.
     */
    currentPlace(): string {
        return this.document.location.pathname + this.document.location.search;
    }
}
