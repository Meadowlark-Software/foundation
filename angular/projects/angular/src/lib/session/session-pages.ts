import { DOCUMENT } from '@angular/common';
import { Injectable, inject } from '@angular/core';
import type { UrlTree } from '@angular/router';
import { Router } from '@angular/router';
import { SESSION_SETTINGS } from './session-settings';
import { SessionStore } from './session-store';
import { isUnder } from './sign-in-place';

/** Where the guards and the interceptor send the person, and which requests are the session's own. Not exported from the package. */
@Injectable({ providedIn: 'root' })
export class SessionPages {
    private readonly router = inject(Router);
    private readonly settings = inject(SESSION_SETTINGS);
    private readonly document = inject(DOCUMENT);
    private readonly store = inject(SessionStore);

    /** The sign-in page, told to come back to `place` once signed in. */
    signIn(place: string): UrlTree {
        return this.router.createUrlTree([this.settings.signInPath], { queryParams: { next: place } });
    }

    /** Where `roleGuard` sends a signed-in person who lacks a route's role. */
    noAccess(): UrlTree {
        return this.router.parseUrl(this.settings.noAccessPath ?? '/');
    }

    /**
     * Whether a request went to the session endpoint itself, or to a sign-in under it, both resolved against the page's
     * base address, so a relative `api/session/callback` and an absolute address count as `/api/session`'s.
     */
    isSessionRequest(url: string): boolean {
        return isUnder(url, this.settings.url, this.document.baseURI);
    }

    /** Records that the session has ended, and sends the person to sign in, to come back to `place`. */
    ended(place: string): Promise<boolean> {
        this.store.change({ state: 'signedOut' });
        return this.router.navigateByUrl(this.signIn(place));
    }
}

/**
 * The app's sign-in page, told to come back to `place` once signed in, for a guard of the app's own, such as one that
 * wraps `signedInGuard`. Call it where `inject` works, as a guard does before it first waits.
 */
export function signInPage(place: string): UrlTree {
    return inject(SessionPages).signIn(place);
}
