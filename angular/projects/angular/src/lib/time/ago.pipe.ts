import type { PipeTransform } from '@angular/core';
import { LOCALE_ID, Pipe, inject } from '@angular/core';
import { relativeTime } from './relative-time';

/**
 * How far a time is from now, in the app's locale (`LOCALE_ID`): `{{ run.startedAt | ago: now() }}`. "Now" is the page's
 * own, from `injectNow`, so every time on it moves on together. Empty for no time, or one that cannot be read.
 */
@Pipe({ name: 'ago' })
export class AgoPipe implements PipeTransform {
    private readonly locale = inject(LOCALE_ID);

    transform(time: string | number | null | undefined, nowMs: number): string {
        if (time === null || time === undefined) {
            return '';
        }

        const timeMs = typeof time === 'number' ? time : Date.parse(time);
        return Number.isNaN(timeMs) ? '' : relativeTime(timeMs, nowMs, this.locale);
    }
}
