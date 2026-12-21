import { HttpErrorResponse, HttpHeaders } from '@angular/common/http';
import { describe, expect, it } from 'vitest';
import { bodyOf, failureOf, reasonOf } from './failure';

describe('reasonOf', () => {
    it.each([
        [0, 'unreachable'],
        [401, 'signIn'],
        [403, 'noAccess'],
        [404, 'gone'],
        [409, 'conflict'],
        [429, 'rateLimited'],
        [502, 'unavailable'],
        [503, 'unavailable'],
        [504, 'unavailable'],
        [500, 'failed'],
        [400, 'failed'],
    ])('reads %i as %s', (status, reason) => {
        expect(reasonOf(status)).toBe(reason);
    });
});

describe('failureOf', () => {
    it('keeps the status, an object body, and the wait the body asks for', () => {
        const error = new HttpErrorResponse({ status: 429, error: { retryAfterSeconds: 30 } });

        expect(failureOf(error)).toEqual({ reason: 'rateLimited', status: 429, body: { retryAfterSeconds: 30 }, retryAfterSeconds: 30 });
    });

    it('takes the wait from Retry-After before the body', () => {
        const error = new HttpErrorResponse({ status: 503, headers: new HttpHeaders({ 'Retry-After': '5' }), error: { retryAfterSeconds: 30 } });

        expect(failureOf(error).retryAfterSeconds).toBe(5);
    });

    it('asks for no wait when neither says one in whole seconds', () => {
        const error = new HttpErrorResponse({
            status: 503,
            headers: new HttpHeaders({ 'Retry-After': 'Wed, 21 Oct 2026 07:28:00 GMT' }),
            error: { retryAfterSeconds: 'soon' },
        });

        expect(failureOf(error).retryAfterSeconds).toBeNull();
    });

    it('drops a body that is not an object', () => {
        expect(failureOf(new HttpErrorResponse({ status: 500, error: 'Internal Server Error' })).body).toBeNull();
    });

    it('reads anything else thrown as no answer', () => {
        expect(failureOf(new TypeError('Failed to fetch'))).toEqual({ reason: 'unreachable', status: 0, body: null, retryAfterSeconds: null });
    });
});

describe('bodyOf', () => {
    const isRefusal = (body: object): body is { readonly usedBy: readonly string[] } => Array.isArray((body as { usedBy?: unknown }).usedBy);

    it('reads the body as the type its guard accepts', () => {
        const failure = failureOf(new HttpErrorResponse({ status: 409, error: { usedBy: ['Hauler'] } }));

        expect(bodyOf(failure, isRefusal)?.usedBy).toEqual(['Hauler']);
    });

    it('is null for a body the guard rejects, or none', () => {
        expect(bodyOf(failureOf(new HttpErrorResponse({ status: 409, error: { code: 'taken' } })), isRefusal)).toBeNull();
        expect(bodyOf(failureOf(new HttpErrorResponse({ status: 409, error: 'taken' })), isRefusal)).toBeNull();
    });
});
