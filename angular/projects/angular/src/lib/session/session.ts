import { DOCUMENT, isPlatformServer } from '@angular/common';
import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import type { EnvironmentProviders, Provider, Signal } from '@angular/core';
import { Injectable, InjectionToken, PLATFORM_ID, computed, inject, provideEnvironmentInitializer, signal } from '@angular/core';
import type { UrlTree } from '@angular/router';
import { Router } from '@angular/router';
import type { Observable } from 'rxjs';
import { firstValueFrom, isObservable } from 'rxjs';
import { BrowserNavigation } from '../navigation/browser-navigation';
import { keepPlaceAfterSignIn, placeAfterSignIn, takePlaceAfterSignIn } from './sign-in-place';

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

/** Whether the person is signed in: not yet known, signed in with the name and roles the API gave, or signed out. */
export type SessionState =
    | { readonly state: 'unknown' }
    | { readonly state: 'signedIn'; readonly name: string | null; readonly roles: readonly string[] }
    | { readonly state: 'signedOut' };

/** Who is signed in, as the API's session endpoint answers. */
interface SessionAnswer {
    readonly name?: string | null;
    readonly roles?: readonly string[] | null;
}

/** A call to the app's own sign-in, made through the app's client service, as a promise or an observable. */
export type SignInCall<T> = () => Promise<T> | Observable<T>;

const SESSION_SETTINGS = new InjectionToken<SessionSettings>('Where the session endpoint and the sign-in page are');

/**
 * Tells the session, the guards and the interceptor where the session endpoint and the sign-in page are, and, unless
 * `loadOnStart` is false, asks the API who is signed in as the app starts in the browser.
 */
export function provideSession(settings: SessionSettings): (Provider | EnvironmentProviders)[] {
    return [
        { provide: SESSION_SETTINGS, useValue: settings },
        provideEnvironmentInitializer(() => {
            if (settings.loadOnStart !== false && !isPlatformServer(inject(PLATFORM_ID))) {
                // A failure leaves the state unknown, and the first guard asks again.
                inject(Session)
                    .refresh()
                    .catch(() => undefined);
            }
        }),
    ];
}

/** The person's session with the API, which a `__Host-session` cookie carries and scripts cannot read. */
@Injectable({ providedIn: 'root' })
export class Session {
    private readonly http = inject(HttpClient);
    private readonly router = inject(Router);
    private readonly settings = inject(SESSION_SETTINGS);
    private readonly navigation = inject(BrowserNavigation);
    private readonly document = inject(DOCUMENT);
    private readonly current = signal<SessionState>({ state: 'unknown' });
    private readonly finishing = signal<readonly Promise<unknown>[]>([]);

    /** Counts the changes made here, so an answer asked for before one is dropped rather than undoing it. */
    private changes = 0;
    private asking: { readonly changes: number; readonly answer: Promise<SessionState> } | null = null;
    private leaving: Promise<void> | null = null;

    /** Whether the person is signed in, as last learned. */
    readonly state: Signal<SessionState> = this.current.asReadonly();

    /** Whether `finishSignIn` is under way, for the page to show it is signing the person in. */
    readonly signingIn: Signal<boolean> = computed(() => this.finishing().length > 0);

    /**
     * Asks the API whether the person is signed in; a failure other than 401 leaves the state as it was, and rejects.
     * Calls made together share one request, and an answer to a request made before a sign-in or sign-out here is
     * dropped, so it cannot undo the change.
     */
    refresh(): Promise<SessionState> {
        if (this.asking?.changes === this.changes) {
            return this.asking.answer;
        }

        const answer = this.ask(this.changes).finally(() => {
            if (this.asking?.answer === answer) {
                this.asking = null;
            }
        });
        this.asking = { changes: this.changes, answer };
        return answer;
    }

    /**
     * The state once known: waits for a `finishSignIn` under way, and asks the API if no one has yet. The guards wait on
     * it, so a page opened while a sign-in finishes is not refused.
     */
    async known(): Promise<SessionState> {
        while (this.finishing().length > 0) {
            await Promise.allSettled(this.finishing());
        }

        return this.current().state === 'unknown' ? this.refresh() : this.current();
    }

    /**
     * Leaves the app for the API's sign-in through its provider, which comes back signed in to `next`, if that is a place
     * in this site, else home. The provider's page is another site, so this is a navigation, not a request.
     */
    signInThroughProvider(next: string | null): void {
        this.navigation.goTo(`${this.settings.url}/sign-in?returnUrl=${encodeURIComponent(placeAfterSignIn(next))}`);
    }

    /**
     * Leaves the app for the app's own sign-in at another site, such as an OAuth provider its `ISessionSignIn` or
     * `[SessionSignIn]` controller talks to: `start` asks the app's sign-in, through the app's client service, where to
     * send the browser. Keeps `next` for this tab, for `takePlaceAfterSignIn` once the browser is back. A call while one
     * is starting shares it, since a second start would replace the state the first bound to the browser. A failure of
     * `start` rejects, leaving the browser where it is.
     */
    leaveToSignIn(start: SignInCall<string>, next: string | null): Promise<void> {
        if (this.leaving !== null) {
            return this.leaving;
        }

        const leaving = (async () => {
            const address = await settle(start());
            keepPlaceAfterSignIn(this.document.defaultView, placeAfterSignIn(next));
            this.navigation.goTo(address);
        })().finally(() => {
            if (this.leaving === leaving) {
                this.leaving = null;
            }
        });
        this.leaving = leaving;
        return leaving;
    }

    /**
     * The place `leaveToSignIn` was given, taken once, for the page the browser comes back to; home when there is none,
     * it is not a place in this site, or the tab's storage is blocked.
     */
    takePlaceAfterSignIn(): string {
        return takePlaceAfterSignIn(this.document.defaultView);
    }

    /**
     * Finishes the app's own sign-in: `finish` calls it, through the app's client service, such as with the code a
     * provider sent back, and its answer is given back. Then asks the API who is signed in, for the name and roles, even
     * when `finish` fails, since a person already signed in may still be. `signingIn` is true and the guards wait until it
     * is done, and an answer the API gave before it is dropped. A failure of `finish` rejects with it.
     */
    async finishSignIn<T>(finish: SignInCall<T>): Promise<T> {
        this.changes++;
        const finished = (async () => {
            try {
                return await settle(finish());
            } finally {
                this.changes++;
                await this.refresh().catch(() => {
                    this.current.set({ state: 'unknown' });
                });
            }
        })();
        this.finishing.update((under) => [...under, finished]);
        try {
            return await finished;
        } finally {
            this.finishing.update((under) => under.filter((one) => one !== finished));
        }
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
        const answer = await firstValueFrom(this.http.post<SessionAnswer>(this.developmentUrl(), { name }));
        this.signedIn(answer.name ?? null, answer.roles ?? []);
        return this.current();
    }

    /** Records that the person has just signed in, with the roles the API gave them, as the sign-in page does once the API accepts them. */
    signedIn(name: string | null, roles: readonly string[] = []): void {
        this.change({ state: 'signedIn', name, roles });
    }

    /**
     * Whether the signed-in person has `role`, as the API last said, for showing only what they may use; false when no
     * one is. It reads the state, so a template or `computed` that calls it follows the session. The API still checks
     * every request.
     */
    hasRole(role: string): boolean {
        const known = this.current();
        return known.state === 'signedIn' && known.roles.includes(role);
    }

    /** Where `roleGuard` sends a signed-in person who lacks a route's role. */
    noAccessPage(): UrlTree {
        return this.router.parseUrl(this.settings.noAccessPath ?? '/');
    }

    /** Ends the session with the API, then goes to the sign-in page. */
    async signOut(): Promise<void> {
        await firstValueFrom(this.http.delete(this.settings.url));
        this.change({ state: 'signedOut' });
        await this.router.navigateByUrl(this.settings.signInPath);
    }

    /** Records that the session has ended, and sends the person to sign in, to come back to `place`. */
    ended(place: string): Promise<boolean> {
        this.change({ state: 'signedOut' });
        return this.router.navigateByUrl(this.signInPage(place));
    }

    /** The sign-in page, told to come back to `place` once signed in. */
    signInPage(place: string): UrlTree {
        return this.router.createUrlTree([this.settings.signInPath], { queryParams: { next: place } });
    }

    /** Whether a request went to the session endpoint itself, or to a sign-in under it. */
    isSessionRequest(url: string): boolean {
        const path = url.split(/[?#]/u, 1)[0];
        return path === this.settings.url || path?.startsWith(`${this.settings.url}/`) === true;
    }

    private async ask(changes: number): Promise<SessionState> {
        let learned: SessionState;
        try {
            const answer = await firstValueFrom(this.http.get<SessionAnswer>(this.settings.url));
            learned = { state: 'signedIn', name: answer.name ?? null, roles: answer.roles ?? [] };
        } catch (error) {
            if (!(error instanceof HttpErrorResponse && error.status === 401)) {
                throw error;
            }

            learned = { state: 'signedOut' };
        }

        // A sign-in or sign-out here since the request went out is newer than its answer.
        if (changes === this.changes) {
            this.current.set(learned);
        }

        return this.current();
    }

    private change(state: SessionState): void {
        this.changes++;
        this.current.set(state);
    }

    private developmentUrl(): string {
        return `${this.settings.url}/development`;
    }
}

function settle<T>(call: Promise<T> | Observable<T>): Promise<T> {
    return isObservable(call) ? firstValueFrom(call) : call;
}
