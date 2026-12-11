import type { TestRequest } from '@angular/common/http/testing';

/**
 * Problem details as `Meadowlark.Foundation.Web` answers them: `code` names an expected failure, as `Problems.Failed`
 * writes it, and `errors` holds the codes for each field, keyed by its path in the request's JSON, as
 * `Problems.Invalid` writes them.
 */
export interface ProblemDetails {
    readonly type?: string;
    readonly title: string;
    readonly status: number;
    readonly traceId: string;
    readonly code?: string;
    readonly errors?: Readonly<Record<string, readonly string[]>>;
    readonly retryAfterSeconds?: number;
}

/** What a fake problem says beyond its status. */
export interface ProblemOptions {
    readonly code?: string;
    readonly errors?: Readonly<Record<string, readonly string[]>>;
    readonly traceId?: string;
    /** The seconds to wait before asking again, sent as `Retry-After` and as the problem's `retryAfterSeconds`, as the API sends a 429 or a 503. */
    readonly retryAfterSeconds?: number;
}

/** The trace a fake problem carries unless told otherwise, in the W3C form ASP.NET writes. */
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

/** The problem details the API would answer `status` with. */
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

/** Answers a request caught by `HttpTestingController` with problem details, as the API would. */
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

/** Refuses a request as invalid, with the codes for each field, as `Problems.Invalid` does. */
export function flushInvalid(request: TestRequest, errors: Readonly<Record<string, readonly string[]>>): void {
    flushProblem(request, 400, { errors });
}
