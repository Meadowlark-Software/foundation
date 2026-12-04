import { DOCUMENT, Injectable, inject } from '@angular/core';

/** Leaves the app for an address, or reads where the browser is, which a test cannot let the real location do. */
@Injectable({ providedIn: 'root' })
export class BrowserNavigation {
    private readonly document = inject(DOCUMENT);

    /** Loads the address afresh, leaving the app as it is. */
    goTo(url: string): void {
        this.document.location.assign(url);
    }

    /** Where in the app the browser is, path and query, such as `/orders?page=2`. */
    currentPlace(): string {
        return this.document.location.pathname + this.document.location.search;
    }
}
