/** How a table is ordered: by which column, and which way. */
export interface SortOrder<K extends string = string> {
    readonly by: K;
    readonly descending: boolean;
}

/**
 * The order after a column's heading is clicked: the other way on the column already sorted by, else that column,
 * starting the way `firstDescending` says for it, such as figures largest first and names from A.
 */
export function nextOrder<K extends string>(
    current: SortOrder<K>,
    by: K,
    firstDescending: (column: K) => boolean = () => true,
): SortOrder<K> {
    return by === current.by ? { by, descending: !current.descending } : { by, descending: firstDescending(by) };
}

/**
 * Rows in the order given, by the value `valueOf` reads from each for the column: text as the locale orders it, with
 * numbers in it by size, numbers by size, and a row with no value last whichever way the table runs. Rows that tie keep
 * the order they came in.
 */
export function sortRows<T, K extends string>(
    rows: readonly T[],
    order: SortOrder<K>,
    valueOf: (row: T, column: K) => string | number | null,
    locale: string,
): T[] {
    const texts = new Intl.Collator(locale, { numeric: true });
    const direction = order.descending ? -1 : 1;

    return rows
        .map((row, index) => ({ row, index, value: valueOf(row, order.by) }))
        .sort((a, b) => {
            if (a.value === null || b.value === null) {
                return a.value === b.value ? a.index - b.index : a.value === null ? 1 : -1;
            }
            const compared =
                typeof a.value === 'number' && typeof b.value === 'number'
                    ? a.value - b.value
                    : texts.compare(String(a.value), String(b.value));
            return direction * compared || a.index - b.index;
        })
        .map(({ row }) => row);
}

/**
 * An order as an address keeps it: the column, with a `-` before it for descending, or null for the order the table
 * starts in, so the address stays short.
 */
export function sortParamOf<K extends string>(order: SortOrder<K>, start: K, startDescending = false): string | null {
    if (order.by === start && order.descending === startDescending) {
        return null;
    }
    return order.descending ? `-${order.by}` : order.by;
}

/** The order an address keeps, as {@link sortParamOf} wrote it; the order the table starts in when none can be read. */
export function sortOrderFrom<K extends string>(
    param: string | null,
    columns: readonly K[],
    start: K,
    startDescending = false,
): SortOrder<K> {
    const descending = param?.startsWith('-') ?? false;
    const name = descending ? param?.slice(1) : param;
    const by = columns.find((column) => column === name);
    return by === undefined ? { by: start, descending: startDescending } : { by, descending };
}
