import type { Failure } from './failure';

/** Represents the problem details of a failed request. */
export interface Problem {
    /** The HTTP status code. */
    readonly status: number;
    /** The code of an expected failure, such as `orderShipped`, or `null` if there is none. */
    readonly code: string | null;
    /** The error codes of each invalid field, keyed by the field's path in the request's JSON, such as `items[0].name`. */
    readonly errors: Readonly<Record<string, readonly string[]>>;
    /** The trace ID that identifies the request in the API's logs, or `null` if there is none. */
    readonly traceId: string | null;
    /** The number of seconds to wait before retrying, or `null` if not given. */
    readonly retryAfterSeconds: number | null;
}

/**
 * Returns the problem details in a failure's body.
 *
 * @param failure - The failure to read.
 * @returns The problem details, or `null` if the body holds none.
 */
export function problemOf(failure: Failure): Problem | null {
    const body = failure.body as Readonly<Record<string, unknown>> | null;
    if (body === null || !(typeof body['status'] === 'number' || typeof body['type'] === 'string')) {
        return null;
    }

    return {
        status: typeof body['status'] === 'number' ? body['status'] : failure.status,
        code: typeof body['code'] === 'string' ? body['code'] : null,
        errors: errorsOf(body['errors']),
        traceId: typeof body['traceId'] === 'string' ? body['traceId'] : null,
        retryAfterSeconds: failure.retryAfterSeconds,
    };
}

function errorsOf(errors: unknown): Record<string, readonly string[]> {
    if (typeof errors !== 'object' || errors === null) {
        return {};
    }

    return Object.fromEntries(
        Object.entries(errors).flatMap(([field, codes]: [string, unknown]) =>
            Array.isArray(codes) && codes.every((code) => typeof code === 'string') && codes.length > 0 ? [[field, codes]] : [],
        ),
    );
}
