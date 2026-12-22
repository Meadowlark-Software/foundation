import { inject } from '@angular/core';
import type { NavigationError } from '@angular/router';
import { BrowserNavigation } from './browser-navigation';
import { isOwnPlace } from './own-place';
import { readStored, writeStored } from '../storage/stored';

/** Matches the error message when a lazy-loaded file cannot be fetched, in Chromium, Firefox, and Safari. */
const staleChunkMessage = /Failed to fetch dynamically imported module|error loading dynamically imported module|Importing a module script failed/;

/** The session storage key of the last address reloaded, which prevents a reload loop when a file is still missing. */
const reloadedKey = 'meadowlark.staleChunkReload';

/**
 * Determines whether a navigation failed because a lazy-loaded file no longer exists, such as after a deploy.
 *
 * @param error - The navigation's error.
 * @returns `true` if the error is a failed dynamic import; otherwise, `false`.
 */
export function isStaleChunkError(error: unknown): boolean {
    const message = error instanceof Error ? error.message : String(error);
    return staleChunkMessage.test(message);
}

/**
 * Reloads the page when a navigation fails because a lazy-loaded file no longer exists, such as after a deploy.
 *
 * @remarks
 * Pass it to the router: `provideRouter(routes, withNavigationErrorHandler(reloadOnStaleChunk))`. The same address
 * is not reloaded twice in a row, and an address on another site is never loaded. The router handles other navigation
 * errors.
 *
 * @param error - The navigation error.
 */
export function reloadOnStaleChunk(error: NavigationError): void {
    // The router's address could name another host, which a full load would open.
    if (!isStaleChunkError(error.error) || !isOwnPlace(error.url)) {
        return;
    }

    const navigation = inject(BrowserNavigation);
    if (readReloaded() !== error.url && writeReloaded(error.url)) {
        navigation.goTo(error.url);
    }
}

function readReloaded(): string | null {
    return readStored(() => sessionStorage, reloadedKey);
}

/** Returns `false` if storage cannot be written; the reload is then skipped to avoid a loop. */
function writeReloaded(url: string): boolean {
    return writeStored(() => sessionStorage, reloadedKey, url);
}
