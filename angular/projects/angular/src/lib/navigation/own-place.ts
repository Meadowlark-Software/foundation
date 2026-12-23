/**
 * Determines whether an address is a root-relative path on this site.
 *
 * @remarks
 * Returns `false` for an address that a browser resolves to another host, such as `//evil.example` or `/\evil.example`,
 * and for one that contains a control character or a space.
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
