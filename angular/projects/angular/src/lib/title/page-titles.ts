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
 * Names each tab after its route's `title` and the application, such as "Orders · Shop", so tabs and history entries
 * can be told apart; a route with no title is the application's name alone. Pass the name as a message, in the app's
 * language.
 */
export function providePageTitles(applicationName: string): Provider[] {
    return [
        { provide: APPLICATION_NAME, useValue: applicationName },
        { provide: TitleStrategy, useClass: PageTitleStrategy },
    ];
}

/**
 * Names the tab after what a page shows once it has loaded, such as an order's number, in place of the route's title,
 * which is all that is known while it loads. Call it from the page's constructor; undefined leaves the route's title.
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
