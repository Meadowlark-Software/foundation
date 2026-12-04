import fc from 'fast-check';
import { describe, expect, it } from 'vitest';
import { isOwnPlace } from './own-place';

describe('isOwnPlace', () => {
    it.each(['/', '/orders', '/orders?page=2#top'])('takes %s', (place) => {
        expect(isOwnPlace(place)).toBe(true);
    });

    it.each(['//evil.example', '/\\evil.example', '/\t/evil.example', 'https://evil.example', 'orders', '/a b'])(
        'refuses %s',
        (place) => {
            expect(isOwnPlace(place)).toBe(false);
        },
    );

    it('refuses anything a browser could read as another host', () => {
        fc.assert(
            fc.property(fc.constantFrom('//', '/\\'), fc.string(), (start, rest) => {
                expect(isOwnPlace(start + rest)).toBe(false);
            }),
            { numRuns: 200 },
        );
    });
});
