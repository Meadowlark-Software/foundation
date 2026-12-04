import type { WritableSignal } from '@angular/core';
import { DestroyRef, inject, signal } from '@angular/core';
import { Clock } from './clock';

/** How often times worked out from {@link injectNow}, such as "3 minutes ago", move on unless a page asks for less. */
export const NOW_PERIOD_MS = 30_000;

/**
 * The time now as a signal that moves on every period while the component lives, so what is worked out from it changes
 * on screen without asking the server. Set it from the clock when new data arrives, so the data's times count from
 * then. Call it where `inject` may be called: a field initializer or the constructor.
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
