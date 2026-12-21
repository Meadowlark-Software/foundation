const SECOND = 1000;
const MINUTE = 60 * SECOND;
const HOUR = 60 * MINUTE;
const DAY = 24 * HOUR;
const MONTH = 30 * DAY;
const YEAR = 365 * DAY;

/** Specifies a unit {@link relativeTime} words a time in. */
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
     * Whether a time may be worded as "yesterday" or "next week" (`auto`), or always with a number, as "1 day ago" (`always`).
     *
     * @defaultValue `'auto'`
     */
    readonly numeric?: 'auto' | 'always';
    /**
     * The largest unit to word a time in, such as `day` for "400 days ago" instead of "last year".
     *
     * @defaultValue `'year'`
     */
    readonly largestUnit?: RelativeTimeUnit;
    /**
     * Whether a count of units is truncated, so 59 minutes is "59 minutes", or rounded, so 50 minutes is "1 hour".
     *
     * @defaultValue `'trunc'`
     */
    readonly rounding?: 'trunc' | 'round';
    /**
     * Which times are worded: past and future ones (`either`), or only one side, with a time on the other side worded as now,
     * as for "last seen" (`past`) or an estimate (`future`).
     *
     * @defaultValue `'either'`
     */
    readonly direction?: 'either' | 'past' | 'future';
    /** The words for a time within a minute of now, such as "just now". The default is the locale's word for now. */
    readonly now?: string;
    /**
     * The words for a missing time or one that cannot be parsed, such as "never".
     *
     * @defaultValue `''`
     */
    readonly missing?: string;
    /**
     * A function that words a count of units in the app's own messages, such as "in about 3 hours", instead of the locale's
     * `Intl.RelativeTimeFormat`.
     *
     * @param count - The signed count of units: negative in the past, positive in the future.
     * @param unit - The unit.
     * @returns The words for the time.
     */
    readonly words?: (count: number, unit: RelativeTimeUnit) => string;
}

/**
 * Formats a time relative to now, such as "now", "12 minutes ago", "yesterday" or "in 2 days".
 *
 * @remarks
 * Uses the largest unit that fits, up to {@link RelativeTimeOptions.largestUnit}, with whole units; a time within a minute
 * is now.
 *
 * @param time - The time to format, as milliseconds since the epoch or an ISO 8601 string.
 * @param nowMs - The current time, in milliseconds since the epoch.
 * @param locale - The locale to format in.
 * @param options - The options, such as the words for now and for a missing time.
 * @returns The relative time, in the locale's words, or {@link RelativeTimeOptions.missing} if `time` is missing or cannot be parsed.
 */
export function relativeTime(time: string | number | null | undefined, nowMs: number, locale: string, options: RelativeTimeOptions = {}): string {
    const timeMs = typeof time === 'string' ? Date.parse(time) : time;
    if (timeMs === null || timeMs === undefined || Number.isNaN(timeMs)) {
        return options.missing ?? '';
    }

    const elapsed = timeMs - nowMs;
    const direction = options.direction ?? 'either';
    const otherSide = (direction === 'past' && elapsed > 0) || (direction === 'future' && elapsed < 0);
    const largest = units.findIndex(([name]) => name === (options.largestUnit ?? 'year'));
    const unit = otherSide ? undefined : units.slice(largest).find(([, size]) => Math.abs(elapsed) >= size);
    if (unit === undefined) {
        return options.now ?? new Intl.RelativeTimeFormat(locale, { numeric: 'auto' }).format(0, 'second');
    }

    const [name, size] = unit;
    const count = options.rounding === 'round' ? Math.round(elapsed / size) : Math.trunc(elapsed / size);
    if (options.words !== undefined) {
        return options.words(count, name);
    }

    return new Intl.RelativeTimeFormat(locale, { numeric: options.numeric ?? 'auto' }).format(count, name);
}
