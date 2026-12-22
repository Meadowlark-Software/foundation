/** The cookie `AddOpenIdSignIn` in `Meadowlark.Foundation.Web.SignIn` sets when a sign-in through the provider fails. */
const COOKIE = 'sign-in-failed';

/**
 * Determines whether the browser has just returned from a failed sign-in, and deletes the cookie that says so.
 *
 * @param document - The page's document.
 * @returns `true` if the cookie was set; otherwise, `false`.
 */
export function takeSignInFailure(document: Document): boolean {
    const failed = document.cookie.split('; ').some((cookie) => cookie.startsWith(`${COOKIE}=`));
    if (failed) {
        document.cookie = `${COOKIE}=; Path=/; Max-Age=0; SameSite=Lax`;
    }

    return failed;
}
