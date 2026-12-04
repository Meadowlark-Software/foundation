import { Injectable } from '@angular/core';

/**
 * The time now, read from one place, so a test can set it. Inject it wherever code needs the time; the lint settings
 * ban `Date.now()` and `new Date()` everywhere else.
 */
@Injectable({ providedIn: 'root', useFactory: () => new SystemClock() })
export abstract class Clock {
    /** Milliseconds since 1970-01-01 UTC. */
    abstract now(): number;
}

/** The computer's own clock. */
class SystemClock extends Clock {
    now(): number {
        // eslint-disable-next-line no-restricted-properties -- the clock is the one place that reads the time
        return Date.now();
    }
}
