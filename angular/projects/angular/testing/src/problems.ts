import type { TestRequest } from '@angular/common/http/testing';

/** Represents problem details as `Meadowlark.Foundation.Web` returns them. */
export interface ProblemDetails {
    /** The URI of the problem type. */
    readonly type?: string;
    /** The status's title, such as `Conflict`. */
    readonly title: string;
    /** The HTTP status code. */
    readonly status: number;
    /** The trace ID of the request. */
    readonly traceId: string;
    /** The code of an expected failure, as `Problems.Failed` writes it. */
    readonly code?: string;
    /** The error codes of each invalid field, keyed by its path in the request's JSON, as `Problems.Invalid` writes them. */
    readonly errors?: Readonly<Record<string, readonly string[]>>;
    /** The number of seconds to wait before retrying. */
    readonly retryAfterSeconds?: number;
}

/** Represents the options of a fake problem response. */
export interface ProblemOptions {
    /** The code of an expected failure. */
    readonly code?: string;
    /** The error codes of each invalid field. */
    readonly errors?: Readonly<Record<string, readonly string[]>>;
    /**
     * The trace ID.
     *
     * @defaultValue {@link FAKE_TRACE_ID}
     */
    readonly traceId?: string;
    /** The number of seconds to wait before retrying, sent as `Retry-After` and as the problem's `retryAfterSeconds`. */
    readonly retryAfterSeconds?: number;
}

/** The default trace ID of a fake problem, in W3C format. */
export const FAKE_TRACE_ID = '00-0af7651916cd43dd8448eb211c80319c-b7ad6b7169203331-01';

const RFC9110 = 'https://tools.ietf.org/html/rfc9110#section-';

// The type and title ASP.NET gives each status, so a fake reads as a real answer does. A status it gives no type,
// such as 429, has none.
const KNOWN: Readonly<Record<number, readonly [type: string | null, title: string]>> = {
    400: [`${RFC9110}15.5.1`, 'Bad Request'],
    401: [`${RFC9110}15.5.2`, 'Unauthorized'],
    403: [`${RFC9110}15.5.4`, 'Forbidden'],
    404: [`${RFC9110}15.5.5`, 'Not Found'],
    409: [`${RFC9110}15.5.10`, 'Conflict'],
    422: ['https://tools.ietf.org/html/rfc4918#section-11.2', 'Unprocessable Entity'],
    429: [null, 'Too Many Requests'],
    500: [`${RFC9110}15.6.1`, 'Internal Server Error'],
    502: [`${RFC9110}15.6.3`, 'Bad Gateway'],
    503: [`${RFC9110}15.6.4`, 'Service Unavailable'],
    504: [`${RFC9110}15.6.5`, 'Gateway Timeout'],
};

/**
 * Creates the problem details the API returns for a status.
 *
 * @param status - The HTTP status code.
 * @param options - The problem's options.
 * @returns The problem details.
 */
export function problemDetails(status: number, options: ProblemOptions = {}): ProblemDetails {
    const [type, title] = KNOWN[status] ?? [null, 'Error'];
    const errors = options.errors !== undefined && Object.keys(options.errors).length > 0 ? options.errors : undefined;
    return {
        ...(type === null ? {} : { type }),
        title: errors === undefined ? title : 'One or more validation errors occurred.',
        status,
        ...(options.code === undefined ? {} : { code: options.code }),
        ...(errors === undefined ? {} : { errors }),
        ...(options.retryAfterSeconds === undefined ? {} : { retryAfterSeconds: options.retryAfterSeconds }),
        traceId: options.traceId ?? FAKE_TRACE_ID,
    };
}

/**
 * Responds to a request with problem details, as the API does, with the `application/problem+json` content type.
 *
 * @param request - The request, from `HttpTestingController`.
 * @param status - The HTTP status code.
 * @param options - The problem's options.
 */
export function flushProblem(request: TestRequest, status: number, options: ProblemOptions = {}): void {
    const problem = problemDetails(status, options);

    // The testing backend requires a status text with any status but 200; the title is what a server would send.
    request.flush(problem, {
        status,
        statusText: problem.title,
        headers: {
            'Content-Type': 'application/problem+json',
            ...(options.retryAfterSeconds === undefined ? {} : { 'Retry-After': String(options.retryAfterSeconds) }),
        },
    });
}

/**
 * Responds to a request with a 400 validation problem, as `Problems.Invalid` does.
 *
 * @param request - The request, from `HttpTestingController`.
 * @param errors - The error codes of each invalid field.
 */
export function flushInvalid(request: TestRequest, errors: Readonly<Record<string, readonly string[]>>): void {
    flushProblem(request, 400, { errors });
}
