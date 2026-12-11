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
    /**
     * What the guards do when the API cannot say who is signed in, such as a 503 while its database is down, or no answer
     * at all: `fail`, unless set, fails the navigation, as the router does with any guard that throws; `signIn` sends the
     * person to sign in and come back, as when no one is signed in; `open` lets the route open, for its page to show its
     * own requests failing. The API still refuses whatever the person may not do.
     */
    readonly whenUnavailable?: SessionUnavailable;
}

/** What the guards do when the API cannot say who is signed in; see {@link SessionSettings.whenUnavailable}. */
export type SessionUnavailable = 'fail' | 'signIn' | 'open';

/** The settings with every default filled in, as the session, the guards and the interceptor read them. */
export type ResolvedSessionSettings = Required<Pick<SessionSettings, 'url' | 'signInPath' | 'loadOnStart' | 'whenUnavailable'>> &
    Pick<SessionSettings, 'noAccessPath'>;

/** Fills in the defaults of the settings `provideSession` is given. */
export function resolveSessionSettings(settings: SessionSettings): ResolvedSessionSettings {
    return { url: '/api/session', signInPath: '/sign-in', loadOnStart: true, whenUnavailable: 'fail', ...settings };
}

export const SESSION_SETTINGS = new InjectionToken<ResolvedSessionSettings>('Where the session endpoint and the sign-in page are');
