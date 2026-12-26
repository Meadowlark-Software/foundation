import type { Signal } from '@angular/core';
import { signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Subject, catchError, defer, map, of, startWith, switchMap, timer } from 'rxjs';

/** The default time, in milliseconds, a {@link ClipboardCopy} holds its outcome. */
export const COPY_SHOWN_MS = 2000;

/** Represents a copy to the clipboard, as a signal. */
export interface ClipboardCopy {
    /** Whether the last copy succeeded or failed, for a moment after it ends; otherwise, `null`. */
    readonly outcome: Signal<'copied' | 'failed' | null>;
    /**
     * Copies text to the clipboard.
     *
     * @param text - The text to copy.
     */
    copy(text: string): void;
}

/**
 * Creates a {@link ClipboardCopy}, such as for a button that says "Copied" for a moment after it copies a link.
 *
 * @remarks
 * Call it in an injection context. Call {@link ClipboardCopy.copy} from an event such as a click, which browsers require.
 * It fails if the browser refuses, such as when the user has blocked the clipboard or the page is not served over HTTPS.
 * Create one for each button, or the buttons share an outcome.
 *
 * @param shownMs - The time the outcome is held, in milliseconds. The default is {@link COPY_SHOWN_MS}.
 * @returns The copy.
 */
export function clipboardCopy(shownMs: number = COPY_SHOWN_MS): ClipboardCopy {
    const outcome = signal<'copied' | 'failed' | null>(null);
    const texts = new Subject<string>();

    texts
        .pipe(
            switchMap((text) =>
                // Without HTTPS there is no clipboard, so reading it throws, which `defer` turns into a failure.
                defer(() => navigator.clipboard.writeText(text)).pipe(
                    map(() => 'copied' as const),
                    catchError(() => of('failed' as const)),
                ),
            ),
            switchMap((ended) =>
                timer(shownMs).pipe(
                    map(() => null),
                    startWith(ended),
                ),
            ),
            takeUntilDestroyed(),
        )
        // This subscription ends with the component. Templates read the signal.
        .subscribe((next) => {
            outcome.set(next);
        });

    return {
        outcome: outcome.asReadonly(),
        copy: (text) => {
            texts.next(text);
        },
    };
}
