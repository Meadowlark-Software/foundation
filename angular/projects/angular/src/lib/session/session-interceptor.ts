import { DOCUMENT } from '@angular/common';
import type { HttpInterceptorFn } from '@angular/common/http';
import { HttpErrorResponse } from '@angular/common/http';
import { inject } from '@angular/core';
import { Router } from '@angular/router';
import { tap } from 'rxjs';
import { SessionPages } from './session-pages';

/**
 * Sends the person to sign in when the API answers 401 because their session has ended, to come back to where they
 * were. Only a request to this site counts, since only it carries the session; another site's 401 says nothing about
 * it, and nor does the session endpoint's own, or a sign-in's under it, which are left to whoever asked. Add it with
 * `provideHttpClient(withInterceptors([sessionInterceptor]))`.
 */
export const sessionInterceptor: HttpInterceptorFn = (request, next) => {
    const pages = inject(SessionPages);
    const router = inject(Router);
    const page = inject(DOCUMENT).location.href;
    return next(request).pipe(
        tap({
            error: (error: unknown) => {
                if (error instanceof HttpErrorResponse && error.status === 401 && isThisSite(request.url, page) && !pages.isSessionRequest(request.url)) {
                    void pages.ended(router.url);
                }
            },
        }),
    );
};

/** Whether a request goes to the site the page is on: a relative address, or an absolute one on the same origin. */
function isThisSite(url: string, page: string): boolean {
    return URL.parse(url, page)?.origin === new URL(page).origin;
}
