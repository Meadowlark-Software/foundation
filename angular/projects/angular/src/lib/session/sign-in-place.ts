import { isOwnPlace } from '../navigation/own-place';
import { readStored, writeStored } from '../storage/stored';

/** The session storage key of the address to return to after an external sign-in. */
const NEXT_KEY = 'meadowlark.signInNext';

/**
 * Returns the address the sign-in page navigates to after signing in.
 *
 * @param next - The sign-in page's `next` query parameter.
 * @returns `next` if it is a path on this site; otherwise, `/`.
 */
export function placeAfterSignIn(next: string | null): string {
    return next !== null && isOwnPlace(next) ? next : '/';
}

/** Stores `place` in the tab's session storage. If storage is blocked, the sign-in returns to `/`. */
export function keepPlaceAfterSignIn(window: Window | null, place: string): void {
    writeStored(() => window?.sessionStorage, NEXT_KEY, place);
}

/** Returns and removes the stored place. Returns `/` if there is none, it is on another site, or storage is blocked. */
export function takePlaceAfterSignIn(window: Window | null): string {
    const next = readStored(() => window?.sessionStorage, NEXT_KEY);
    writeStored(() => window?.sessionStorage, NEXT_KEY, null);
    return placeAfterSignIn(next);
}

/**
 * Returns the place to return to after a sign-in that started at `place`: `place` itself or, for the sign-in page, that
 * page's own `next`.
 */
export function placeToReturnTo(place: string | null, signInPath: string): string {
    const kept = placeAfterSignIn(place);
    if (pathOf(kept) !== signInPath) {
        return kept;
    }

    const query = kept.split('#', 1)[0]?.split('?')[1];
    return placeAfterSignIn(query === undefined ? null : new URLSearchParams(query).get('next'));
}

/** Returns the path of a place, without its query or fragment. */
export function pathOf(place: string): string {
    return place.split(/[?#]/u, 1)[0] ?? place;
}

/** Returns `url` resolved against `base`, or `null` if it is not valid. */
export function urlOf(url: string, base: string): URL | null {
    try {
        return new URL(url, base);
    } catch {
        return null;
    }
}

/** Determines whether `url` is `endpoint` or under it, both resolved against `base`. */
export function isUnder(url: string, endpoint: string, base: string): boolean {
    const asked = urlOf(url, base);
    const under = urlOf(endpoint, base);
    if (asked === null || under === null) {
        return false;
    }

    const root = under.pathname.replace(/\/+$/u, '');
    return asked.origin === under.origin && (asked.pathname === root || asked.pathname.startsWith(`${root}/`));
}
