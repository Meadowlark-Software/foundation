const SECOND = 1000;
const MINUTE = 60 * SECOND;
const HOUR = 60 * MINUTE;
const DAY = 24 * HOUR;
const MONTH = 30 * DAY;
const YEAR = 365 * DAY;

/** Specifies a unit of {@link relativeTime}. */
export type RelativeTimeUnit = 'year' | 'month' | 'day' | 'hour' | 'minute';

const units: readonly (readonly [RelativeTimeUnit, number])[] = [
    ['year', YEAR],
    ['month', MONTH],
    ['day', DAY],
    ['hour', HOUR],
    ['minute', MINUTE],
];

/** Represents the options of {@link relativeTime} and the `ago` pipe. */
export interface RelativeTimeOptions {
    /**
     * Whether to use words such as "yesterday" where the locale has them (`auto`), or always a number, such as "1 day
     * ago" (`always`).
     *
     * @defaultValue `'auto'`
     */
    readonly numeric?: 'auto' | 'always';
    /**
     * The largest unit to use, such as `day` for "400 days ago" instead of "last year".
     *
     * @defaultValue `'year'`
     */
    readonly largestUnit?: RelativeTimeUnit;
    /**
     * Whether to truncate the count of units (`trunc`), so 50 minutes is "50 minutes", or round it (`round`), so 50
     * minutes is "1 hour". The unit is the largest whose resulting count is at least 1.
     *
     * @defaultValue `'trunc'`
     */
    readonly rounding?: 'trunc' | 'round';
    /**
     * Whether to format past and future times (`either`), only past times, such as for "last seen" (`past`), or only
     * future times, such as for an estimate (`future`). A time in the excluded direction is formatted as now.
     *
     * @defaultValue `'either'`
     */
    readonly direction?: 'either' | 'past' | 'future';
    /** The text for a time less than a minute from now, such as "just now". The default is the locale's word for now. */
    readonly now?: string;
    /**
     * The text for a time that is `null`, `undefined`, or cannot be parsed, such as "never".
     *
     * @defaultValue `''`
     */
    readonly missing?: string;
    /**
     * A function that returns the text for a count of units, such as "in about 3 hours". The default is the locale's
     * `Intl.RelativeTimeFormat`.
     *
     * @param count - The signed count of units: negative in the past, positive in the future.
     * @param unit - The unit.
     * @returns The text for the time.
     */
    readonly words?: (count: number, unit: RelativeTimeUnit) => string;
}

/**
 * Formats a time relative to now, such as "now", "12 minutes ago", "yesterday", or "in 2 days".
 *
 * @remarks
 * Uses a whole number of the largest unit that fits, up to {@link RelativeTimeOptions.largestUnit}. A time less than a
 * minute from now is formatted as now.
 *
 * @param time - The time to format, as milliseconds since the epoch or an ISO 8601 string.
 * @param nowMs - The current time, in milliseconds since the epoch.
 * @param locale - The locale to format in.
 * @param options - The formatting options.
 * @returns The relative time, or {@link RelativeTimeOptions.missing} if `time` is `null`, `undefined`, or cannot be parsed.
 */
export function relativeTime(time: string | number | null | undefined, nowMs: number, locale: string, options: RelativeTimeOptions = {}): string {
    const timeMs = typeof time === 'string' ? Date.parse(time) : time;
    if (timeMs === null || timeMs === undefined || Number.isNaN(timeMs)) {
        return options.missing ?? '';
    }

    const elapsed = timeMs - nowMs;
    const direction = options.direction ?? 'either';
    const otherSide = (direction === 'past' && elapsed > 0) || (direction === 'future' && elapsed < 0);
    if (otherSide || Math.abs(elapsed) < MINUTE) {
        return options.now ?? new Intl.RelativeTimeFormat(locale, { numeric: 'auto' }).format(0, 'second');
    }

    // The rounded count determines the unit, so 50 minutes rounds to 1 hour instead of staying 50 minutes.
    const whole = options.rounding === 'round' ? (exact: number) => Math.sign(exact) * Math.round(Math.abs(exact)) : Math.trunc;
    const largest = units.findIndex(([name]) => name === (options.largestUnit ?? 'year'));
    const [name, count] = units
        .slice(largest)
        .map(([unit, size]) => [unit, whole(elapsed / size)] as const)
        .find(([, rounded]) => Math.abs(rounded) >= 1) ?? ['minute', whole(elapsed / MINUTE)];
    if (options.words !== undefined) {
        return options.words(count, name);
    }

    return new Intl.RelativeTimeFormat(locale, { numeric: options.numeric ?? 'auto' }).format(count, name);
}
