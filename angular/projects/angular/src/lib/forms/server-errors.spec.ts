import { HttpErrorResponse } from '@angular/common/http';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { form, submit } from '@angular/forms/signals';
import { describe, expect, it } from 'vitest';
import type { Failure } from '../load/failure';
import { serverErrorsOf } from './server-errors';

function orderForm() {
    return TestBed.runInInjectionContext(() => form(signal({ email: '', customer: { name: '' }, items: [{ name: '' }, { name: '' }] })));
}

function refused(body: object | string, status = 400): HttpErrorResponse {
    return new HttpErrorResponse({ status, error: body });
}

describe('serverErrorsOf', () => {
    it('puts each code on the field the API named', () => {
        const order = orderForm();

        const errors = serverErrorsOf(
            order,
            refused({
                status: 400,
                errors: { email: ['taken', 'tooLong'], 'customer.name': ['required'], 'items[1].name': ['required'] },
            }),
        );

        expect(errors).toEqual([
            { kind: 'taken', fieldTree: order.email },
            { kind: 'tooLong', fieldTree: order.email },
            { kind: 'required', fieldTree: order.customer.name },
            { kind: 'required', fieldTree: order.items[1]?.name },
        ]);
    });

    it('puts the code of a field the form does not have on the form itself', () => {
        const errors = serverErrorsOf(orderForm(), refused({ status: 400, errors: { 'items[5].name': ['required'], coupon: ['expired'] } }));

        expect(errors).toEqual([{ kind: 'required' }, { kind: 'expired' }]);
    });

    it('puts the code of an expected failure on the form', () => {
        expect(serverErrorsOf(orderForm(), refused({ status: 409, code: 'orderShipped' }, 409))).toEqual([{ kind: 'orderShipped' }]);
    });

    it('words a failure that names no field, and leaves the fields’ codes to the page', () => {
        const words = (failure: Failure) => `Not placed: ${failure.reason}`;

        expect(serverErrorsOf(orderForm(), refused('Bad Gateway', 502), words)).toEqual([{ kind: 'unavailable', message: 'Not placed: unavailable' }]);
        expect(serverErrorsOf(orderForm(), refused({ status: 400, errors: { coupon: ['expired'] } }), words)).toEqual([{ kind: 'expired' }]);
    });

    it('puts the reason of any other failure on the form', () => {
        expect(serverErrorsOf(orderForm(), refused('Bad Gateway', 502))).toEqual([{ kind: 'unavailable' }]);
        expect(serverErrorsOf(orderForm(), new TypeError('Failed to fetch'))).toEqual([{ kind: 'unreachable' }]);
    });

    it('shows on the fields when submit is given them, until the field changes', async () => {
        const order = orderForm();

        const submitted = await submit(order, async (root) => {
            await Promise.resolve();
            return serverErrorsOf(root, refused({ status: 400, errors: { email: ['taken'], coupon: ['expired'] } }));
        });

        expect(submitted).toBe(false);
        expect(
            order
                .email()
                .errors()
                .map((error) => error.kind),
        ).toEqual(['taken']);
        expect(
            order()
                .errors()
                .map((error) => error.kind),
        ).toEqual(['expired']);

        order.email().value.set('someone@example.com');

        expect(order.email().errors()).toEqual([]);
    });
});
