/**
 * Determines whether an address is a root-relative path on this site.
 *
 * @remarks
 * An address the browser would read as another host, such as `//evil.example` or `/\evil.example`, or one with a
 * control character or space, is not.
 *
 * @param place - The address to check.
 * @returns `true` if `place` is a path on this site; otherwise, `false`.
 */
export function isOwnPlace(place: string): boolean {
    return place.startsWith('/') && !place.startsWith('//') && !place.startsWith('/\\') && !hasControlOrSpace(place);
}

function hasControlOrSpace(text: string): boolean {
    for (let i = 0; i < text.length; i++) {
        const code = text.charCodeAt(i);
        if (code <= 0x20 || code === 0x7f) {
            return true;
        }
    }
    return false;
}
