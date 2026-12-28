import * as fc from 'fast-check';
import { describe, expect, it } from 'vitest';
import type { SortOrder } from './sort';
import { nextOrder, sortOrderFrom, sortParamOf, sortRows } from './sort';

interface Row {
    readonly name: string;
    readonly total: number | null;
}

const ROWS: readonly Row[] = [
    { name: 'Item 10', total: 5 },
    { name: 'item 2', total: null },
    { name: 'Item 1', total: 30 },
];
const COLUMNS = ['name', 'total'] as const;
type Column = (typeof COLUMNS)[number];

const valueOf = (row: Row, column: Column): string | number | null => row[column];

describe('nextOrder', () => {
    it('turns the column already sorted by the other way', () => {
        expect(nextOrder({ by: 'total', descending: true }, 'total')).toEqual({ by: 'total', descending: false });
    });

    it('starts a new column the way it says', () => {
        expect(nextOrder({ by: 'total', descending: true }, 'name', (column) => column === 'total')).toEqual({
            by: 'name',
            descending: false,
        });
    });
});

describe('sortRows', () => {
    it('orders text with the numbers in it by size, ignoring case', () => {
        const names = sortRows(ROWS, { by: 'name', descending: false }, valueOf, 'en').map((row) => row.name);

        expect(names).toEqual(['Item 1', 'item 2', 'Item 10']);
    });

    it('puts a row with no value last whichever way', () => {
        for (const descending of [false, true]) {
            expect(sortRows(ROWS, { by: 'total', descending }, valueOf, 'en').at(-1)?.name).toBe('item 2');
        }
    });

    it('keeps every row, and rows that tie in the order they came', async () => {
        const rows = fc.array(fc.record({ name: fc.constantFrom('a', 'b'), total: fc.option(fc.integer({ min: 0, max: 3 })) }));
        await fc.assert(
            fc.property(rows, fc.boolean(), (given, descending) => {
                const tagged = given.map((row, index) => ({ ...row, index }));

                const sorted = sortRows(tagged, { by: 'total', descending }, valueOf, 'en');

                expect([...sorted].sort((a, b) => a.index - b.index)).toEqual(tagged);
                for (let i = 1; i < sorted.length; i++) {
                    const [before, after] = [sorted[i - 1]!, sorted[i]!];
                    if (before.total === after.total) {
                        expect(before.index).toBeLessThan(after.index);
                    }
                }
            }),
            { numRuns: 200 },
        );
    });
});

describe('sortParamOf and sortOrderFrom', () => {
    it('read back every order they write', async () => {
        await fc.assert(
            fc.property(fc.constantFrom(...COLUMNS), fc.boolean(), (by, descending) => {
                const order: SortOrder<Column> = { by, descending };

                expect(sortOrderFrom(sortParamOf(order, 'name'), COLUMNS, 'name')).toEqual(order);
            }),
            { numRuns: 50 },
        );
    });

    it('keeps no parameter for the order the table starts in', () => {
        expect(sortParamOf({ by: 'name', descending: false }, 'name')).toBeNull();
    });

    it('starts the table in its own order for a parameter it cannot read', () => {
        expect(sortOrderFrom('-colour', COLUMNS, 'name')).toEqual({ by: 'name', descending: false });
    });
});
