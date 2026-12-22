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

/** Provides the session's state, shared by `Session` and the interceptor. Internal. */
@Injectable({ providedIn: 'root' })
export class SessionStore {
    private readonly current = signal<SessionState>({ state: 'unknown' });

    /** The last known state of the session. */
    readonly state: Signal<SessionState> = this.current.asReadonly();

    /** The number of local changes, used to ignore an API response older than the last change. */
    changes = 0;

    /** Records a local change, such as a sign-in or sign-out. */
    change(state: SessionState): void {
        this.changes++;
        this.current.set(state);
    }

    /** Records the state from the API, unless a local change was made after `changes` was read. */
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
