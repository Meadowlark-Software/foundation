import { HttpErrorResponse } from '@angular/common/http';

/**
 * Specifies why a request failed.
 *
 * @remarks
 * - `unreachable`: no response (status 0), such as when the server is down or the network is lost.
 * - `signIn`: not signed in (401).
 * - `noAccess`: signed in but not allowed (403).
 * - `gone`: the resource does not exist (404).
 * - `conflict`: refused because of the resource's state (409).
 * - `rateLimited`: too many requests (429).
 * - `unavailable`: a service the API depends on did not respond (502, 503, 504).
 * - `failed`: any other failure.
 */
export type FailureReason = 'unreachable' | 'signIn' | 'noAccess' | 'gone' | 'conflict' | 'rateLimited' | 'unavailable' | 'failed';

/** Represents a failed request. */
export interface Failure {
    /** The reason the request failed. */
    readonly reason: FailureReason;
    /** The HTTP status code, or 0 if there was no response. */
    readonly status: number;
    /** The response body, if it is an object; otherwise, `null`. */
    readonly body: object | null;
    /** The number of seconds to wait before retrying, from `Retry-After` or the problem details, or `null` if not given. */
    readonly retryAfterSeconds: number | null;
}

/**
 * Returns the reason for an HTTP status code.
 *
 * @param status - The HTTP status code.
 * @returns The {@link FailureReason} for `status`.
 */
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

/**
 * Returns the failure an error represents.
 *
 * @param error - The error, usually an `HttpErrorResponse`.
 * @returns The failure. An error that is not an `HttpErrorResponse` is `unreachable`.
 */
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

/** Returns the whole seconds in a `Retry-After` value or a problem's `retryAfterSeconds`, or `null` for any other value, such as a date. */
function secondsIn(value: unknown): number | null {
    const seconds = typeof value === 'string' && /^\d+$/.test(value.trim()) ? Number(value.trim()) : value;
    return typeof seconds === 'number' && Number.isInteger(seconds) && seconds >= 0 ? seconds : null;
}

/**
 * Returns a failed request's body if a type guard accepts it, such as `bodyOf(failure, isRefusal)?.usedBy`.
 *
 * @param failure - The failure.
 * @param is - A type guard for the body's type.
 * @returns The body, or `null` if there is none or `is` rejects it.
 */
export function bodyOf<TBody extends object>(failure: Failure, is: (body: object) => body is TBody): TBody | null {
    return failure.body !== null && is(failure.body) ? failure.body : null;
}
