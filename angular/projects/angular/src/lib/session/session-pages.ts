import { DOCUMENT } from '@angular/common';
import { Injectable, inject } from '@angular/core';
import type { UrlTree } from '@angular/router';
import { Router } from '@angular/router';
import { SESSION_SETTINGS } from './session-settings';
import { SessionStore } from './session-store';
import { isUnder } from './sign-in-place';

/** The pages the guards and the interceptor send the person to, and which requests are the session's own. Internal. */
@Injectable({ providedIn: 'root' })
export class SessionPages {
    private readonly router = inject(Router);
    private readonly settings = inject(SESSION_SETTINGS);
    private readonly document = inject(DOCUMENT);
    private readonly store = inject(SessionStore);

    /** The sign-in page, returning to `place`. */
    signIn(place: string): UrlTree {
        return this.router.createUrlTree([this.settings.signInPath], { queryParams: { next: place } });
    }

    /** The page `roleGuard` sends a person without the role to. */
    noAccess(): UrlTree {
        return this.router.parseUrl(this.settings.noAccessPath ?? '/');
    }

    /** Whether a request goes to the session endpoint or under it, resolved against the page's base address. */
    isSessionRequest(url: string): boolean {
        return isUnder(url, this.settings.url, this.document.baseURI);
    }

    /** Records that the session ended and sends the person to sign in, returning to `place`. */
    ended(place: string): Promise<boolean> {
        this.store.change({ state: 'signedOut' });
        return this.router.navigateByUrl(this.signIn(place));
    }
}

/**
 * Returns the sign-in page's address, for an app's own guard.
 *
 * @remarks
 * Call it in an injection context, such as in a guard before its first `await`.
 *
 * @param place - The address to return to after signing in.
 * @returns The sign-in page's URL tree.
 */
export function signInPage(place: string): UrlTree {
    return inject(SessionPages).signIn(place);
}
