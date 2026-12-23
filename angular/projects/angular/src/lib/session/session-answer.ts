import type { SessionState } from './session-store';

/** Represents the response of the API's session endpoint. */
export interface SessionAnswer {
    readonly name?: string | null;
    readonly roles?: readonly string[] | null;
    readonly details?: unknown;
}

/** Returns the state of a user the API says is signed in. */
export function signedInAs(answer: SessionAnswer): SessionState {
    return { state: 'signedIn', name: answer.name ?? null, roles: answer.roles ?? [], details: answer.details ?? null };
}
