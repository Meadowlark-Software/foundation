import type { Provider } from '@angular/core';
import { Injectable, InjectionToken, effect, inject } from '@angular/core';
import { Title } from '@angular/platform-browser';
import type { RouterStateSnapshot } from '@angular/router';
import { TitleStrategy } from '@angular/router';

const APPLICATION_NAME = new InjectionToken<string>('APPLICATION_NAME');

/** Returns a page's full title, such as "Orders · Shop", or only the application's name for a page without a title. */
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
 * Provides a title strategy that sets each page's title to its route's `title` and the application's name, such as
 * "Orders · Shop".
 *
 * @remarks
 * For a route without a title, the page's title is the application's name.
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
 * Replaces the page's title with one from the page's content, such as an order's number, after it loads.
 *
 * @remarks
 * Call it in an injection context, such as the page's constructor.
 *
 * @param page - A function that returns the page's title, without the application's name, or `undefined` to leave the title unchanged.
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
