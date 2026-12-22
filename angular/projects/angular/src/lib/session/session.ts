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
import { keepPlaceAfterSignIn, pathOf, placeToReturnTo, takePlaceAfterSignIn } from './sign-in-place';

export type { SessionState } from './session-store';

/** Who is signed in, as the API's session endpoint answers. */
interface SessionAnswer {
    readonly name?: string | null;
    readonly roles?: readonly string[] | null;
    readonly details?: unknown;
}

/**
 * Provides the session, its guards and its interceptor with their settings, and loads the session when the app starts
 * in the browser unless {@link SessionSettings.loadOnStart} is `false`.
 *
 * @param settings - The session settings.
 * @returns The providers to add to the app's configuration.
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

/** Provides the person's session with the API, which an HTTP-only `__Host-session` cookie carries. */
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
    /** The paths `finishSignIn` ran on, never returned to, since their query holds a used code. */
    private readonly finishedOn = new Set<string>();

    /** The session's state, as last learned. */
    readonly state: Signal<SessionState> = this.store.state;

    /** Whether {@link Session.finishSignIn} is in progress. */
    readonly signingIn: Signal<boolean> = computed(() => this.finishing().length > 0);

    /**
     * Loads the session's state from the API.
     *
     * @remarks
     * Concurrent calls share one request. An answer to a request made before a local sign-in or sign-out is dropped.
     *
     * @returns A promise of the session's state.
     * @throws The HTTP error if the request fails with a status other than 401; the state is unchanged.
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
     * Returns the session's state once it is known, waiting for any sign-in in progress and loading it if needed.
     *
     * @returns A promise of the known session state.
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
     * Navigates to the sign-in of the API's OpenID Connect provider, from `AddOpenIdSignIn`, which returns to `next`.
     *
     * @param next - The address to return to; a missing or off-site address returns home, and the sign-in page its own `next`.
     */
    signInThroughProvider(next: string | null): void {
        this.navigation.goTo(`${this.settings.url}/sign-in?returnUrl=${encodeURIComponent(placeToReturnTo(next, this.settings.signInPath))}`);
    }

    /**
     * Navigates to the app's own sign-in on another site, such as an OAuth provider, at the address `start` returns.
     *
     * @remarks
     * Stores `next` for this tab, for {@link Session.takePlaceAfterSignIn}. A call while another is in progress returns
     * the same promise and ignores its `next`; a page restored from the back-forward cache may start again.
     *
     * @param start - A call to the app's sign-in that returns the address to navigate to.
     * @param next - The address to return to after signing in; the sign-in page returns to its own `next`.
     * @returns A promise that resolves once navigation starts.
     * @throws The error `start` fails with; the browser stays on the page, and the call may be retried.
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
     * Returns and removes the address {@link Session.leaveToSignIn} stored.
     *
     * @returns The stored address, or `/` if none is stored, it is off-site or a sign-in callback, or storage is blocked.
     */
    takePlaceAfterSignIn(): string {
        return this.placeToKeep(takePlaceAfterSignIn(this.document.defaultView));
    }

    /**
     * Finishes the app's own sign-in by calling `finish`, then reloads the session, even if `finish` fails.
     *
     * @remarks
     * {@link Session.signingIn} is `true` and the guards wait until it completes. An earlier answer from the API is
     * dropped. The current page is never stored as the address to return to.
     *
     * @param finish - A call to the app's sign-in, such as with the code the provider returned.
     * @returns A promise of the result of `finish`.
     * @throws The error `finish` fails with.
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
     * Determines whether the API signs people in by name, as it does in development with no provider.
     *
     * @returns A promise of `true` if the API signs in by name; otherwise, `false`.
     * @throws The HTTP error if the request fails with a status other than 404.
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
     * Signs in by name, as the API allows in development with no provider.
     *
     * @param name - The name to sign in as.
     * @returns A promise of the new session state.
     * @throws The HTTP error if the API refuses, such as a 400 for the `name` field, for {@link serverErrorsOf}.
     */
    async signInByName(name: string): Promise<SessionState> {
        const answer = await firstValueFrom(this.http.post<SessionAnswer>(this.developmentUrl(), { name }));
        this.store.change({ state: 'signedIn', name: answer.name ?? null, roles: answer.roles ?? [], details: answer.details ?? null });
        return this.store.state();
    }

    /**
     * Returns the signed-in person's details from the API's `ISessionDetails`, such as
     * `session.details(isPersonDetails)?.personId`.
     *
     * @remarks
     * It reads the state signal, so a template or `computed` that calls it updates with the session.
     *
     * @param is - A type guard for the app's details type.
     * @returns The details, or `null` if no one is signed in, there are none, or `is` rejects them.
     */
    details<T>(is: (details: unknown) => details is T): T | null {
        const known = this.store.state();
        return known.state === 'signedIn' && is(known.details) ? known.details : null;
    }

    /**
     * Determines whether the signed-in person has a role.
     *
     * @remarks
     * It reads the state signal, so a template or `computed` that calls it updates with the session. The API still checks
     * every request.
     *
     * @param role - The role to check.
     * @returns `true` if a person is signed in with `role`; otherwise, `false`.
     */
    hasRole(role: string): boolean {
        const known = this.store.state();
        return known.state === 'signedIn' && known.roles.includes(role);
    }

    /**
     * Ends the session with the API, then navigates to the sign-in page.
     *
     * @returns A promise that resolves after the navigation.
     */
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
        const place = placeToReturnTo(next, this.settings.signInPath);
        return this.finishedOn.has(pathOf(place)) ? '/' : place;
    }

    private developmentUrl(): string {
        return `${this.settings.url}/development`;
    }
}
