import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { HttpClient } from '@angular/common/http';
import { PLATFORM_ID } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { beforeEach, describe, expect, it } from 'vitest';
import { Session, placeAfterSignIn, provideSession, sessionInterceptor, signedInGuard } from './session';

const SESSION = '/api/session';

function setUp(platform = 'browser'): void {
    TestBed.configureTestingModule({
        providers: [
            provideHttpClient(withInterceptors([sessionInterceptor])),
            provideHttpClientTesting(),
            provideRouter([
                { path: 'sign-in', children: [] },
                { path: 'open', children: [] },
                { path: '**', canActivate: [signedInGuard], children: [] },
            ]),
            provideSession({ url: SESSION, signInPath: '/sign-in' }),
            { provide: PLATFORM_ID, useValue: platform },
        ],
    });
}

/** Lets a pending promise reach its next request. */
function settle(): Promise<void> {
    return new Promise((resolve) => setTimeout(resolve));
}

describe('signedInGuard', () => {
    beforeEach(() => {
        setUp();
    });

    it('opens the route for a person the API says is signed in, and asks only once', async () => {
        const http = TestBed.inject(HttpTestingController);
        const router = TestBed.inject(Router);

        const first = router.navigateByUrl('/orders');
        await settle();
        http.expectOne(SESSION).flush({ name: 'ada' });

        expect(await first).toBe(true);
        expect(TestBed.inject(Session).state()).toEqual({ state: 'signedIn', name: 'ada' });
        expect(await router.navigateByUrl('/orders/17')).toBe(true);
        expect(router.url).toBe('/orders/17');
        http.verify();
    });

    it('sends a person who is not signed in to sign in and come back', async () => {
        const router = TestBed.inject(Router);

        const opening = router.navigateByUrl('/orders/17?tab=lines');
        await settle();
        TestBed.inject(HttpTestingController)
            .expectOne(SESSION)
            .flush(null, { status: 401, statusText: 'Unauthorized' });
        await opening;

        expect(router.url).toBe('/sign-in?next=%2Forders%2F17%3Ftab%3Dlines');
        expect(TestBed.inject(Session).state()).toEqual({ state: 'signedOut' });
    });

    it('lets a failure other than 401 through, without deciding the person is signed out', async () => {
        const opening = TestBed.inject(Router).navigateByUrl('/orders');
        await settle();
        TestBed.inject(HttpTestingController)
            .expectOne(SESSION)
            .flush(null, { status: 503, statusText: 'Service Unavailable' });

        await expect(opening).rejects.toMatchObject({ status: 503 });
        expect(TestBed.inject(Session).state()).toEqual({ state: 'unknown' });
    });
});

describe('signedInGuard on the server', () => {
    beforeEach(() => {
        setUp('server');
    });

    it('opens every route without asking', async () => {
        expect(await TestBed.inject(Router).navigateByUrl('/orders')).toBe(true);
        TestBed.inject(HttpTestingController).verify();
    });
});

describe('sessionInterceptor', () => {
    beforeEach(() => {
        setUp();
    });

    it('sends the person to sign in when the API says their session has ended', async () => {
        const router = TestBed.inject(Router);
        await router.navigateByUrl('/open');
        TestBed.inject(Session).signedIn('ada');

        const orders = firstValueFrom(TestBed.inject(HttpClient).get('/api/orders'));
        TestBed.inject(HttpTestingController)
            .expectOne('/api/orders')
            .flush(null, { status: 401, statusText: 'Unauthorized' });

        await expect(orders).rejects.toMatchObject({ status: 401 });
        await settle();
        expect(router.url).toBe('/sign-in?next=%2Fopen');
        expect(TestBed.inject(Session).state()).toEqual({ state: 'signedOut' });
    });

    it("leaves the session endpoint's own 401 to whoever asked", async () => {
        const router = TestBed.inject(Router);
        await router.navigateByUrl('/open');

        const refreshed = TestBed.inject(Session).refresh();
        TestBed.inject(HttpTestingController)
            .expectOne(SESSION)
            .flush(null, { status: 401, statusText: 'Unauthorized' });

        expect(await refreshed).toEqual({ state: 'signedOut' });
        await settle();
        expect(router.url).toBe('/open');
    });

    it("leaves another site's 401 alone", async () => {
        const router = TestBed.inject(Router);
        await router.navigateByUrl('/open');
        TestBed.inject(Session).signedIn('ada');

        const map = firstValueFrom(TestBed.inject(HttpClient).get('https://maps.example/tiles'));
        TestBed.inject(HttpTestingController)
            .expectOne('https://maps.example/tiles')
            .flush(null, { status: 401, statusText: 'Unauthorized' });

        await expect(map).rejects.toMatchObject({ status: 401 });
        await settle();
        expect(router.url).toBe('/open');
        expect(TestBed.inject(Session).state()).toEqual({ state: 'signedIn', name: 'ada' });
    });

    it('leaves other failures alone', async () => {
        const router = TestBed.inject(Router);
        await router.navigateByUrl('/open');

        const orders = firstValueFrom(TestBed.inject(HttpClient).get('/api/orders'));
        TestBed.inject(HttpTestingController)
            .expectOne('/api/orders')
            .flush(null, { status: 403, statusText: 'Forbidden' });

        await expect(orders).rejects.toMatchObject({ status: 403 });
        await settle();
        expect(router.url).toBe('/open');
    });
});

describe('Session', () => {
    beforeEach(() => {
        setUp();
    });

    it('ends the session with the API and goes to sign in', async () => {
        const session = TestBed.inject(Session);
        session.signedIn('ada');

        const signingOut = session.signOut();
        await settle();
        const request = TestBed.inject(HttpTestingController).expectOne(SESSION);
        expect(request.request.method).toBe('DELETE');
        request.flush(null, { status: 204, statusText: 'No Content' });
        await signingOut;

        expect(session.state()).toEqual({ state: 'signedOut' });
        expect(TestBed.inject(Router).url).toBe('/sign-in');
    });
});

describe('placeAfterSignIn', () => {
    it.each([
        ['/orders/17?tab=lines', '/orders/17?tab=lines'],
        ['//evil.example', '/'],
        ['https://evil.example', '/'],
        [null, '/'],
    ])('goes to %s as %s', (next, place) => {
        expect(placeAfterSignIn(next)).toBe(place);
    });
});
