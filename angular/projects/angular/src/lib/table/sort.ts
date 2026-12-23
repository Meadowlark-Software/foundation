/** Represents a table's sort order. */
export interface SortOrder<K extends string = string> {
    /** The column to sort by. */
    readonly by: K;
    /** Whether the order is descending. */
    readonly descending: boolean;
}

/**
 * Returns the sort order after a column's heading is clicked.
 *
 * @param current - The current sort order.
 * @param by - The column that was clicked.
 * @param firstDescending - A function that determines whether a column starts in descending order. By default, every column does.
 * @returns The reverse of the current order if `by` is its column; otherwise, `by` in its starting direction.
 */
export function nextOrder<K extends string>(current: SortOrder<K>, by: K, firstDescending: (column: K) => boolean = () => true): SortOrder<K> {
    return by === current.by ? { by, descending: !current.descending } : { by, descending: firstDescending(by) };
}

/**
 * Sorts rows by a column.
 *
 * @remarks
 * Text is compared in the locale's order, and numbers, including those within text, by value. Rows with a `null` value
 * come last in either direction. The sort is stable.
 *
 * Use it only for a table that holds every row. For rows loaded a page at a time with {@link pagedLoadable}, the API
 * sorts the rows.
 *
 * @param rows - The rows to sort.
 * @param order - The sort order.
 * @param valueOf - A function that returns a row's value in a column.
 * @param locale - The locale to compare text in.
 * @returns A new array of the sorted rows.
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
            const compared = typeof a.value === 'number' && typeof b.value === 'number' ? a.value - b.value : texts.compare(String(a.value), String(b.value));
            const ordered = direction * compared;
            return ordered === 0 || Number.isNaN(ordered) ? a.index - b.index : ordered;
        })
        .map(({ row }) => row);
}

/**
 * Returns the query parameter value for a sort order.
 *
 * @param order - The sort order.
 * @param start - The column the table starts sorted by.
 * @param startDescending - Whether the table starts in descending order.
 * @returns The column, prefixed with `-` if descending, or `null` for the starting order.
 */
export function sortParamOf<K extends string>(order: SortOrder<K>, start: K, startDescending = false): string | null {
    if (order.by === start && order.descending === startDescending) {
        return null;
    }
    return order.descending ? `-${order.by}` : order.by;
}

/**
 * Returns the sort order for a query parameter value from {@link sortParamOf}.
 *
 * @param param - The query parameter value.
 * @param columns - The table's sortable columns.
 * @param start - The column the table starts sorted by.
 * @param startDescending - Whether the table starts in descending order.
 * @returns The sort order, or the starting order if `param` is `null` or names no column in `columns`.
 */
export function sortOrderFrom<K extends string>(param: string | null, columns: readonly K[], start: K, startDescending = false): SortOrder<K> {
    const descending = param?.startsWith('-') ?? false;
    const name = descending ? param?.slice(1) : param;
    const by = columns.find((column) => column === name);
    return by === undefined ? { by: start, descending: startDescending } : { by, descending };
}
