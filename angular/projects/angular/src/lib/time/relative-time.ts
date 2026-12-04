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
 * How far a time is from now, in the locale's own words: "now" within a minute, then "12 minutes ago", "3 hours ago",
 * "yesterday", or "in 2 days" for a time to come. Counted down to whole units, in the largest unit that fits.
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
