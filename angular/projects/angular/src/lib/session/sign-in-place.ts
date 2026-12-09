import { isOwnPlace } from '../navigation/own-place';

/** Where `Session.leaveToSignIn` keeps the place to come back to while the browser is at another site, for this tab only. */
const NEXT_KEY = 'meadowlark-sign-in-next';

/** Where the sign-in page goes once the person is signed in: its `next`, if that is a place in this site, else home. */
export function placeAfterSignIn(next: string | null): string {
    return next !== null && isOwnPlace(next) ? next : '/';
}

/** Keeps `place` in the tab's storage while the browser is at another site; with storage blocked, the sign-in comes back home. */
export function keepPlaceAfterSignIn(window: Window | null, place: string): void {
    try {
        window?.sessionStorage.setItem(NEXT_KEY, place);
    } catch {
        // Storage blocked: the sign-in comes back home.
    }
}

/** Takes the place kept, once; home when there is none, it is not a place in this site, or storage is blocked. */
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
