import { isPlatformServer } from '@angular/common';
import { PLATFORM_ID, inject } from '@angular/core';
import type { CanActivateFn, UrlTree } from '@angular/router';
import { Session } from './session';
import { SessionPages } from './session-pages';
import { SESSION_SETTINGS } from './session-settings';
import type { SessionState } from './session-store';

type SignedIn = Extract<SessionState, { readonly state: 'signedIn' }>;

/**
 * Allows a route only for a signed-in person, and sends anyone else to the sign-in page, to return afterward.
 *
 * @remarks
 * Asks the API on first use and waits for a sign-in in progress. On the server it allows every route; the browser
 * checks again. When the API cannot say who is signed in, it does as {@link SessionSettings.whenUnavailable} says.
 */
export const signedInGuard: CanActivateFn = sessionGuard(() => true);

/**
 * Creates a guard that allows a route only for a signed-in person with at least one of the given roles, such as
 * `canActivate: [roleGuard('admin')]`.
 *
 * @remarks
 * Behaves as {@link signedInGuard} does, and sends a signed-in person without a role to
 * {@link SessionSettings.noAccessPath}. The API still checks every request.
 *
 * @param roles - The roles that may open the route.
 * @returns The guard.
 * @throws `Error` if `roles` is empty.
 */
export function roleGuard(...roles: readonly string[]): CanActivateFn {
    if (roles.length === 0) {
        throw new Error('roleGuard needs at least one role, or it would open the route to no one.');
    }

    return sessionGuard((known, pages) => (roles.some((role) => known.roles.includes(role)) ? true : pages.noAccess()));
}

/** A guard that opens every route on the server, sends anyone not signed in to sign in, and asks `allow` about the rest. */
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
