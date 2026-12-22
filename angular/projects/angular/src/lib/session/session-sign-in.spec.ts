import { SessionStore } from './session-store';
import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { PLATFORM_ID } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { firstValueFrom, of } from 'rxjs';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { BrowserNavigation } from '../navigation/browser-navigation';
import { Session, provideSession } from './session';
import { roleGuard, signedInGuard } from './session-guards';
import { sessionInterceptor } from './session-interceptor';

const SESSION = '/api/session';

/** Where the session sent the browser, in place of leaving the test's page. */
const navigation = {
    visited: [] as string[],
    place: '/',
    goTo(url: string): void {
        navigation.visited.push(url);
    },
    currentPlace(): string {
        return navigation.place;
    },
};

function setUp(options: { readonly platform?: string; readonly loadOnStart?: boolean } = {}): void {
    navigation.visited = [];
    navigation.place = '/';
    sessionStorage.clear();
    TestBed.configureTestingModule({
        providers: [
            provideHttpClient(withInterceptors([sessionInterceptor])),
            provideHttpClientTesting(),
            provideRouter([
                { path: 'sign-in', children: [] },
                { path: 'callback', children: [] },
                { path: 'admin', canActivate: [roleGuard('admin')], children: [] },
                { path: '**', canActivate: [signedInGuard], children: [] },
            ]),
            provideSession({ url: SESSION, signInPath: '/sign-in', ...(options.loadOnStart === undefined ? {} : { loadOnStart: options.loadOnStart }) }),
            { provide: PLATFORM_ID, useValue: options.platform ?? 'browser' },
            { provide: BrowserNavigation, useValue: navigation },
        ],
    });
}

/** Lets a pending promise reach its next request. */
function settle(): Promise<void> {
    return new Promise((resolve) => setTimeout(resolve));
}

/** A promise and the means to settle it, for a call to the app's own sign-in that the test answers. */
function deferred<T>(): { readonly promise: Promise<T>; resolve: (value: T) => void; reject: (reason: unknown) => void } {
    let resolve: (value: T) => void = () => undefined;
    let reject: (reason: unknown) => void = () => undefined;
    const promise = new Promise<T>((onResolve, onReject) => {
        resolve = onResolve;
        reject = onReject;
    });
    return { promise, resolve, reject };
}

describe('loading the session on start', () => {
    it('asks the API who is signed in as the app starts in the browser', () => {
        setUp();
        const session = TestBed.inject(Session);

        TestBed.inject(HttpTestingController)
            .expectOne(SESSION)
            .flush({ name: 'ada', roles: ['admin'] });

        return expect(session.known()).resolves.toEqual({ state: 'signedIn', name: 'ada', roles: ['admin'], details: null });
    });

    it('leaves the state unknown when the API fails, for the first guard to ask again', async () => {
        setUp();
        const session = TestBed.inject(Session);
        const http = TestBed.inject(HttpTestingController);

        http.expectOne(SESSION).flush(null, { status: 503, statusText: 'Service Unavailable' });
        await settle();
        expect(session.state()).toEqual({ state: 'unknown' });

        const opening = TestBed.inject(Router).navigateByUrl('/orders');
        await settle();
        http.expectOne(SESSION).flush({ name: 'ada' });
        expect(await opening).toBe(true);
    });

    it('does not ask on the server, or when the app says not to', () => {
        setUp({ platform: 'server' });
        TestBed.inject(Session);
        TestBed.inject(HttpTestingController).verify();

        TestBed.resetTestingModule();
        setUp({ loadOnStart: false });
        TestBed.inject(Session);
        TestBed.inject(HttpTestingController).verify();
    });
});

describe('Session.refresh', () => {
    beforeEach(() => {
        setUp({ loadOnStart: false });
    });

    it('shares one request among calls made together', async () => {
        const session = TestBed.inject(Session);

        const first = session.refresh();
        const second = session.refresh();
        TestBed.inject(HttpTestingController).expectOne(SESSION).flush({ name: 'ada' });

        expect(await first).toEqual(await second);
    });

    it('drops an answer asked for before a sign-in here, so it cannot undo it', async () => {
        const session = TestBed.inject(Session);

        const asked = session.refresh();
        signInHere('ada', ['admin']);
        TestBed.inject(HttpTestingController).expectOne(SESSION).flush(null, { status: 401, statusText: 'Unauthorized' });

        expect(await asked).toEqual({ state: 'signedIn', name: 'ada', roles: ['admin'], details: null });
    });
});

describe("Session leaving for the app's own sign-in", () => {
    beforeEach(() => {
        setUp({ loadOnStart: false });
    });

    it('sends the browser where the sign-in answers, and keeps the place to come back to for this tab', async () => {
        const session = TestBed.inject(Session);

        await session.leaveToSignIn(() => of('https://login.example/authorize?state=1'), '/orders/17?tab=lines');

        expect(navigation.visited).toEqual(['https://login.example/authorize?state=1']);
        expect(session.takePlaceAfterSignIn()).toBe('/orders/17?tab=lines');
        expect(session.takePlaceAfterSignIn()).toBe('/');
    });

    it('returns from the sign-in page to the place that page was to return to, not to itself', async () => {
        const session = TestBed.inject(Session);

        await session.leaveToSignIn(() => of('https://login.example/authorize'), '/sign-in?next=%2Forders%2F17');
        expect(session.takePlaceAfterSignIn()).toBe('/orders/17');

        window.dispatchEvent(new Event('pageshow'));
        await session.leaveToSignIn(() => of('https://login.example/authorize'), '/sign-in?next=%2F%2Fevil.example');
        expect(session.takePlaceAfterSignIn()).toBe('/');
    });

    it('starts once when asked twice, since a second start would replace the first', async () => {
        const session = TestBed.inject(Session);
        const answer = deferred<string>();
        let starts = 0;
        const start = (): Promise<string> => {
            starts++;
            return answer.promise;
        };

        const first = session.leaveToSignIn(start, null);
        const second = session.leaveToSignIn(start, null);
        answer.resolve('https://login.example/authorize');
        await Promise.all([first, second]);

        expect(starts).toBe(1);
        expect(navigation.visited).toEqual(['https://login.example/authorize']);
    });

    it('stays when the sign-in cannot start, and can be asked again', async () => {
        const session = TestBed.inject(Session);

        await expect(session.leaveToSignIn(() => Promise.reject(new Error('down')), '/orders')).rejects.toThrow('down');
        expect(navigation.visited).toEqual([]);
        expect(session.takePlaceAfterSignIn()).toBe('/');

        await session.leaveToSignIn(() => Promise.resolve('https://login.example/authorize'), '/orders');
        expect(navigation.visited).toEqual(['https://login.example/authorize']);
    });

    it('can be asked again after a start that throws at once', async () => {
        const session = TestBed.inject(Session);

        await expect(
            session.leaveToSignIn(() => {
                throw new Error('no client');
            }, null),
        ).rejects.toThrow('no client');
        await session.leaveToSignIn(() => of('https://login.example/authorize'), null);

        expect(navigation.visited).toEqual(['https://login.example/authorize']);
    });

    it('starts nothing more once the browser is leaving, until the page is shown again', async () => {
        const session = TestBed.inject(Session);
        let starts = 0;
        const start = (): Promise<string> => {
            starts++;
            return Promise.resolve('https://login.example/authorize');
        };

        await session.leaveToSignIn(start, '/orders');
        await session.leaveToSignIn(start, '/elsewhere');
        expect(starts).toBe(1);
        expect(session.takePlaceAfterSignIn()).toBe('/orders');

        window.dispatchEvent(new Event('pageshow'));
        await session.leaveToSignIn(start, null);
        expect(starts).toBe(2);
    });

    it('comes back home when the tab cannot keep the place', async () => {
        const session = TestBed.inject(Session);
        const setItem = vi.spyOn(Storage.prototype, 'setItem').mockImplementation(() => {
            throw new Error('blocked');
        });
        await session.leaveToSignIn(() => of('https://login.example/authorize'), '/orders');
        setItem.mockRestore();
        expect(navigation.visited).toEqual(['https://login.example/authorize']);

        sessionStorage.setItem('meadowlark.signInNext', '/orders');
        const getItem = vi.spyOn(Storage.prototype, 'getItem').mockImplementation(() => {
            throw new Error('blocked');
        });
        expect(session.takePlaceAfterSignIn()).toBe('/');
        getItem.mockRestore();
    });

    it('never comes back to the place a sign-in finished on, whose code is used', async () => {
        const session = TestBed.inject(Session);
        navigation.place = '/callback?code=used&state=1';
        sessionStorage.setItem('meadowlark.signInNext', '/callback?code=older');

        const finishing = session.finishSignIn(() => Promise.reject(new Error('refused')));
        await settle();
        TestBed.inject(HttpTestingController).expectOne(SESSION).flush(null, { status: 401, statusText: 'Unauthorized' });
        await expect(finishing).rejects.toThrow('refused');
        expect(session.takePlaceAfterSignIn()).toBe('/');

        await session.leaveToSignIn(() => of('https://login.example/authorize'), '/callback?code=used&state=1');
        expect(session.takePlaceAfterSignIn()).toBe('/');
    });

    it.each([['//evil.example'], ['https://evil.example'], ['/\\evil.example'], ['/\t/evil.example'], ['/\n/evil.example'], [null]])(
        'comes back home, never to %j',
        async (next) => {
            const session = TestBed.inject(Session);

            await session.leaveToSignIn(() => of('https://login.example/authorize'), next);

            expect(session.takePlaceAfterSignIn()).toBe('/');
        },
    );
});

describe("Session finishing the app's own sign-in", () => {
    beforeEach(() => {
        setUp({ loadOnStart: false });
    });

    it('gives back what the sign-in answered, and learns the name and roles from the API', async () => {
        const session = TestBed.inject(Session);
        const answer = deferred<{ readonly id: number }>();

        const finishing = session.finishSignIn(() => answer.promise);
        expect(session.signingIn()).toBe(true);
        answer.resolve({ id: 7 });
        await settle();
        TestBed.inject(HttpTestingController)
            .expectOne(SESSION)
            .flush({ name: '7', roles: ['member'] });

        expect(await finishing).toEqual({ id: 7 });
        expect(session.state()).toEqual({ state: 'signedIn', name: '7', roles: ['member'], details: null });
        expect(session.signingIn()).toBe(false);
    });

    it('asks the API again when the sign-in fails, since a person already signed in may still be, and rejects', async () => {
        const session = TestBed.inject(Session);
        signInHere('7', ['member']);

        const finishing = session.finishSignIn(() => Promise.reject(new Error('refused')));
        await settle();
        TestBed.inject(HttpTestingController)
            .expectOne(SESSION)
            .flush({ name: '7', roles: ['member'] });

        await expect(finishing).rejects.toThrow('refused');
        expect(session.state()).toEqual({ state: 'signedIn', name: '7', roles: ['member'], details: null });
        expect(session.signingIn()).toBe(false);
    });

    it('drops the answer the app asked for on start, which came from before the sign-in', async () => {
        const session = TestBed.inject(Session);
        const http = TestBed.inject(HttpTestingController);
        const answer = deferred<null>();

        const onStart = session.refresh();
        const finishing = session.finishSignIn(() => answer.promise);
        http.expectOne(SESSION).flush(null, { status: 401, statusText: 'Unauthorized' });
        await onStart;
        expect(session.state()).toEqual({ state: 'unknown' });

        answer.resolve(null);
        await settle();
        http.expectOne(SESSION).flush({ name: 'ada' });
        await finishing;
        expect(session.state()).toEqual({ state: 'signedIn', name: 'ada', roles: [], details: null });
    });

    it('leaves the state unknown when the API cannot say who signed in, for the guard to ask again', async () => {
        const session = TestBed.inject(Session);

        const finishing = session.finishSignIn(() => of(null));
        await settle();
        TestBed.inject(HttpTestingController).expectOne(SESSION).flush(null, { status: 503, statusText: 'Service Unavailable' });

        await expect(finishing).resolves.toBeNull();
        expect(session.state()).toEqual({ state: 'unknown' });
    });

    it('holds a guarded page until the sign-in has finished', async () => {
        const session = TestBed.inject(Session);
        const http = TestBed.inject(HttpTestingController);
        const answer = deferred<null>();

        const finishing = session.finishSignIn(() => answer.promise);
        const opening = TestBed.inject(Router).navigateByUrl('/orders');
        await settle();
        http.expectNone(SESSION);

        answer.resolve(null);
        await settle();
        http.expectOne(SESSION).flush({ name: 'ada' });
        await finishing;

        expect(await opening).toBe(true);
        http.verify();
    });
});

describe('the guards and a sign-in that begins while they ask', () => {
    beforeEach(() => {
        setUp({ loadOnStart: false });
    });

    it.each([['/orders'], ['/admin']])('hold %s until the sign-in has finished, not taking the dropped answer as signed out', async (page) => {
        const session = TestBed.inject(Session);
        const http = TestBed.inject(HttpTestingController);
        const answer = deferred<null>();

        const opening = TestBed.inject(Router).navigateByUrl(page);
        await settle();
        const asked = http.expectOne(SESSION);
        const finishing = session.finishSignIn(() => answer.promise);
        asked.flush(null, { status: 401, statusText: 'Unauthorized' });
        await settle();

        answer.resolve(null);
        await settle();
        http.expectOne(SESSION).flush({ name: 'ada', roles: ['admin'] });
        await finishing;

        expect(await opening).toBe(true);
        expect(TestBed.inject(Router).url).toBe(page);
        http.verify();
    });

    it('sends a person to sign in from a role guard once the sign-in has failed', async () => {
        const session = TestBed.inject(Session);
        const http = TestBed.inject(HttpTestingController);
        const answer = deferred<null>();

        const finishing = session.finishSignIn(() => answer.promise);
        const opening = TestBed.inject(Router).navigateByUrl('/admin');
        await settle();
        http.expectNone(SESSION);
        answer.reject(new Error('refused'));
        await settle();
        http.expectOne(SESSION).flush(null, { status: 401, statusText: 'Unauthorized' });
        await expect(finishing).rejects.toThrow('refused');
        await opening;

        expect(TestBed.inject(Router).url).toBe('/sign-in?next=%2Fadmin');
    });
});

describe('Session.signOut and an answer asked for before it', () => {
    beforeEach(() => {
        setUp({ loadOnStart: false });
    });

    it('drops the answer, so the person stays signed out', async () => {
        const session = TestBed.inject(Session);
        const http = TestBed.inject(HttpTestingController);
        signInHere('ada', []);

        const asked = session.refresh();
        const signingOut = session.signOut();
        http.expectOne({ method: 'DELETE', url: SESSION }).flush(null, { status: 204, statusText: 'No Content' });
        await signingOut;
        http.expectOne({ method: 'GET', url: SESSION }).flush({ name: 'ada' });

        expect(await asked).toEqual({ state: 'signedOut' });
        expect(session.state()).toEqual({ state: 'signedOut' });
    });
});

describe('sessionInterceptor and sign-ins under the session', () => {
    beforeEach(() => {
        setUp({ loadOnStart: false });
    });

    it("leaves a sign-in's 401 under the session to whoever asked", async () => {
        const router = TestBed.inject(Router);
        await router.navigateByUrl('/callback');

        const callback = firstValueFrom(TestBed.inject(HttpClient).post(`${SESSION}/callback?x=1`, {}));
        TestBed.inject(HttpTestingController).expectOne(`${SESSION}/callback?x=1`).flush(null, { status: 401, statusText: 'Unauthorized' });

        await expect(callback).rejects.toMatchObject({ status: 401 });
        await settle();
        expect(router.url).toBe('/callback');
    });

    it.each([['api/session/callback'], [new URL('/api/session/callback', document.baseURI).href]])(
        'counts %s as under the session, however it is written',
        async (url) => {
            const router = TestBed.inject(Router);
            await router.navigateByUrl('/callback');

            const callback = firstValueFrom(TestBed.inject(HttpClient).post(url, {}));
            TestBed.inject(HttpTestingController).expectOne(url).flush(null, { status: 401, statusText: 'Unauthorized' });

            await expect(callback).rejects.toMatchObject({ status: 401 });
            await settle();
            expect(router.url).toBe('/callback');
        },
    );

    it('still sends the person to sign in for a 401 from an address that only starts like the session', async () => {
        const router = TestBed.inject(Router);
        await router.navigateByUrl('/callback');
        signInHere('ada', []);

        const sessions = firstValueFrom(TestBed.inject(HttpClient).get('/api/sessions'));
        TestBed.inject(HttpTestingController).expectOne('/api/sessions').flush(null, { status: 401, statusText: 'Unauthorized' });

        await expect(sessions).rejects.toMatchObject({ status: 401 });
        await settle();
        expect(router.url).toBe('/sign-in?next=%2Fcallback');
    });
});

function signInHere(name: string, roles: readonly string[]): void {
    TestBed.inject(SessionStore).change({ state: 'signedIn', name, roles, details: null });
}
