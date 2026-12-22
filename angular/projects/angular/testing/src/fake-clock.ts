import type { Provider } from '@angular/core';
import { Clock } from '@meadowlark-software/angular';

/** Represents a clock whose time changes only when a test sets it. */
export class FakeClock extends Clock {
    private time: number;

    /**
     * Initializes a new instance of the {@link FakeClock} class.
     *
     * @param startMs - The start time, in milliseconds since the epoch.
     */
    constructor(startMs: number) {
        super();
        this.time = startMs;
    }

    now(): number {
        return this.time;
    }

    /**
     * Sets the time.
     *
     * @param timeMs - The time, in milliseconds since the epoch.
     */
    set(timeMs: number): void {
        this.time = timeMs;
    }

    /**
     * Advances the time.
     *
     * @param byMs - The number of milliseconds to advance by.
     */
    advance(byMs: number): void {
        this.time += byMs;
    }
}

/**
 * Provides a {@link FakeClock} as the app's `Clock`.
 *
 * @param startMs - The start time, in milliseconds since the epoch.
 * @returns The providers to add to the test module.
 */
export function provideFakeClock(startMs: number): Provider[] {
    const clock = new FakeClock(startMs);
    return [
        { provide: FakeClock, useValue: clock },
        { provide: Clock, useValue: clock },
    ];
}
