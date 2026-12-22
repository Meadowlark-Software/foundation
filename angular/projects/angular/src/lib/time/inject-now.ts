import type { WritableSignal } from '@angular/core';
import { DestroyRef, inject, signal } from '@angular/core';
import { Clock } from './clock';

/** The default interval, in milliseconds, at which {@link injectNow} updates. */
export const NOW_PERIOD_MS = 30_000;

/**
 * Returns the current time as a signal that updates at a fixed interval until the component is destroyed.
 *
 * @remarks
 * Call it in an injection context, such as a field initializer or the constructor. When new data arrives, set the signal
 * from {@link Clock} to update relative times at once.
 *
 * @param periodMs - The update interval, in milliseconds. The default is {@link NOW_PERIOD_MS}.
 * @returns A signal of the current time, in milliseconds since the epoch.
 */
export function injectNow(periodMs: number = NOW_PERIOD_MS): WritableSignal<number> {
    const clock = inject(Clock);
    const now = signal(clock.now());
    const tick = setInterval(() => {
        now.set(clock.now());
    }, periodMs);
    inject(DestroyRef).onDestroy(() => {
        clearInterval(tick);
    });

    return now;
}
