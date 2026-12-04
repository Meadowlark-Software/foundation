import type { Failure } from './failure';

/**
 * A failure the API answered with problem details: its status, the `code` naming an expected failure (such as
 * `orderShipped`), the codes for each field of a request it refused as invalid, keyed by the field's path in the
 * request's JSON (such as `items[0].name`), and the `traceId` that finds it in the API's logs.
 */
export interface Problem {
    readonly status: number;
    readonly code: string | null;
    readonly errors: Readonly<Record<string, readonly string[]>>;
    readonly traceId: string | null;
}

/** The problem details a failure's body holds, or null when it holds none. */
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
    };
}

function errorsOf(errors: unknown): Record<string, readonly string[]> {
    if (typeof errors !== 'object' || errors === null) {
        return {};
    }

    return Object.fromEntries(
        Object.entries(errors).flatMap(([field, codes]: [string, unknown]) =>
            Array.isArray(codes) && codes.every((code) => typeof code === 'string') && codes.length > 0
                ? [[field, codes]]
                : [],
        ),
    );
}
