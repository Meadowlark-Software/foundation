import { DOCUMENT, isPlatformServer } from '@angular/common';
import type { HttpInterceptorFn } from '@angular/common/http';
import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import type { Provider, Signal } from '@angular/core';
import { Injectable, InjectionToken, PLATFORM_ID, inject, signal } from '@angular/core';
import type { CanActivateFn, UrlTree } from '@angular/router';
import { Router } from '@angular/router';
import { firstValueFrom, tap } from 'rxjs';
import { BrowserNavigation } from '../navigation/browser-navigation';
import { isOwnPlace } from '../navigation/own-place';

/** Where the client learns about the session, and where it sends a person to sign in. */
export interface SessionSettings {
    /**
     * The API's session endpoint, as `MapApi` or `MapSession` maps it, such as `/api/session`. With `AddOpenIdSignIn`, its
     * `sign-in` sends the browser to the provider, and in development with no provider its `development` signs in by name.
     */
    readonly url: string;
    /** The app's sign-in page, such as `/sign-in`; it is given the place to come back to as `next`. */
    readonly signInPath: string;
}

/** Whether the person is signed in: not yet known, signed in with the name the API gave, or signed out. */
export type SessionState = { readonly state: 'unknown' } | { readonly state: 'signedIn'; readonly name: string | null } | { readonly state: 'signedOut' };

const SESSION_SETTINGS = new InjectionToken<SessionSettings>('Where the session endpoint and the sign-in page are');

/** Tells the session, the guard and the interceptor where the session endpoint and the sign-in page are. */
export function provideSession(settings: SessionSettings): Provider[] {
    return [{ provide: SESSION_SETTINGS, useValue: settings }];
}

/** The person's session with the API, which a `__Host-session` cookie carries and scripts cannot read. */
@Injectable({ providedIn: 'root' })
export class Session {
    private readonly http = inject(HttpClient);
    private readonly router = inject(Router);
    private readonly settings = inject(SESSION_SETTINGS);
    private readonly navigation = inject(BrowserNavigation);
    private readonly current = signal<SessionState>({ state: 'unknown' });

    /** Whether the person is signed in, as last learned. */
    readonly state: Signal<SessionState> = this.current.asReadonly();

    /** Asks the API whether the person is signed in; a failure other than 401 leaves the state as it was, and rejects. */
    async refresh(): Promise<SessionState> {
        try {
            const answer = await firstValueFrom(this.http.get<{ readonly name?: string | null }>(this.settings.url));
            this.current.set({ state: 'signedIn', name: answer.name ?? null });
        } catch (error) {
            if (!(error instanceof HttpErrorResponse && error.status === 401)) {
                throw error;
            }

            this.current.set({ state: 'signedOut' });
        }

        return this.current();
    }

    /**
     * Leaves the app for the API's sign-in through its provider, which comes back signed in to `next`, if that is a place
     * in this site, else home. The provider's page is another site, so this is a navigation, not a request.
     */
    signInThroughProvider(next: string | null): void {
        this.navigation.goTo(`${this.settings.url}/sign-in?returnUrl=${encodeURIComponent(placeAfterSignIn(next))}`);
    }

    /**
     * Whether the API signs people in by name, as it does only in development with no provider set; anywhere else its
     * endpoint is missing. A failure other than that rejects.
     */
    async signsInByName(): Promise<boolean> {
        try {
            await firstValueFrom(this.http.get(this.developmentUrl(), { observe: 'response' }));
            return true;
        } catch (error) {
            if (error instanceof HttpErrorResponse && error.status === 404) {
                return false;
            }

            throw error;
        }
    }

    /**
     * Signs in the person named, as the API lets anyone do in development with no provider, and records the session it
     * answers with. A refusal, such as a 400 naming the `name` field, rejects with the API's answer.
     */
    async signInByName(name: string): Promise<SessionState> {
        const answer = await firstValueFrom(this.http.post<{ readonly name?: string | null }>(this.developmentUrl(), { name }));
        this.signedIn(answer.name ?? null);
        return this.current();
    }

    /** Records that the person has just signed in, as the sign-in page does once the API accepts them. */
    signedIn(name: string | null): void {
        this.current.set({ state: 'signedIn', name });
    }

    /** Ends the session with the API, then goes to the sign-in page. */
    async signOut(): Promise<void> {
        await firstValueFrom(this.http.delete(this.settings.url));
        this.current.set({ state: 'signedOut' });
        await this.router.navigateByUrl(this.settings.signInPath);
    }

    /** Records that the session has ended, and sends the person to sign in, to come back to `place`. */
    ended(place: string): Promise<boolean> {
        this.current.set({ state: 'signedOut' });
        return this.router.navigateByUrl(this.signInPage(place));
    }

    /** The sign-in page, told to come back to `place` once signed in. */
    signInPage(place: string): UrlTree {
        return this.router.createUrlTree([this.settings.signInPath], { queryParams: { next: place } });
    }

    /** Whether a request went to the session endpoint itself. */
    isSessionRequest(url: string): boolean {
        return url === this.settings.url;
    }

    private developmentUrl(): string {
        return `${this.settings.url}/development`;
    }
}

/**
 * Lets a route open only when the person is signed in, else sends them to sign in and come back. Asks the API the
 * first time; on the server it lets every route open, since a page holds no data and the browser checks again.
 */
export const signedInGuard: CanActivateFn = async (_route, state) => {
    if (isPlatformServer(inject(PLATFORM_ID))) {
        return true;
    }

    const session = inject(Session);
    const known = session.state().state === 'unknown' ? await session.refresh() : session.state();
    return known.state === 'signedIn' ? true : session.signInPage(state.url);
};

/**
 * Sends the person to sign in when the API answers 401 because their session has ended, to come back to where they
 * were. Only a request to this site counts, since only it carries the session; another site's 401 says nothing about
 * it. Add it with `provideHttpClient(withInterceptors([sessionInterceptor]))`.
 */
export const sessionInterceptor: HttpInterceptorFn = (request, next) => {
    const session = inject(Session);
    const router = inject(Router);
    const page = inject(DOCUMENT).location.href;
    return next(request).pipe(
        tap({
            error: (error: unknown) => {
                if (error instanceof HttpErrorResponse && error.status === 401 && isThisSite(request.url, page) && !session.isSessionRequest(request.url)) {
                    void session.ended(router.url);
                }
            },
        }),
    );
};

/** Whether a request goes to the site the page is on: a relative address, or an absolute one on the same origin. */
function isThisSite(url: string, page: string): boolean {
    return URL.parse(url, page)?.origin === new URL(page).origin;
}

/** Where the sign-in page goes once the person is signed in: its `next`, if that is a place in this site, else home. */
export function placeAfterSignIn(next: string | null): string {
    return next !== null && isOwnPlace(next) ? next : '/';
}
