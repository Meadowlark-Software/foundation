import { HttpErrorResponse } from '@angular/common/http';

/**
 * Why a request failed, named for what it means to a page rather than by its number, so every page reads a status the
 * same way and words it in its own messages:
 *
 * - `unreachable`: no answer at all (status 0), such as the server being down or the network gone
 * - `signIn`: not signed in (401)
 * - `noAccess`: signed in but not allowed (403)
 * - `gone`: what was asked about is not there (404)
 * - `conflict`: refused because of how things stand (409)
 * - `rateLimited`: asked too often (429)
 * - `unavailable`: the API is up but what it relies on did not answer in time (502, 503, 504)
 * - `failed`: anything else
 */
export type FailureReason = 'unreachable' | 'signIn' | 'noAccess' | 'gone' | 'conflict' | 'rateLimited' | 'unavailable' | 'failed';

/**
 * A failed request: why, the status it came with (0 when there was no answer), the body, if it was an object, and how
 * many seconds the API asked to be left before asking again, as a 429 or a 503 says, or null when it asked nothing.
 */
export interface Failure {
    readonly reason: FailureReason;
    readonly status: number;
    readonly body: object | null;
    readonly retryAfterSeconds: number | null;
}

/** What a status means; see {@link FailureReason}. */
export function reasonOf(status: number): FailureReason {
    switch (status) {
        case 0:
            return 'unreachable';
        case 401:
            return 'signIn';
        case 403:
            return 'noAccess';
        case 404:
            return 'gone';
        case 409:
            return 'conflict';
        case 429:
            return 'rateLimited';
        case 502:
        case 503:
        case 504:
            return 'unavailable';
        default:
            return 'failed';
    }
}

/** What an error from `HttpClient` means; anything else thrown is a failure with no answer. */
export function failureOf(error: unknown): Failure {
    if (!(error instanceof HttpErrorResponse)) {
        return { reason: 'unreachable', status: 0, body: null, retryAfterSeconds: null };
    }

    const body: unknown = error.error;
    const object = typeof body === 'object' && body !== null ? body : null;
    return {
        reason: reasonOf(error.status),
        status: error.status,
        body: object,
        retryAfterSeconds: secondsIn(error.headers.get('Retry-After')) ?? secondsIn((object as { retryAfterSeconds?: unknown } | null)?.retryAfterSeconds),
    };
}

/**
 * The whole seconds `value` gives, as `Retry-After` and the problem's `retryAfterSeconds` write them, or null for
 * anything else, such as the date form of `Retry-After`, which the API never sends.
 */
function secondsIn(value: unknown): number | null {
    const seconds = typeof value === 'string' && /^\d+$/.test(value.trim()) ? Number(value.trim()) : value;
    return typeof seconds === 'number' && Number.isInteger(seconds) && seconds >= 0 ? seconds : null;
}
