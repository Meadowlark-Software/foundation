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
     * The path {@link roleGuard} sends a signed-in user without any of the route's roles to, such as `/no-access`.
     *
     * @defaultValue `'/'`
     */
    readonly noAccessPath?: string;
    /**
     * Whether the browser loads the session when the app starts.
     *
     * @remarks
     * If loading fails, the state stays unknown, and the next guard tries again.
     *
     * @defaultValue `true`
     */
    readonly loadOnStart?: boolean;
    /**
     * What the guards do when the session cannot be loaded, such as on a 503 or no response.
     *
     * @remarks
     * `open` allows the route, whose page then shows its own failures, `signIn` sends the user to the sign-in page, and
     * `fail` fails the navigation, which leaves the page blank when it is the app's first.
     *
     * @defaultValue `'open'`
     */
    readonly whenUnavailable?: SessionUnavailable;
}

/** Specifies what the guards do when the session cannot be loaded; see {@link SessionSettings.whenUnavailable}. */
export type SessionUnavailable = 'fail' | 'signIn' | 'open';

/** Represents the settings with their defaults applied. */
export type ResolvedSessionSettings = Required<Pick<SessionSettings, 'url' | 'signInPath' | 'loadOnStart' | 'whenUnavailable'>> &
    Pick<SessionSettings, 'noAccessPath'>;

/** Returns the settings with their defaults applied. */
export function resolveSessionSettings(settings: SessionSettings): ResolvedSessionSettings {
    return { url: '/api/session', signInPath: '/sign-in', loadOnStart: true, whenUnavailable: 'open', ...settings };
}

export const SESSION_SETTINGS = new InjectionToken<ResolvedSessionSettings>('SESSION_SETTINGS');
