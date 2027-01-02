import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { Session, roleGuard, sessionInterceptor, signedInGuard } from '@meadowlark-software/angular';
import { afterEach, describe, expect, it } from 'vitest';
import type { FakeUser } from './fake-session';
import { provideFakeSession } from './fake-session';

function setUp(user: FakeUser | 'signedOut', settings?: Parameters<typeof provideFakeSession>[1]): void {
    TestBed.configureTestingModule({
        providers: [
            provideHttpClient(withInterceptors([sessionInterceptor])),
            provideHttpClientTesting(),
            provideRouter([
                { path: 'sign-in', children: [] },
                { path: 'log-in', children: [] },
                { path: 'orders', canActivate: [signedInGuard], children: [] },
                { path: 'admin', canActivate: [roleGuard('admin')], children: [] },
            ]),
            provideFakeSession(user, settings),
        ],
    });
}

describe('provideFakeSession', () => {
    afterEach(() => {
        TestBed.inject(HttpTestingController).verify();
    });

    it('signs a user in with no request', () => {
        setUp({ name: 'Ada', roles: ['admin'], details: { personId: 7 } });

        const session = TestBed.inject(Session);

        expect(session.state()).toEqual({ state: 'signedIn', name: 'Ada', roles: ['admin'], details: { personId: 7 } });
        expect(session.hasRole('admin')).toBe(true);
    });

    it('gives a user with nothing set what the API gives one with no name, roles, or details', () => {
        setUp({});

        expect(TestBed.inject(Session).state()).toEqual({ state: 'signedIn', name: null, roles: [], details: null });
    });

    it('lets the guards decide as they do in the app', async () => {
        setUp({ name: 'Ada', roles: ['admin'] });

        await TestBed.inject(Router).navigateByUrl('/admin');

        expect(TestBed.inject(Router).url).toBe('/admin');
    });

    it('signs no one in, so a guard opens the sign-in page of the settings', async () => {
        setUp('signedOut', { signInPath: '/log-in' });

        await TestBed.inject(Router).navigateByUrl('/orders');

        expect(TestBed.inject(Session).state()).toEqual({ state: 'signedOut' });
        expect(TestBed.inject(Router).url).toBe('/log-in?next=%2Forders');
    });

    it('still signs out through the API', async () => {
        setUp({ name: 'Ada' });
        const session = TestBed.inject(Session);

        const leaving = session.signOut();
        TestBed.inject(HttpTestingController).expectOne({ method: 'DELETE', url: '/api/session' }).flush(null);
        await leaving;

        expect(session.state()).toEqual({ state: 'signedOut' });
    });
});
