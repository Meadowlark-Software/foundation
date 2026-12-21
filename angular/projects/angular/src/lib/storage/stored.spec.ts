import { afterEach, describe, expect, it, vi } from 'vitest';
import { readStored, writeStored } from './stored';

const blocked = (): Storage => {
    throw new DOMException('The operation is insecure.', 'SecurityError');
};

describe('stored text', () => {
    afterEach(() => {
        localStorage.clear();
        vi.restoreAllMocks();
    });

    it('stores, reads and removes text under a key', () => {
        expect(writeStored(() => localStorage, 'theme', 'dark')).toBe(true);
        expect(readStored(() => localStorage, 'theme')).toBe('dark');

        writeStored(() => localStorage, 'theme', null);

        expect(readStored(() => localStorage, 'theme')).toBeNull();
    });

    it('reads nothing and stores nothing when storage is blocked or missing', () => {
        expect(readStored(blocked, 'theme')).toBeNull();
        expect(writeStored(blocked, 'theme', 'dark')).toBe(false);
        expect(writeStored(() => undefined, 'theme', 'dark')).toBe(false);
    });

    it('says it stored nothing when storage is full', () => {
        vi.spyOn(Storage.prototype, 'setItem').mockImplementation(() => {
            throw new DOMException('Quota exceeded', 'QuotaExceededError');
        });

        expect(writeStored(() => localStorage, 'theme', 'dark')).toBe(false);
    });
});
