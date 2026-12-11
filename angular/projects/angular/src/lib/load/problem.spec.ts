import { describe, expect, it } from 'vitest';
import type { Failure } from './failure';
import { problemOf } from './problem';

function failure(status: number, body: object | null, retryAfterSeconds: number | null = null): Failure {
    return { reason: 'failed', status, body, retryAfterSeconds };
}

describe('problemOf', () => {
    it('reads an expected failure with its code and trace', () => {
        const body = {
            type: 'https://tools.ietf.org/html/rfc9110#section-15.5.10',
            status: 409,
            code: 'orderShipped',
            traceId: '00-ab',
        };

        expect(problemOf(failure(409, body))).toEqual({
            status: 409,
            code: 'orderShipped',
            errors: {},
            traceId: '00-ab',
            retryAfterSeconds: null,
        });
    });

    it('reads the codes of each field, leaving out any that are not lists of codes', () => {
        const body = {
            status: 400,
            errors: { email: ['taken', 'tooLong'], 'items[0].name': ['required'], total: 'odd', notes: [] },
        };

        expect(problemOf(failure(400, body))?.errors).toEqual({
            email: ['taken', 'tooLong'],
            'items[0].name': ['required'],
        });
    });

    it('takes the answer status when the body leaves it out', () => {
        expect(problemOf(failure(422, { type: 'about:blank' }))?.status).toBe(422);
    });

    it('finds none in a body that is not problem details, or no body', () => {
        expect(problemOf(failure(500, { message: 'Internal Server Error' }))).toBeNull();
        expect(problemOf(failure(0, null))).toBeNull();
    });

    it('carries the wait the failure asked for', () => {
        expect(problemOf(failure(503, { status: 503, code: 'rolesUnavailable' }, 5))?.retryAfterSeconds).toBe(5);
    });
});
