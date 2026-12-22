import { HttpClient, HttpErrorResponse, provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { failureOf, problemOf } from '@meadowlark-software/angular';
import type { Failure } from '@meadowlark-software/angular';
import { firstValueFrom } from 'rxjs';
import { beforeEach, describe, expect, it } from 'vitest';
import { FAKE_TRACE_ID, flushInvalid, flushProblem, problemDetails } from './problems';

const ORDERS = '/api/orders';

describe('problemDetails', () => {
    it('reads as the API answers an expected failure, field for field and in order', () => {
        // This is the response of Problems.Failed(409, "orderShipped") in Meadowlark.Foundation.Web.
        expect(JSON.stringify(problemDetails(409, { code: 'orderShipped' }))).toBe(
            JSON.stringify({
                type: 'https://tools.ietf.org/html/rfc9110#section-15.5.10',
                title: 'Conflict',
                status: 409,
                code: 'orderShipped',
                traceId: FAKE_TRACE_ID,
            }),
        );
    });

    it('reads as the API refuses an invalid request', () => {
        expect(problemDetails(400, { errors: { email: ['taken'] }, traceId: 'trace' })).toEqual({
            type: 'https://tools.ietf.org/html/rfc9110#section-15.5.1',
            title: 'One or more validation errors occurred.',
            status: 400,
            errors: { email: ['taken'] },
            traceId: 'trace',
        });
    });

    it('gives no type to a status ASP.NET gives none, and leaves out errors when there are none', () => {
        expect(problemDetails(429, { errors: {} })).toEqual({
            title: 'Too Many Requests',
            status: 429,
            traceId: FAKE_TRACE_ID,
        });
        expect(problemDetails(418)).toEqual({ title: 'Error', status: 418, traceId: FAKE_TRACE_ID });
    });
});

describe('flushProblem and flushInvalid', () => {
    beforeEach(() => {
        TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    });

    async function failureFrom(answer: (http: HttpTestingController) => void): Promise<Failure> {
        const request = firstValueFrom(TestBed.inject(HttpClient).post(ORDERS, {}));
        const http = TestBed.inject(HttpTestingController);
        answer(http);
        http.verify();
        try {
            await request;
        } catch (error: unknown) {
            return failureOf(error);
        }

        throw new Error('The request succeeded.');
    }

    it('fails the request with the status, and with a body the client reads as the problem it is', async () => {
        const failure = await failureFrom((http) => {
            flushProblem(http.expectOne(ORDERS), 409, { code: 'orderShipped' });
        });

        expect(failure.reason).toBe('conflict');
        expect(problemOf(failure)).toEqual({ status: 409, code: 'orderShipped', errors: {}, traceId: FAKE_TRACE_ID, retryAfterSeconds: null });
    });

    it('answers as problem details', async () => {
        const request = firstValueFrom(TestBed.inject(HttpClient).get(ORDERS));
        flushProblem(TestBed.inject(HttpTestingController).expectOne(ORDERS), 503);

        const error: unknown = await request.catch((caught: unknown) => caught);

        expect(error).toBeInstanceOf(HttpErrorResponse);
        expect((error as HttpErrorResponse).headers.get('Content-Type')).toBe('application/problem+json');
    });

    it('refuses a request as invalid, with the codes for each field', async () => {
        const failure = await failureFrom((http) => {
            flushInvalid(http.expectOne(ORDERS), { email: ['taken'], 'items[0].name': ['required'] });
        });

        expect(problemOf(failure)).toEqual({
            status: 400,
            code: null,
            errors: { email: ['taken'], 'items[0].name': ['required'] },
            traceId: FAKE_TRACE_ID,
            retryAfterSeconds: null,
        });
    });

    it('asks the client to wait as the API does, in the header and the problem', async () => {
        const failure = await failureFrom((http) => {
            flushProblem(http.expectOne(ORDERS), 503, { code: 'rolesUnavailable', retryAfterSeconds: 5 });
        });

        expect(failure.retryAfterSeconds).toBe(5);
        expect(failure.body).toMatchObject({ retryAfterSeconds: 5 });
    });
});
