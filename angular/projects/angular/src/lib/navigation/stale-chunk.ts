import { inject } from '@angular/core';
import type { NavigationError } from '@angular/router';
import { BrowserNavigation } from './browser-navigation';
import { isOwnPlace } from './own-place';

/** What browsers say when a lazy page's file cannot be fetched: Chromium, Firefox, then Safari. */
const staleChunkMessage = /Failed to fetch dynamically imported module|error loading dynamically imported module|Importing a module script failed/;

/** The address last reloaded for this, so a file missing even after a fresh load does not reload forever. */
const reloadedKey = 'meadowlark.staleChunkReload';

/**
 * Determines whether a navigation failed because a lazy-loaded file no longer exists, as after a deploy.
 *
 * @param error - The navigation's error.
 * @returns `true` if the error is a failed dynamic import; otherwise, `false`.
 */
export function isStaleChunkError(error: unknown): boolean {
    const message = error instanceof Error ? error.message : String(error);
    return staleChunkMessage.test(message);
}

/**
 * Reloads the page when a navigation fails because a lazy-loaded file no longer exists, as after a deploy.
 *
 * @remarks
 * Pass it to the router: `provideRouter(routes, withNavigationErrorHandler(reloadOnStaleChunk))`. Each address is
 * reloaded at most once, and never one on another site. Other navigation errors are left to the router.
 *
 * @param error - The navigation error.
 */
export function reloadOnStaleChunk(error: NavigationError): void {
    // the router's address could name another host, which a full load would go to
    if (!isStaleChunkError(error.error) || !isOwnPlace(error.url)) {
        return;
    }

    const navigation = inject(BrowserNavigation);
    if (readReloaded() !== error.url && writeReloaded(error.url)) {
        navigation.goTo(error.url);
    }
}

function readReloaded(): string | null {
    try {
        return sessionStorage.getItem(reloadedKey);
    } catch {
        return null;
    }
}

/** False if storage cannot be written, so the reload is skipped to avoid a loop. */
function writeReloaded(url: string): boolean {
    try {
        sessionStorage.setItem(reloadedKey, url);
        return true;
    } catch {
        return false;
    }
}
