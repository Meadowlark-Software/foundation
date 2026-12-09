import { isPlatformServer } from '@angular/common';
import { PLATFORM_ID, inject } from '@angular/core';
import type { CanActivateFn } from '@angular/router';
import { Session } from './session';

/**
 * Lets a route open only when the person is signed in, else sends them to sign in and come back. Asks the API the
 * first time, and waits for a sign-in that is finishing; on the server it lets every route open, since a page holds no
 * data and the browser checks again.
 */
export const signedInGuard: CanActivateFn = async (_route, state) => {
    if (isPlatformServer(inject(PLATFORM_ID))) {
        return true;
    }

    const session = inject(Session);
    const known = await session.known();
    return known.state === 'signedIn' ? true : session.signInPage(state.url);
};

/**
 * Lets a route open only for a signed-in person with at least one of `roles`, such as
 * `canActivate: [roleGuard('admin')]`. Anyone not signed in is sent to sign in and come back, as `signedInGuard` does,
 * and anyone else to `noAccessPath`, or home. On the server it lets every route open, as `signedInGuard` does.
 */
export function roleGuard(...roles: readonly string[]): CanActivateFn {
    if (roles.length === 0) {
        throw new Error('roleGuard needs at least one role, or it would open the route to no one.');
    }

    return async (_route, state) => {
        if (isPlatformServer(inject(PLATFORM_ID))) {
            return true;
        }

        const session = inject(Session);
        const known = await session.known();
        if (known.state !== 'signedIn') {
            return session.signInPage(state.url);
        }

        return roles.some((role) => known.roles.includes(role)) ? true : session.noAccessPage();
    };
}
