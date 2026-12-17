import { Injectable, signal } from '@angular/core';
import type { Signal } from '@angular/core';

/**
 * Represents the session's state: unknown, signed in, or signed out.
 *
 * @remarks
 * When signed in, `details` holds the JSON from the API's `ISessionDetails`, or `null`; read it with
 * {@link Session.details}.
 */
export type SessionState =
    | { readonly state: 'unknown' }
    | { readonly state: 'signedIn'; readonly name: string | null; readonly roles: readonly string[]; readonly details: unknown }
    | { readonly state: 'signedOut' };

/** The session's state, shared by `Session` and the interceptor. Internal. */
@Injectable({ providedIn: 'root' })
export class SessionStore {
    private readonly current = signal<SessionState>({ state: 'unknown' });

    /** The session's state, as last learned. */
    readonly state: Signal<SessionState> = this.current.asReadonly();

    /** The number of local changes, so an older answer from the API is dropped. */
    changes = 0;

    /** Records a local change, such as a sign-in or sign-out. */
    change(state: SessionState): void {
        this.changes++;
        this.current.set(state);
    }

    /** Records the API's answer, unless a local change was made since `changes`. */
    learn(state: SessionState, changes: number): void {
        if (changes === this.changes) {
            this.current.set(state);
        }
    }

    /** Resets the state to unknown. */
    forget(): void {
        this.current.set({ state: 'unknown' });
    }
}
