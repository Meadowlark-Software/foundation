import { Injectable } from '@angular/core';

/**
 * Provides the current time, so a test can set it.
 *
 * @remarks
 * Inject it wherever code needs the time. The shared lint settings ban `Date.now()` and `new Date()`.
 */
@Injectable({ providedIn: 'root', useFactory: () => new SystemClock() })
export abstract class Clock {
    /**
     * Returns the current time.
     *
     * @returns The number of milliseconds since 1970-01-01 UTC.
     */
    abstract now(): number;
}

class SystemClock extends Clock {
    now(): number {
        // eslint-disable-next-line no-restricted-properties -- Only the clock reads the time.
        return Date.now();
    }
}
