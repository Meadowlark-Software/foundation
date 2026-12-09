import { InjectionToken } from '@angular/core';

/** Where the client learns about the session, and where it sends a person to sign in. */
export interface SessionSettings {
    /**
     * The API's session endpoint, as `MapApi` or `MapSession` maps it, such as `/api/session`. With `AddOpenIdSignIn`, its
     * `sign-in` sends the browser to the provider, and in development with no provider its `development` signs in by name.
     * An app's own sign-in, an `ISessionSignIn` or a `[SessionSignIn]` controller, answers under it too.
     */
    readonly url: string;
    /** The app's sign-in page, such as `/sign-in`; it is given the place to come back to as `next`. */
    readonly signInPath: string;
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

export const SESSION_SETTINGS = new InjectionToken<SessionSettings>('Where the session endpoint and the sign-in page are');
