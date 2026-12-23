import type { EnvironmentProviders, PipeTransform } from '@angular/core';
import { InjectionToken, LOCALE_ID, Pipe, inject, makeEnvironmentProviders } from '@angular/core';
import type { RelativeTimeOptions } from './relative-time';
import { relativeTime } from './relative-time';

const RELATIVE_TIME_OPTIONS = new InjectionToken<RelativeTimeOptions>('RELATIVE_TIME_OPTIONS');

/**
 * Provides the default options of every `ago` pipe, such as
 * `provideRelativeTime({ numeric: 'always', now: m.just_now() })`.
 *
 * @remarks
 * Options given to the pipe itself take precedence.
 *
 * @param options - The options.
 * @returns The providers to add to the app's configuration.
 */
export function provideRelativeTime(options: RelativeTimeOptions): EnvironmentProviders {
    return makeEnvironmentProviders([{ provide: RELATIVE_TIME_OPTIONS, useValue: options }]);
}

/**
 * Provides a pipe that formats a time relative to now in the app's `LOCALE_ID`, such as `{{ run.startedAt | ago: now() }}`.
 *
 * @remarks
 * Pass the current time from {@link injectNow}, so every time on the page updates together.
 */
@Pipe({ name: 'ago' })
export class AgoPipe implements PipeTransform {
    private readonly locale = inject(LOCALE_ID);
    private readonly options = inject(RELATIVE_TIME_OPTIONS, { optional: true }) ?? {};

    /**
     * Formats a time relative to now.
     *
     * @param time - The time, as an ISO 8601 string or milliseconds since the epoch.
     * @param nowMs - The current time, in milliseconds since the epoch.
     * @param options - The options, which override those from {@link provideRelativeTime}.
     * @returns The relative time, such as "12 minutes ago", or {@link RelativeTimeOptions.missing} if `time` is `null`, `undefined`, or cannot be parsed.
     */
    transform(time: string | number | null | undefined, nowMs: number, options: RelativeTimeOptions = {}): string {
        return relativeTime(time, nowMs, this.locale, { ...this.options, ...options });
    }
}
