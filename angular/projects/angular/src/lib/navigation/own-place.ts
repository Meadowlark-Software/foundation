/**
 * Whether an address is a place in this site, to go to without leaving it: a path from its root, not one the browser
 * would read as another host (`//evil.example` or `/\evil.example`). A browser drops tabs and line breaks from an
 * address, which could turn `/\t/` into `//`, so an address with a control character or a space is refused too.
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
