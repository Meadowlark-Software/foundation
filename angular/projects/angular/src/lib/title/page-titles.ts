import type { Provider } from '@angular/core';
import { Injectable, InjectionToken, effect, inject } from '@angular/core';
import { Title } from '@angular/platform-browser';
import type { RouterStateSnapshot } from '@angular/router';
import { TitleStrategy } from '@angular/router';

const APPLICATION_NAME = new InjectionToken<string>('The application name page titles end with');

/** A page's title, such as "Orders · Shop", or the application's name alone for a page with none. */
function pageTitle(page: string | undefined, applicationName: string): string {
    return page === undefined || page === '' ? applicationName : `${page} · ${applicationName}`;
}

@Injectable()
class PageTitleStrategy extends TitleStrategy {
    private readonly title = inject(Title);
    private readonly applicationName = inject(APPLICATION_NAME);

    override updateTitle(snapshot: RouterStateSnapshot): void {
        this.title.setTitle(pageTitle(this.buildTitle(snapshot), this.applicationName));
    }
}

/**
 * Provides a title strategy that titles each page with its route's `title` and the application's name, such as
 * "Orders · Shop".
 *
 * @remarks
 * A route with no title shows the application's name alone.
 *
 * @param applicationName - The application's name, in the app's language.
 * @returns The providers to add to the app's configuration.
 */
export function providePageTitles(applicationName: string): Provider[] {
    return [
        { provide: APPLICATION_NAME, useValue: applicationName },
        { provide: TitleStrategy, useClass: PageTitleStrategy },
    ];
}

/**
 * Replaces the page's title with one from the page's content once it has loaded, such as an order's number.
 *
 * @remarks
 * Call it in an injection context, such as the page's constructor.
 *
 * @param page - A function that returns the page's title, or `undefined` to keep the route's title.
 */
export function namePageAfter(page: () => string | undefined): void {
    const title = inject(Title);
    const applicationName = inject(APPLICATION_NAME);
    effect(() => {
        const name = page();
        if (name !== undefined) {
            title.setTitle(pageTitle(name, applicationName));
        }
    });
}
