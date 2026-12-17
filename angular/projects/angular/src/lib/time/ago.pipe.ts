import type { PipeTransform } from '@angular/core';
import { LOCALE_ID, Pipe, inject } from '@angular/core';
import { relativeTime } from './relative-time';

/**
 * Provides a pipe that formats a time relative to now in the app's `LOCALE_ID`, such as `{{ run.startedAt | ago: now() }}`.
 *
 * @remarks
 * Pass the page's own now from {@link injectNow}, so every time on the page updates together.
 */
@Pipe({ name: 'ago' })
export class AgoPipe implements PipeTransform {
    private readonly locale = inject(LOCALE_ID);

    /**
     * Formats a time relative to now.
     *
     * @param time - The time, as an ISO 8601 string or milliseconds since the epoch.
     * @param nowMs - The current time, in milliseconds since the epoch.
     * @returns The relative time, such as "12 minutes ago", or an empty string if `time` is missing or cannot be parsed.
     */
    transform(time: string | number | null | undefined, nowMs: number): string {
        if (time === null || time === undefined) {
            return '';
        }

        const timeMs = typeof time === 'number' ? time : Date.parse(time);
        return Number.isNaN(timeMs) ? '' : relativeTime(timeMs, nowMs, this.locale);
    }
}
