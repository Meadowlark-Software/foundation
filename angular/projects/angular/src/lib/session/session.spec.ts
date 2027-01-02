import { SessionStore } from './session-store';
import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { HttpClient } from '@angular/common/http';
import { PLATFORM_ID } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { beforeEach, describe, expect, it } from 'vitest';
import { BrowserNavigation } from '../navigation/browser-navigation';
import { Session, provideSession } from './session';
import type { SessionUnavailable } from './session-settings';
import { roleGuard, signedInGuard } from './session-guards';
import { signInPage } from './session-pages';
import { sessionInterceptor } from './session-interceptor';
import { placeAfterSignIn } from './sign-in-place';

const SESSION = '/api/session';
const DEVELOPMENT = '/api/session/development';

/** Records where the session navigates, instead of leaving the test's page. */
const navigation = {
    visited: [] as string[],
    goTo(url: string): void {
        navigation.visited.push(url);
    },
    currentPlace(): string {
        return '/';
    },
};

function setUp(platform = 'browser', loadOnStart = false, whenUnavailable?: SessionUnavailable): void {
    navigation.visited = [];
    TestBed.configureTestingModule({
        providers: [
            provideHttpClient(withInterceptors([sessionInterceptor])),
            provideHttpClientTesting(),
            provideRouter([
                { path: 'sign-in', children: [] },
                { path: 'open', children: [] },
                { path: '**', canActivate: [signedInGuard], children: [] },
            ]),
            provideSession({ url: SESSION, signInPath: '/sign-in', loadOnStart, ...(whenUnavailable === undefined ? {} : { whenUnavailable }) }),
            { provide: PLATFORM_ID, useValue: platform },
            { provide: BrowserNavigation, useValue: navigation },
        ],
    });
}

/** Waits for a pending promise to reach its next request. */
function settle(): Promise<void> {
    return new Promise((resolve) => setTimeout(resolve));
}

describe('provideSession with nothing set', () => {
    it('finds the session at /api/session, signs in at /sign-in, and asks who is signed in as the app starts', () => {
        TestBed.configureTestingModule({
            providers: [
                provideHttpClient(withInterceptors([sessionInterceptor])),
                provideHttpClientTesting(),
                provideRouter([]),
                provideSession(),
                { provide: PLATFORM_ID, useValue: 'browser' },
                { provide: BrowserNavigation, useValue: navigation },
            ],
        });

        const page = TestBed.runInInjectionContext(() => signInPage('/reports'));

        expect(TestBed.inject(Router).serializeUrl(page)).toBe('/sign-in?next=%2Freports');
        TestBed.inject(HttpTestingController).expectOne(SESSION).flush({ name: null, roles: null });
    });
});

describe('signInPage', () => {
    beforeEach(() => {
        setUp();
    });

    it("is the sign-in page, told to come back to the place, for a guard of the app's own", () => {
        const page = TestBed.runInInjectionContext(() => signInPage('/reports?year=2026'));

        expect(TestBed.inject(Router).serializeUrl(page)).toBe('/sign-in?next=%2Freports%3Fyear%3D2026');
    });
});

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
        expect(TestBed.inject(Session).state()).toEqual({ state: 'signedIn', name: 'ada', roles: [], details: null });
        expect(await router.navigateByUrl('/orders/17')).toBe(true);
        expect(router.url).toBe('/orders/17');
        http.verify();
    });

    it('sends a person who is not signed in to sign in and come back', async () => {
        const router = TestBed.inject(Router);

        const opening = router.navigateByUrl('/orders/17?tab=lines');
        await settle();
        TestBed.inject(HttpTestingController).expectOne(SESSION).flush(null, { status: 401, statusText: 'Unauthorized' });
        await opening;

        expect(router.url).toBe('/sign-in?next=%2Forders%2F17%3Ftab%3Dlines');
        expect(TestBed.inject(Session).state()).toEqual({ state: 'signedOut' });
    });
});

describe('signedInGuard when the API cannot say who is signed in', () => {
    async function openWhileUnavailable(whenUnavailable?: SessionUnavailable): Promise<boolean> {
        setUp('browser', false, whenUnavailable);
        const router = TestBed.inject(Router);
        const opening = router.navigateByUrl('/orders');
        await settle();
        TestBed.inject(HttpTestingController).expectOne(SESSION).flush(null, { status: 503, statusText: 'Service Unavailable' });
        return opening;
    }

    it('sends the person to sign in and come back when told to', async () => {
        await openWhileUnavailable('signIn');

        expect(TestBed.inject(Router).url).toBe('/sign-in?next=%2Forders');
        expect(TestBed.inject(Session).state()).toEqual({ state: 'unknown' });
    });

    // The navigation once failed unless told otherwise, which left the page blank when it was the app's first.
    it('opens the route, for its page to show its own failures, without deciding the person is signed out', async () => {
        expect(await openWhileUnavailable()).toBe(true);
        expect(TestBed.inject(Router).url).toBe('/orders');
        expect(TestBed.inject(Session).state()).toEqual({ state: 'unknown' });
    });

    it('fails the navigation when told to', async () => {
        await expect(openWhileUnavailable('fail')).rejects.toMatchObject({ status: 503 });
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
        signInHere('ada', []);

        const orders = firstValueFrom(TestBed.inject(HttpClient).get('/api/orders'));
        TestBed.inject(HttpTestingController).expectOne('/api/orders').flush(null, { status: 401, statusText: 'Unauthorized' });

        await expect(orders).rejects.toMatchObject({ status: 401 });
        await settle();
        expect(router.url).toBe('/sign-in?next=%2Fopen');
        expect(TestBed.inject(Session).state()).toEqual({ state: 'signedOut' });
    });

    // The sign-in page once became the place to return to, so signing in led back to it.
    it('keeps the place to return to when a request fails with 401 on the sign-in page', async () => {
        const router = TestBed.inject(Router);
        await router.navigateByUrl('/sign-in?next=%2Forders%2F17');

        const orders = firstValueFrom(TestBed.inject(HttpClient).get('/api/orders'));
        TestBed.inject(HttpTestingController).expectOne('/api/orders').flush(null, { status: 401, statusText: 'Unauthorized' });

        await expect(orders).rejects.toMatchObject({ status: 401 });
        await settle();
        expect(router.url).toBe('/sign-in?next=%2Forders%2F17');
    });

    // Safari 17 and Chrome 119, which the build targets, have no URL.parse, so no 401 was handled there.
    it('sends the person to sign in when the browser has no URL.parse', async () => {
        const parse = Object.getOwnPropertyDescriptor(URL, 'parse');
        Object.defineProperty(URL, 'parse', { value: undefined, configurable: true });
        try {
            const router = TestBed.inject(Router);
            await router.navigateByUrl('/open');

            const orders = firstValueFrom(TestBed.inject(HttpClient).get('/api/orders'));
            TestBed.inject(HttpTestingController).expectOne('/api/orders').flush(null, { status: 401, statusText: 'Unauthorized' });

            await expect(orders).rejects.toMatchObject({ status: 401 });
            await settle();
            expect(router.url).toBe('/sign-in?next=%2Fopen');
        } finally {
            Reflect.deleteProperty(URL, 'parse');
            if (parse !== undefined) {
                Object.defineProperty(URL, 'parse', parse);
            }
        }
    });

    it("leaves the session endpoint's own 401 to whoever asked", async () => {
        const router = TestBed.inject(Router);
        await router.navigateByUrl('/open');

        const refreshed = TestBed.inject(Session).refresh();
        TestBed.inject(HttpTestingController).expectOne(SESSION).flush(null, { status: 401, statusText: 'Unauthorized' });

        expect(await refreshed).toEqual({ state: 'signedOut' });
        await settle();
        expect(router.url).toBe('/open');
    });

    it("leaves another site's 401 alone", async () => {
        const router = TestBed.inject(Router);
        await router.navigateByUrl('/open');
        signInHere('ada', []);

        const map = firstValueFrom(TestBed.inject(HttpClient).get('https://maps.example/tiles'));
        TestBed.inject(HttpTestingController).expectOne('https://maps.example/tiles').flush(null, { status: 401, statusText: 'Unauthorized' });

        await expect(map).rejects.toMatchObject({ status: 401 });
        await settle();
        expect(router.url).toBe('/open');
        expect(TestBed.inject(Session).state()).toEqual({ state: 'signedIn', name: 'ada', roles: [], details: null });
    });

    it('leaves other failures alone', async () => {
        const router = TestBed.inject(Router);
        await router.navigateByUrl('/open');

        const orders = firstValueFrom(TestBed.inject(HttpClient).get('/api/orders'));
        TestBed.inject(HttpTestingController).expectOne('/api/orders').flush(null, { status: 403, statusText: 'Forbidden' });

        await expect(orders).rejects.toMatchObject({ status: 403 });
        await settle();
        expect(router.url).toBe('/open');
    });
});

function isPerson(details: unknown): details is { readonly personId: string } {
    return typeof details === 'object' && details !== null && typeof (details as { personId?: unknown }).personId === 'string';
}

describe('Session', () => {
    beforeEach(() => {
        setUp();
    });

    it('ends the session with the API and goes to sign in', async () => {
        const session = TestBed.inject(Session);
        signInHere('ada', []);

        const signingOut = session.signOut();
        await settle();
        const request = TestBed.inject(HttpTestingController).expectOne(SESSION);
        expect(request.request.method).toBe('DELETE');
        request.flush(null, { status: 204, statusText: 'No Content' });
        await signingOut;

        expect(session.state()).toEqual({ state: 'signedOut' });
        expect(TestBed.inject(Router).url).toBe('/sign-in');
    });
    it("learns the API's details of the person, for the app to read as its own type", async () => {
        const session = TestBed.inject(Session);

        const asking = session.refresh();
        TestBed.inject(HttpTestingController)
            .expectOne(SESSION)
            .flush({ name: 'ada', roles: [], details: { personId: 'p-17' } });
        await asking;

        expect(session.details(isPerson)?.personId).toBe('p-17');
        expect(session.details((details): details is string => typeof details === 'string')).toBeNull();
    });

    it('has no details when the API gave none or no one is signed in', () => {
        const session = TestBed.inject(Session);

        expect(session.details(isPerson)).toBeNull();
        signInHere('ada', []);
        expect(session.details(isPerson)).toBeNull();
    });
});

describe('Session signing in', () => {
    beforeEach(() => {
        setUp();
    });

    it("sends the browser to the API's sign-in through its provider, to come back to the place it was going", () => {
        TestBed.inject(Session).signInThroughProvider('/orders/17?tab=lines');

        expect(navigation.visited).toEqual(['/api/session/sign-in?returnUrl=%2Forders%2F17%3Ftab%3Dlines']);
    });

    // A failed sign-in once looked the same as never having tried, because the browser comes back signed out either way.
    it('says once that the sign-in the browser came back from failed, until someone signs in', async () => {
        document.cookie = 'sign-in-failed=1; Path=/';
        const session = TestBed.inject(Session);

        expect(session.signInFailed()).toBe(true);
        expect(document.cookie).not.toContain('sign-in-failed');

        const signingIn = session.signInByName('Ada');
        TestBed.inject(HttpTestingController).expectOne({ method: 'POST', url: DEVELOPMENT }).flush({ name: 'Ada' });
        await signingIn;
        expect(session.signInFailed()).toBe(false);
    });

    it('says no sign-in failed when the browser did not come back from one', () => {
        expect(TestBed.inject(Session).signInFailed()).toBe(false);
    });

    it('comes back from the sign-in page to where that page was to return to', () => {
        TestBed.inject(Session).signInThroughProvider('/sign-in?next=%2Forders');

        expect(navigation.visited).toEqual(['/api/session/sign-in?returnUrl=%2Forders']);
    });

    it.each([['//evil.example'], ['https://evil.example'], [null]])('sends the browser back home, never to %s', (next) => {
        TestBed.inject(Session).signInThroughProvider(next);

        expect(navigation.visited).toEqual(['/api/session/sign-in?returnUrl=%2F']);
    });

    it('learns the API signs in by name when its development endpoint answers', async () => {
        const asking = TestBed.inject(Session).signsInByName();
        TestBed.inject(HttpTestingController).expectOne(DEVELOPMENT).flush(null, { status: 204, statusText: 'No Content' });

        expect(await asking).toBe(true);
    });

    it('learns the API does not sign in by name when it has no development endpoint', async () => {
        const asking = TestBed.inject(Session).signsInByName();
        TestBed.inject(HttpTestingController).expectOne(DEVELOPMENT).flush(null, { status: 404, statusText: 'Not Found' });

        expect(await asking).toBe(false);
    });

    it('lets another failure through when asking whether the API signs in by name', async () => {
        const asking = TestBed.inject(Session).signsInByName();
        TestBed.inject(HttpTestingController).expectOne(DEVELOPMENT).flush(null, { status: 503, statusText: 'Service Unavailable' });

        await expect(asking).rejects.toMatchObject({ status: 503 });
    });

    it('signs in by name and records the session the API answers with', async () => {
        const session = TestBed.inject(Session);

        const signingIn = session.signInByName('Ada');
        const request = TestBed.inject(HttpTestingController).expectOne(DEVELOPMENT);
        expect(request.request.method).toBe('POST');
        expect(request.request.body).toEqual({ name: 'Ada' });
        request.flush({ name: 'Ada', roles: ['admin'] });

        expect(await signingIn).toEqual({ state: 'signedIn', name: 'Ada', roles: ['admin'], details: null });
        expect(session.state()).toEqual({ state: 'signedIn', name: 'Ada', roles: ['admin'], details: null });
    });

    it('leaves the person signed out when the API refuses the name', async () => {
        const session = TestBed.inject(Session);

        const signingIn = session.signInByName('');
        TestBed.inject(HttpTestingController)
            .expectOne(DEVELOPMENT)
            .flush({ errors: { name: ['required'] } }, { status: 400, statusText: 'Bad Request' });

        await expect(signingIn).rejects.toMatchObject({ status: 400 });
        expect(session.state()).toEqual({ state: 'unknown' });
    });
});

describe('roles', () => {
    beforeEach(() => {
        navigation.visited = [];
        TestBed.configureTestingModule({
            providers: [
                provideHttpClient(),
                provideHttpClientTesting(),
                provideRouter([
                    { path: 'sign-in', children: [] },
                    { path: 'no-access', children: [] },
                    { path: 'admin', canActivate: [roleGuard('admin', 'owner')], children: [] },
                ]),
                provideSession({ url: SESSION, signInPath: '/sign-in', noAccessPath: '/no-access', loadOnStart: false }),
                { provide: PLATFORM_ID, useValue: 'browser' },
                { provide: BrowserNavigation, useValue: navigation },
            ],
        });
    });

    it('opens a route for a person with any of its roles, which the session keeps from the API', async () => {
        const router = TestBed.inject(Router);

        const opening = router.navigateByUrl('/admin');
        await settle();
        TestBed.inject(HttpTestingController)
            .expectOne(SESSION)
            .flush({ name: 'ada', roles: ['owner', 'reader'] });

        expect(await opening).toBe(true);
        expect(router.url).toBe('/admin');
        const session = TestBed.inject(Session);
        expect(session.hasRole('owner')).toBe(true);
        expect(session.hasRole('admin')).toBe(false);
    });

    it('sends a signed-in person without the role to the no-access page', async () => {
        const router = TestBed.inject(Router);

        const opening = router.navigateByUrl('/admin');
        await settle();
        TestBed.inject(HttpTestingController).expectOne(SESSION).flush({ name: 'bob' });
        await opening;

        expect(router.url).toBe('/no-access');
        expect(TestBed.inject(Session).state()).toEqual({ state: 'signedIn', name: 'bob', roles: [], details: null });
    });

    it('sends a person who is not signed in to sign in and come back', async () => {
        const router = TestBed.inject(Router);

        const opening = router.navigateByUrl('/admin');
        await settle();
        TestBed.inject(HttpTestingController).expectOne(SESSION).flush(null, { status: 401, statusText: 'Unauthorized' });
        await opening;

        expect(router.url).toBe('/sign-in?next=%2Fadmin');
        expect(TestBed.inject(Session).hasRole('admin')).toBe(false);
    });

    it('refuses a guard with no role, which would open the route to no one', () => {
        expect(() => roleGuard()).toThrow('at least one role');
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

function signInHere(name: string, roles: readonly string[]): void {
    TestBed.inject(SessionStore).change({ state: 'signedIn', name, roles, details: null });
}
