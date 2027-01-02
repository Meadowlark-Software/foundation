import * as fc from 'fast-check';
import { describe, expect, it } from 'vitest';
import { isOwnPlace } from './own-place';

// contract.spec.ts checks single places, which the API takes and refuses too.
describe('isOwnPlace', () => {
    it('refuses anything a browser could read as another host', async () => {
        await fc.assert(
            fc.property(fc.constantFrom('//', '/\\'), fc.string(), (start, rest) => {
                expect(isOwnPlace(start + rest)).toBe(false);
            }),
            { numRuns: 200 },
        );
    });
});
