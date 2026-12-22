import { isPlatformServer } from '@angular/common';
import { PLATFORM_ID, inject } from '@angular/core';
import type { CanActivateFn, UrlTree } from '@angular/router';
import { Session } from './session';
import { SessionPages } from './session-pages';
import { SESSION_SETTINGS } from './session-settings';
import type { SessionState } from './session-store';

type SignedIn = Extract<SessionState, { readonly state: 'signedIn' }>;

/**
 * Allows a route only for a signed-in user, and sends anyone else to the sign-in page, which returns to the route.
 *
 * @remarks
 * Loads the session from the API if it is unknown, and waits for a sign-in in progress. During server rendering, it
 * allows every route, and the browser checks again. {@link SessionSettings.whenUnavailable} specifies what it does when
 * the session cannot be loaded.
 */
export const signedInGuard: CanActivateFn = sessionGuard(() => true);

/**
 * Creates a guard that allows a route only for a signed-in user with at least one of the given roles, such as
 * `canActivate: [roleGuard('admin')]`.
 *
 * @remarks
 * Behaves like {@link signedInGuard}, and sends a signed-in user without any of the roles to
 * {@link SessionSettings.noAccessPath}. The guard does not protect the API, which must check every request.
 *
 * @param roles - The roles that allow the route.
 * @returns The guard.
 * @throws `Error` if `roles` is empty.
 */
export function roleGuard(...roles: readonly string[]): CanActivateFn {
    if (roles.length === 0) {
        throw new Error('roleGuard requires at least one role.');
    }

    return sessionGuard((known, pages) => (roles.some((role) => known.roles.includes(role)) ? true : pages.noAccess()));
}

/** Creates a guard that allows every route on the server, sends a user who is not signed in to sign in, and otherwise returns the result of `allow`. */
function sessionGuard(allow: (known: SignedIn, pages: SessionPages) => true | UrlTree): CanActivateFn {
    return async (_route, state) => {
        if (isPlatformServer(inject(PLATFORM_ID))) {
            return true;
        }

        // These come before the first await because inject works only in the synchronous part of the guard.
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
