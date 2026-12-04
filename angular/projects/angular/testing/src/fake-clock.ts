import type { Provider } from '@angular/core';
import { Clock } from '@meadowlark-software/angular';

/** A clock a test sets: it stands still until moved. */
export class FakeClock extends Clock {
    private time: number;

    constructor(startMs: number) {
        super();
        this.time = startMs;
    }

    now(): number {
        return this.time;
    }

    /** Sets the time, in milliseconds since 1970-01-01 UTC. */
    set(timeMs: number): void {
        this.time = timeMs;
    }

    /** Moves the time on. */
    advance(byMs: number): void {
        this.time += byMs;
    }
}

/** Provides a {@link FakeClock} starting at `startMs` as the app's clock. */
export function provideFakeClock(startMs: number): Provider[] {
    const clock = new FakeClock(startMs);
    return [
        { provide: FakeClock, useValue: clock },
        { provide: Clock, useValue: clock },
    ];
}
