import { inject } from '@angular/core';
import type { NavigationError } from '@angular/router';
import { BrowserNavigation } from './browser-navigation';
import { isOwnPlace } from './own-place';

/** What browsers say when a lazy page's file cannot be fetched: Chromium, Firefox, then Safari. */
const staleChunkMessage =
    /Failed to fetch dynamically imported module|error loading dynamically imported module|Importing a module script failed/;

/** The address last reloaded for this, so a file missing even after a fresh load does not reload forever. */
const reloadedKey = 'meadowlark.staleChunkReload';

/** Whether a navigation failed because the page's file is gone, as happens to a tab left open across a deploy. */
export function isStaleChunkError(error: unknown): boolean {
    const message = error instanceof Error ? error.message : String(error);
    return staleChunkMessage.test(message);
}

/**
 * Loads the address afresh when its page's file is gone: each deploy renames the files, so a tab opened before it asks
 * for names the server no longer has. Any other navigation error is left to the router. Pass it to the router:
 * `provideRouter(routes, withNavigationErrorHandler(reloadOnStaleChunk))`.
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

/** False when storage cannot be written: then nothing guards against a loop, so the reload is skipped. */
function writeReloaded(url: string): boolean {
    try {
        sessionStorage.setItem(reloadedKey, url);
        return true;
    } catch {
        return false;
    }
}
