import { DOCUMENT } from '@angular/common';
import type { HttpInterceptorFn } from '@angular/common/http';
import { HttpErrorResponse } from '@angular/common/http';
import { inject } from '@angular/core';
import { Router } from '@angular/router';
import { tap } from 'rxjs';
import { SessionPages } from './session-pages';
import { urlOf } from './sign-in-place';

/**
 * Sends the user to the sign-in page, which returns to the current page, when a request to this site fails with 401.
 *
 * @remarks
 * Add it with `provideHttpClient(withInterceptors([sessionInterceptor]))`, after any interceptor that rewrites the
 * address. The caller handles a 401 from another site, or from the session endpoint or any address under it.
 * Relative addresses are resolved against the page's base address.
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

/** Determines whether a request goes to the page's origin. */
function isThisSite(url: string, page: string): boolean {
    return urlOf(url, page)?.origin === new URL(page).origin;
}
