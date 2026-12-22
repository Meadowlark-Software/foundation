/**
 * Returns the text stored under a key in browser storage.
 *
 * @remarks
 * Does not throw when the browser blocks storage, as it can in a private window.
 *
 * @param storage - A function that returns the storage, such as `() => localStorage`. It can throw or return `null` or `undefined`.
 * @param key - The storage key.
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
 * Stores text under a key in browser storage, or removes the key.
 *
 * @remarks
 * Does not throw when storage is full or the browser blocks it, as it can in a private window.
 *
 * @param storage - A function that returns the storage, such as `() => localStorage`. It can throw or return `null` or `undefined`.
 * @param key - The storage key.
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
