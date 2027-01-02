import type { EnvironmentProviders, Provider } from '@angular/core';
import type { SessionSettings, SessionState } from '@meadowlark-software/angular';
import { ɵprovideKnownSession } from '@meadowlark-software/angular';

/** Represents the user that a test signs in. */
export interface FakeUser {
    /** The user's name. The default is `null`, as for a user whose provider gives none. */
    readonly name?: string | null;
    /** The user's roles. The default is none. */
    readonly roles?: readonly string[];
    /** The details that the API's `ISessionDetails` returns. The default is `null`. */
    readonly details?: unknown;
}

/**
 * Provides the app's `Session` with a known state, so a test makes no session request to get one.
 *
 * @remarks
 * Only the state is fake. The guards, the interceptor, `hasRole`, and `details` read it as they do in the app, and a call
 * such as `signOut` still sends its request.
 *
 * @param user - The signed-in user, or `'signedOut'`.
 * @param settings - The session settings, if the app does not use the defaults.
 * @returns The providers to add to the test module, in place of those of `provideSession`.
 */
export function provideFakeSession(user: FakeUser | 'signedOut', settings: Omit<SessionSettings, 'loadOnStart'> = {}): (Provider | EnvironmentProviders)[] {
    const state: SessionState =
        user === 'signedOut' ? { state: 'signedOut' } : { state: 'signedIn', name: user.name ?? null, roles: user.roles ?? [], details: user.details ?? null };
    return ɵprovideKnownSession(state, settings);
}
