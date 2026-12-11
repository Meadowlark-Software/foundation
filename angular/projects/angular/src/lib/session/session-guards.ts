import { isPlatformServer } from '@angular/common';
import { PLATFORM_ID, inject } from '@angular/core';
import type { CanActivateFn, UrlTree } from '@angular/router';
import { Session } from './session';
import { SessionPages } from './session-pages';
import { SESSION_SETTINGS } from './session-settings';
import type { SessionState } from './session-store';

type SignedIn = Extract<SessionState, { readonly state: 'signedIn' }>;

/**
 * Lets a route open only when the person is signed in, else sends them to sign in and come back. Asks the API the
 * first time, and waits for a sign-in that is finishing; on the server it lets every route open, since a page holds no
 * data and the browser checks again.
 */
export const signedInGuard: CanActivateFn = sessionGuard(() => true);

/**
 * Lets a route open only for a signed-in person with at least one of `roles`, such as
 * `canActivate: [roleGuard('admin')]`. Anyone not signed in is sent to sign in and come back, as `signedInGuard` does,
 * and anyone else to `noAccessPath`, or home. On the server it lets every route open, as `signedInGuard` does.
 */
export function roleGuard(...roles: readonly string[]): CanActivateFn {
    if (roles.length === 0) {
        throw new Error('roleGuard needs at least one role, or it would open the route to no one.');
    }

    return sessionGuard((known, pages) => (roles.some((role) => known.roles.includes(role)) ? true : pages.noAccess()));
}

/**
 * Opens every route on the server, sends anyone not signed in to sign in and come back, and asks `allow` about the rest;
 * when the API cannot say who is signed in, does as the settings' `whenUnavailable` says.
 */
function sessionGuard(allow: (known: SignedIn, pages: SessionPages) => true | UrlTree): CanActivateFn {
    return async (_route, state) => {
        if (isPlatformServer(inject(PLATFORM_ID))) {
            return true;
        }

        // Before the first await: inject works only while the guard is being called.
        const session = inject(Session);
        const pages = inject(SessionPages);
        const whenUnavailable = inject(SESSION_SETTINGS).whenUnavailable;
        let known: SessionState;
        try {
            known = await session.known();
        } catch (error: unknown) {
            if (whenUnavailable === 'fail') {
                throw error;
            }

            return whenUnavailable === 'open' ? true : pages.signIn(state.url);
        }

        return known.state === 'signedIn' ? allow(known, pages) : pages.signIn(state.url);
    };
}
