import { InjectionToken } from '@angular/core';

/**
 * Where the client learns about the session, and where it sends a person to sign in. Each is optional: unset, it is
 * what the repository template and the schematics use.
 */
export interface SessionSettings {
    /**
     * The API's session endpoint, as `MapApi` or `MapSession` maps it; `/api/session` unless set. With `AddOpenIdSignIn`, its
     * `sign-in` sends the browser to the provider, and in development with no provider its `development` signs in by name.
     * An app's own sign-in, an `ISessionSignIn` or a `[SessionSignIn]` controller, answers under it too.
     */
    readonly url?: string;
    /** The app's sign-in page, given the place to come back to as `next`; `/sign-in` unless set. */
    readonly signInPath?: string;
    /**
     * Where `roleGuard` sends a signed-in person who lacks the route's role, such as `/no-access`; home unless set. The
     * API refuses their requests either way: the guard only spares them a page they cannot use.
     */
    readonly noAccessPath?: string;
    /**
     * Whether the browser asks the API who is signed in as the app starts, so a header can show their name before any
     * guard asks; true unless set. A failure leaves the state unknown, for the next guard to ask again.
     */
    readonly loadOnStart?: boolean;
}

/** The settings with every default filled in, as the session, the guards and the interceptor read them. */
export type ResolvedSessionSettings = Required<Pick<SessionSettings, 'url' | 'signInPath' | 'loadOnStart'>> & Pick<SessionSettings, 'noAccessPath'>;

/** Fills in the defaults of the settings `provideSession` is given. */
export function resolveSessionSettings(settings: SessionSettings): ResolvedSessionSettings {
    return { url: '/api/session', signInPath: '/sign-in', loadOnStart: true, ...settings };
}

export const SESSION_SETTINGS = new InjectionToken<ResolvedSessionSettings>('Where the session endpoint and the sign-in page are');
