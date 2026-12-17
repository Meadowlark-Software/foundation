import { isOwnPlace } from '../navigation/own-place';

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

/** Stores `place` in the tab's session storage; if storage is blocked, the sign-in returns home. */
export function keepPlaceAfterSignIn(window: Window | null, place: string): void {
    try {
        window?.sessionStorage.setItem(NEXT_KEY, place);
    } catch {
        // Storage blocked: the sign-in comes back home.
    }
}

/** Returns and removes the stored place, or `/` if there is none, it is on another site, or storage is blocked. */
export function takePlaceAfterSignIn(window: Window | null): string {
    try {
        const storage = window?.sessionStorage;
        const next = storage?.getItem(NEXT_KEY) ?? null;
        storage?.removeItem(NEXT_KEY);
        return placeAfterSignIn(next);
    } catch {
        return '/';
    }
}

/** The path of a place, without its query or fragment. */
export function pathOf(place: string): string {
    return place.split(/[?#]/u, 1)[0] ?? place;
}

/** Whether `url` is `endpoint` or under it, both resolved against `base`. */
export function isUnder(url: string, endpoint: string, base: string): boolean {
    const asked = URL.parse(url, base);
    const under = URL.parse(endpoint, base);
    if (asked === null || under === null) {
        return false;
    }

    const root = under.pathname.replace(/\/+$/u, '');
    return asked.origin === under.origin && (asked.pathname === root || asked.pathname.startsWith(`${root}/`));
}
