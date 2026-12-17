import { InjectionToken } from '@angular/core';

/** Represents the settings of {@link provideSession}. The defaults match the repository template. */
export interface SessionSettings {
    /**
     * The address of the API's session endpoint, which `MapApi` or `MapSession` maps.
     *
     * @defaultValue `'/api/session'`
     */
    readonly url?: string;
    /**
     * The path of the app's sign-in page, which receives the address to return to as `next`.
     *
     * @defaultValue `'/sign-in'`
     */
    readonly signInPath?: string;
    /**
     * The path {@link roleGuard} sends a signed-in person without the route's role to, such as `/no-access`.
     *
     * @defaultValue `'/'`
     */
    readonly noAccessPath?: string;
    /**
     * Whether the browser loads the session when the app starts.
     *
     * @remarks
     * A failure leaves the state unknown, and the next guard asks again.
     *
     * @defaultValue `true`
     */
    readonly loadOnStart?: boolean;
    /**
     * What the guards do when the API cannot say who is signed in, such as on a 503 or no response.
     *
     * @remarks
     * `fail` fails the navigation; `signIn` sends the person to sign in, as when no one is signed in; `open` allows the
     * route, for its page to show its own failures.
     *
     * @defaultValue `'fail'`
     */
    readonly whenUnavailable?: SessionUnavailable;
}

/** Specifies what the guards do when the API cannot say who is signed in; see {@link SessionSettings.whenUnavailable}. */
export type SessionUnavailable = 'fail' | 'signIn' | 'open';

/** The settings with every default filled in. */
export type ResolvedSessionSettings = Required<Pick<SessionSettings, 'url' | 'signInPath' | 'loadOnStart' | 'whenUnavailable'>> &
    Pick<SessionSettings, 'noAccessPath'>;

/** Fills in the settings' defaults. */
export function resolveSessionSettings(settings: SessionSettings): ResolvedSessionSettings {
    return { url: '/api/session', signInPath: '/sign-in', loadOnStart: true, whenUnavailable: 'fail', ...settings };
}

export const SESSION_SETTINGS = new InjectionToken<ResolvedSessionSettings>('Where the session endpoint and the sign-in page are');
