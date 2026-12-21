/**
 * Returns the text a browser storage holds under a key.
 *
 * @remarks
 * A browser can block storage, as some private windows do; then nothing is read.
 *
 * @param storage - A function that returns the storage, such as `() => localStorage`; it may throw or return nothing.
 * @param key - The key.
 * @returns The text, or `null` if there is none or the storage cannot be read.
 */
export function readStored(storage: () => Storage | null | undefined, key: string): string | null {
    try {
        return storage()?.getItem(key) ?? null;
    } catch {
        return null;
    }
}

/**
 * Stores text in a browser storage under a key, or removes the key.
 *
 * @remarks
 * A browser can block storage or have it full; then nothing is stored, and the choice lasts only as long as the page.
 *
 * @param storage - A function that returns the storage, such as `() => localStorage`; it may throw or return nothing.
 * @param key - The key.
 * @param value - The text to store, or `null` to remove the key.
 * @returns `true` if the storage was changed; otherwise, `false`.
 */
export function writeStored(storage: () => Storage | null | undefined, key: string, value: string | null): boolean {
    try {
        const store = storage();
        if (store === null || store === undefined) {
            return false;
        }
        if (value === null) {
            store.removeItem(key);
        } else {
            store.setItem(key, value);
        }
        return true;
    } catch {
        return false;
    }
}
