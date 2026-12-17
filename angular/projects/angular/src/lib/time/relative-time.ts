const SECOND = 1000;
const MINUTE = 60 * SECOND;
const HOUR = 60 * MINUTE;
const DAY = 24 * HOUR;
const MONTH = 30 * DAY;
const YEAR = 365 * DAY;

const units: readonly (readonly [Intl.RelativeTimeFormatUnit, number])[] = [
    ['year', YEAR],
    ['month', MONTH],
    ['day', DAY],
    ['hour', HOUR],
    ['minute', MINUTE],
];

/**
 * Formats a time relative to now, such as "now", "12 minutes ago", "yesterday" or "in 2 days".
 *
 * @remarks
 * Uses the largest unit that fits, truncated to whole units; a time within a minute is "now".
 *
 * @param timeMs - The time to format, in milliseconds since the epoch.
 * @param nowMs - The current time, in milliseconds since the epoch.
 * @param locale - The locale to format in.
 * @returns The relative time, in the locale's words.
 */
export function relativeTime(timeMs: number, nowMs: number, locale: string): string {
    const format = new Intl.RelativeTimeFormat(locale, { numeric: 'auto' });
    const elapsed = timeMs - nowMs;
    const unit = units.find(([, size]) => Math.abs(elapsed) >= size);
    if (unit === undefined) {
        return format.format(0, 'second');
    }

    const [name, size] = unit;
    return format.format(Math.trunc(elapsed / size), name);
}
