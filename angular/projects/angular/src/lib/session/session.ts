import { DOCUMENT, isPlatformServer } from '@angular/common';
import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import type { EnvironmentProviders, Provider, Signal } from '@angular/core';
import { Injectable, PLATFORM_ID, computed, inject, provideEnvironmentInitializer, signal } from '@angular/core';
import { Router } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { BrowserNavigation } from '../navigation/browser-navigation';
import type { SessionSettings } from './session-settings';
import { SESSION_SETTINGS, resolveSessionSettings } from './session-settings';
import type { SignInCall } from './sign-in-call';
import { settle } from './sign-in-call';
import type { SessionState } from './session-store';
import { SessionStore } from './session-store';
import { keepPlaceAfterSignIn, pathOf, placeAfterSignIn, takePlaceAfterSignIn } from './sign-in-place';

export type { SessionState } from './session-store';

/** Who is signed in, as the API's session endpoint answers. */
interface SessionAnswer {
    readonly name?: string | null;
    readonly roles?: readonly string[] | null;
    readonly details?: unknown;
}

/**
 * Tells the session, the guards and the interceptor where the session endpoint and the sign-in page are, `/api/session`
 * and `/sign-in` unless set, and, unless `loadOnStart` is false, asks the API who is signed in as the app starts in the
 * browser.
 */
export function provideSession(settings: SessionSettings = {}): (Provider | EnvironmentProviders)[] {
    const resolved = resolveSessionSettings(settings);
    return [
        { provide: SESSION_SETTINGS, useValue: resolved },
        provideEnvironmentInitializer(() => {
            if (resolved.loadOnStart && !isPlatformServer(inject(PLATFORM_ID))) {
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
    private readonly store = inject(SessionStore);
    private readonly finishing = signal<readonly Promise<unknown>[]>([]);

    private asking: { readonly changes: number; readonly answer: Promise<SessionState> } | null = null;
    private leaving: Promise<void> | null = null;
    /** The paths `finishSignIn` has run on, never to come back to, since their query holds a code already used. */
    private readonly finishedOn = new Set<string>();

    /** Whether the person is signed in, as last learned. */
    readonly state: Signal<SessionState> = this.store.state;

    /** Whether `finishSignIn` is under way, for the page to show it is signing the person in. */
    readonly signingIn: Signal<boolean> = computed(() => this.finishing().length > 0);

    /**
     * Asks the API whether the person is signed in; a failure other than 401 leaves the state as it was, and rejects.
     * Calls made together share one request, and an answer to a request made before a sign-in or sign-out here is
     * dropped, so it cannot undo the change.
     */
    refresh(): Promise<SessionState> {
        const changes = this.store.changes;
        if (this.asking?.changes === changes) {
            return this.asking.answer;
        }

        const answer = this.ask(changes).finally(() => {
            if (this.asking?.answer === answer) {
                this.asking = null;
            }
        });
        this.asking = { changes, answer };
        return answer;
    }

    /**
     * The state once known: waits for a `finishSignIn` under way, and asks the API if no one has yet. The guards wait on
     * it, so a page opened while a sign-in finishes is not refused.
     */
    async known(): Promise<SessionState> {
        for (;;) {
            while (this.finishing().length > 0) {
                await Promise.allSettled(this.finishing());
            }

            const now = this.store.state();
            if (now.state !== 'unknown') {
                return now;
            }

            // An answer dropped for a sign-in that began meanwhile leaves the state unknown: wait for that, and look again.
            await this.refresh();
        }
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
     * is starting or has left shares it, and its `next` is ignored, since a second start would replace the state the
     * first bound to the browser; the page coming back from the bfcache may start again. A failure of `start` rejects,
     * leaving the browser where it is, and may be tried again. A place `finishSignIn` ran on is never kept.
     */
    leaveToSignIn(start: SignInCall<string>, next: string | null): Promise<void> {
        if (this.leaving !== null) {
            return this.leaving;
        }

        const window = this.document.defaultView;
        const leaving = (async () => {
            const address = await settle(start);
            keepPlaceAfterSignIn(window, this.placeToKeep(next));
            // Left set while the page unloads, so a second click starts nothing; a page the back button brings back may.
            const back = (): void => {
                if (this.leaving === leaving) {
                    this.leaving = null;
                }
            };
            window?.addEventListener('pageshow', back, { once: true });
            this.navigation.goTo(address);
        })().catch((error: unknown) => {
            this.leaving = null;
            throw error;
        });
        this.leaving = leaving;
        return leaving;
    }

    /**
     * The place `leaveToSignIn` was given, taken once, for the page the browser comes back to; home when there is none,
     * it is not a place in this site, it is one `finishSignIn` ran on, or the tab's storage is blocked.
     */
    takePlaceAfterSignIn(): string {
        return this.placeToKeep(takePlaceAfterSignIn(this.document.defaultView));
    }

    /**
     * Finishes the app's own sign-in: `finish` calls it, through the app's client service, such as with the code a
     * provider sent back, and its answer is given back. Then asks the API who is signed in, for the name and roles, even
     * when `finish` fails, since a person already signed in may still be. `signingIn` is true and the guards wait until it
     * is done, and an answer the API gave before it is dropped. A failure of `finish` rejects with it. The place it runs
     * on, such as the callback with the provider's code, is never one `leaveToSignIn` keeps to come back to.
     */
    async finishSignIn<T>(finish: SignInCall<T>): Promise<T> {
        this.finishedOn.add(pathOf(this.navigation.currentPlace()));
        this.store.changes++;
        const finished = (async () => {
            try {
                return await settle(finish);
            } finally {
                this.store.changes++;
                await this.refresh().catch(() => {
                    this.store.forget();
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
        this.signedIn(answer.name ?? null, answer.roles ?? [], answer.details ?? null);
        return this.store.state();
    }

    /**
     * Records that the person has just signed in, with the roles and details the API gave them, as the sign-in page does
     * once the API accepts them.
     */
    signedIn(name: string | null, roles: readonly string[] = [], details: unknown = null): void {
        this.store.change({ state: 'signedIn', name, roles, details });
    }

    /**
     * What the API's `ISessionDetails` says of the signed-in person, as the app's own type once `is` accepts it, such as
     * `session.details(isPersonDetails)?.personId`; null when no one is signed in, it said nothing, or `is` refuses what
     * it said. It reads the state, so a template or `computed` that calls it follows the session.
     */
    details<T>(is: (details: unknown) => details is T): T | null {
        const known = this.store.state();
        return known.state === 'signedIn' && is(known.details) ? known.details : null;
    }

    /**
     * Whether the signed-in person has `role`, as the API last said, for showing only what they may use; false when no
     * one is. It reads the state, so a template or `computed` that calls it follows the session. The API still checks
     * every request.
     */
    hasRole(role: string): boolean {
        const known = this.store.state();
        return known.state === 'signedIn' && known.roles.includes(role);
    }

    /** Ends the session with the API, then goes to the sign-in page. */
    async signOut(): Promise<void> {
        await firstValueFrom(this.http.delete(this.settings.url));
        this.store.change({ state: 'signedOut' });
        await this.router.navigateByUrl(this.settings.signInPath);
    }

    private async ask(changes: number): Promise<SessionState> {
        let learned: SessionState;
        try {
            const answer = await firstValueFrom(this.http.get<SessionAnswer>(this.settings.url));
            learned = { state: 'signedIn', name: answer.name ?? null, roles: answer.roles ?? [], details: answer.details ?? null };
        } catch (error) {
            if (!(error instanceof HttpErrorResponse && error.status === 401)) {
                throw error;
            }

            learned = { state: 'signedOut' };
        }

        // A sign-in or sign-out here since the request went out is newer than its answer.
        this.store.learn(learned, changes);
        return this.store.state();
    }

    private placeToKeep(next: string | null): string {
        const place = placeAfterSignIn(next);
        return this.finishedOn.has(pathOf(place)) ? '/' : place;
    }

    private developmentUrl(): string {
        return `${this.settings.url}/development`;
    }
}
