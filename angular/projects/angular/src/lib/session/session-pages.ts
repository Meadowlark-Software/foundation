import { DOCUMENT } from '@angular/common';
import { Injectable, inject } from '@angular/core';
import type { UrlTree } from '@angular/router';
import { Router } from '@angular/router';
import { SESSION_SETTINGS } from './session-settings';
import { SessionStore } from './session-store';
import { isUnder, placeToReturnTo } from './sign-in-place';

/** Provides the pages the guards and the interceptor send the user to, and identifies the session's own requests. Internal. */
@Injectable({ providedIn: 'root' })
export class SessionPages {
    private readonly router = inject(Router);
    private readonly settings = inject(SESSION_SETTINGS);
    private readonly document = inject(DOCUMENT);
    private readonly store = inject(SessionStore);

    /** Returns the address of the sign-in page, which returns to `place` or, if that is the sign-in page, to that page's own `next`. */
    signIn(place: string): UrlTree {
        return this.router.createUrlTree([this.settings.signInPath], { queryParams: { next: placeToReturnTo(place, this.settings.signInPath) } });
    }

    /** Returns the address `roleGuard` sends a user without the role to. */
    noAccess(): UrlTree {
        return this.router.parseUrl(this.settings.noAccessPath ?? '/');
    }

    /** Determines whether a request goes to the session endpoint or under it, resolved against the page's base address. */
    isSessionRequest(url: string): boolean {
        return isUnder(url, this.settings.url, this.document.baseURI);
    }

    /** Records that the session ended and navigates to the sign-in page, which returns to `place`. */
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
 * @param place - The path on this site to return to after signing in. The sign-in page's own path returns to its `next`.
 * @returns The sign-in page's URL tree.
 */
export function signInPage(place: string): UrlTree {
    return inject(SessionPages).signIn(place);
}
