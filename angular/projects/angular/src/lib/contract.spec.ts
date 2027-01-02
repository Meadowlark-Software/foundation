import { HttpClient, provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import badCursor from '../../contract/bad-cursor.json';
import developmentSignIn from '../../contract/development-sign-in.json';
import developmentSignInOffered from '../../contract/development-sign-in-offered.json';
import developmentSignInRefused from '../../contract/development-sign-in-refused.json';
import invalid from '../../contract/invalid.json';
import ownPlaces from '../../contract/own-places.json';
import page from '../../contract/page.json';
import rateLimited from '../../contract/rate-limited.json';
import sessionSignedOut from '../../contract/session-signed-out.json';
import session from '../../contract/session.json';
import signInFailed from '../../contract/sign-in-failed.json';
import signOut from '../../contract/sign-out.json';
import unavailable from '../../contract/unavailable.json';
import type { Failure } from './load/failure';
import { failureOf } from './load/failure';
import type { Page } from './load/paged-loadable';
import { pagedLoadable } from './load/paged-loadable';
import { problemOf } from './load/problem';
import { BrowserNavigation } from './navigation/browser-navigation';
import { isOwnPlace } from './navigation/own-place';
import { Session, provideSession } from './session/session';

/** Represents a request and the API's answer to it, as `ClientContractTests` in `Web.SignIn.Tests` records them. */
interface RecordedAnswer {
    readonly request: { readonly method: string; readonly url: string; readonly body?: object };
    readonly status: number;
    readonly headers: Readonly<Record<string, string>>;
    readonly body: object | null;
}

const ADA = { state: 'signedIn', name: 'Ada', roles: ['admin', 'reader'], details: { personId: 7 } };

/** Expects the recorded request, and gives the recorded answer. */
function replay({ request, status, headers, body }: RecordedAnswer): void {
    const sent = TestBed.inject(HttpTestingController).expectOne({ method: request.method, url: request.url });
    if (request.body !== undefined) {
        expect(sent.request.body).toEqual(request.body);
    }

    sent.flush(body, { status, statusText: 'As recorded', headers });
}

/** Sends a recorded request and returns the failure that the client reads in its answer. */
async function failureIn(recorded: RecordedAnswer): Promise<Failure> {
    const request = firstValueFrom(TestBed.inject(HttpClient).request(recorded.request.method, recorded.request.url));
    replay(recorded);
    return failureOf(await request.catch((error: unknown) => error));
}

// The API's own tests fail when it no longer answers as these files say, and these when the client does not read them.
describe("the API's recorded answers", () => {
    beforeEach(() => {
        TestBed.configureTestingModule({
            providers: [
                provideHttpClient(),
                provideHttpClientTesting(),
                provideRouter([{ path: 'sign-in', children: [] }]),
                provideSession({ loadOnStart: false }),
            ],
        });
    });

    afterEach(() => {
        TestBed.inject(HttpTestingController).verify();
    });

    it('give the signed-in user, with their roles and details', async () => {
        const state = TestBed.inject(Session).refresh();
        replay(session);

        expect(await state).toEqual(ADA);
    });

    it('say that no one is signed in', async () => {
        const state = TestBed.inject(Session).refresh();
        replay(sessionSignedOut);

        expect(await state).toEqual({ state: 'signedOut' });
    });

    it('end the session', async () => {
        const leaving = TestBed.inject(Session).signOut();
        replay(signOut);
        await leaving;

        expect(TestBed.inject(Session).state()).toEqual({ state: 'signedOut' });
    });

    it('offer the sign-in by name, and sign in with it', async () => {
        const offered = TestBed.inject(Session).signsInByName();
        replay(developmentSignInOffered);
        expect(await offered).toBe(true);

        const state = TestBed.inject(Session).signInByName('Ada');
        replay(developmentSignIn);

        expect(await state).toEqual(ADA);
    });

    it('refuse a name with a code for its field', async () => {
        const signingIn = TestBed.inject(Session).signInByName('');
        replay(developmentSignInRefused);

        const problem = problemOf(failureOf(await signingIn.catch((error: unknown) => error)));

        expect(problem?.errors).toEqual({ name: ['required'] });
    });

    it('take the address that a sign-in through the provider opens, and mark its failure', () => {
        document.cookie = signInFailed.headers['Set-Cookie'];
        const goTo = vi.spyOn(TestBed.inject(BrowserNavigation), 'goTo').mockReturnValue();

        TestBed.inject(Session).signInThroughProvider(signInFailed.headers.Location);

        expect(goTo).toHaveBeenCalledExactlyOnceWith(signInFailed.request.url);
        expect(TestBed.inject(Session).signInFailed()).toBe(true);
    });

    it('give a page and its cursor, and refuse a cursor that is too old, so the rows load again', () => {
        const http = TestBed.inject(HttpClient);
        const orders = TestBed.runInInjectionContext(() =>
            pagedLoadable((_: undefined, after) => http.get<Page<{ id: number }>>(after === null ? page.request.url : badCursor.request.url)),
        );
        orders.reload(undefined);
        replay(page);
        expect(orders.items()).toEqual([{ id: 17 }]);
        expect(orders.hasMore()).toBe(true);

        orders.loadMore();
        replay(badCursor);

        replay(page);
        expect(orders.moreFailure()).toBeNull();
        expect(orders.items()).toEqual([{ id: 17 }]);
    });

    it('give the codes of each invalid field', async () => {
        const problem = problemOf(await failureIn(invalid));

        expect(problem).toEqual({
            status: 400,
            code: null,
            errors: { email: ['taken', 'tooLong'], 'items[0].name': ['required'] },
            traceId: invalid.body.traceId,
            retryAfterSeconds: null,
        });
    });

    it('give the code of a failure and the wait, in the problem as in the header', async () => {
        const failure = await failureIn(unavailable);
        const withoutHeader = await failureIn({ ...unavailable, headers: {} });

        expect(problemOf(failure)).toMatchObject({ status: 503, code: 'pricesUnavailable', retryAfterSeconds: 5 });
        expect(withoutHeader.retryAfterSeconds).toBe(5);
    });

    it('give the wait of a request over the limit', async () => {
        expect(await failureIn(rateLimited)).toMatchObject({ reason: 'rateLimited', retryAfterSeconds: 30 });
    });
});

// The API's sign-in returns to the same places, in OwnPlace.
describe('isOwnPlace', () => {
    it.each(ownPlaces.own)('takes %j, as the API does', (place) => {
        expect(isOwnPlace(place)).toBe(true);
    });

    it.each(ownPlaces.notOwn)('refuses %j, as the API does', (place) => {
        expect(isOwnPlace(place)).toBe(false);
    });
});
