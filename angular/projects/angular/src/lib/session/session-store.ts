import { Injectable, signal } from '@angular/core';
import type { Signal } from '@angular/core';

/**
 * Whether the person is signed in: not yet known, signed in with the name, roles and details the API gave, or signed
 * out. `details` is what the API's `ISessionDetails` says of the person, as JSON, or null when it said nothing; the app
 * reads it with `Session.details(is)`.
 */
export type SessionState =
    | { readonly state: 'unknown' }
    | { readonly state: 'signedIn'; readonly name: string | null; readonly roles: readonly string[]; readonly details?: unknown }
    | { readonly state: 'signedOut' };

/**
 * The session's state, shared by `Session` and the interceptor, which records a session the API ended, without either
 * making that a method apps could call. Not exported from the package.
 */
@Injectable({ providedIn: 'root' })
export class SessionStore {
    private readonly current = signal<SessionState>({ state: 'unknown' });

    /** Whether the person is signed in, as last learned. */
    readonly state: Signal<SessionState> = this.current.asReadonly();

    /** Counts the changes made here, so an answer asked for before one is dropped rather than undoing it. */
    changes = 0;

    /** Records a change made here, such as a sign-in or a sign-out, which an answer asked for before it cannot undo. */
    change(state: SessionState): void {
        this.changes++;
        this.current.set(state);
    }

    /** Records what the API answered, unless a change was made here since it was asked, at `changes`. */
    learn(state: SessionState, changes: number): void {
        if (changes === this.changes) {
            this.current.set(state);
        }
    }

    /** Forgets what was learned, for the next guard to ask again. */
    forget(): void {
        this.current.set({ state: 'unknown' });
    }
}
