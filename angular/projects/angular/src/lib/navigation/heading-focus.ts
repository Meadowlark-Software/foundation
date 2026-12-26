import { DOCUMENT } from '@angular/common';
import { Injector, afterNextRender, inject } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router } from '@angular/router';
import { filter } from 'rxjs';

/** Returns an address's path, without its query and fragment. */
function pathOf(url: string): string {
    return url.split(/[?#]/u, 1)[0] ?? url;
}

/**
 * Moves the focus to the new page's heading after each navigation, so that a screen reader announces the page.
 *
 * @remarks
 * Call it in the constructor of the component that holds the router outlet. The heading is the first `h1` in the `main`
 * element, or `main` itself if the page has none yet, such as while it loads. The page does not scroll to it.
 *
 * The focus stays where it is on the first page, which the browser announces, and when only the query or the fragment
 * changes, such as for a filter.
 *
 * @param onNewPage - A function called before the focus moves, such as to scroll an element that holds the page to its top.
 */
export function focusHeadingOnNavigation(onNewPage?: () => void): void {
    const document = inject(DOCUMENT);
    const injector = inject(Injector);
    const router = inject(Router);
    let shown = router.navigated ? pathOf(router.url) : null;

    const focusHeading = (): void => {
        onNewPage?.();
        const main = document.querySelector('main');
        const target = main?.querySelector('h1') ?? main;
        if (target === null) {
            return;
        }

        // Neither element takes the focus from a script without a tab index. This one adds no stop for the Tab key.
        if (!target.hasAttribute('tabindex')) {
            target.tabIndex = -1;
        }
        target.focus({ preventScroll: true });
    };

    router.events
        .pipe(
            filter((event) => event instanceof NavigationEnd),
            takeUntilDestroyed(),
        )
        .subscribe((event) => {
            const path = pathOf(event.urlAfterRedirects);
            const isNewPage = shown !== null && path !== shown;
            shown = path;
            if (isNewPage) {
                afterNextRender(focusHeading, { injector });
            }
        });
}
