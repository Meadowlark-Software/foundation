import { effect, inject } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';

/** Represents the options of {@link keepInAddress}. */
export interface KeepInAddressOptions {
    /**
     * Whether the parameters replace the address's whole query. Otherwise, the address's other parameters are kept.
     *
     * @defaultValue `false`
     */
    readonly whole?: boolean;
}

/**
 * Writes a page's choices to the address's query whenever they change, so a reload, a bookmark, or Back restores them.
 *
 * @remarks
 * Call it in an injection context, such as a field initializer. It replaces the history entry instead of adding one. A
 * parameter that is `null` is removed; use `null` for the page's starting choice, as {@link sortParamOf} does.
 *
 * @param params - A function that returns the query parameters, read in an effect.
 * @param options - The options.
 */
export function keepInAddress(params: () => Readonly<Record<string, string | number | null>>, options: KeepInAddressOptions = {}): void {
    const router = inject(Router);
    const route = inject(ActivatedRoute);

    effect(() => {
        const queryParams = params();
        void router.navigate([], {
            relativeTo: route,
            queryParams,
            replaceUrl: true,
            ...(options.whole === true ? {} : { queryParamsHandling: 'merge' as const }),
        });
    });
}

/**
 * Returns a query parameter of the address the page opened with, such as to restore a choice.
 *
 * @remarks
 * Call it in an injection context.
 *
 * @param name - The parameter's name.
 * @returns The parameter's value, or `null` if it is not in the address.
 */
export function openedWith(name: string): string | null {
    return inject(ActivatedRoute).snapshot.queryParamMap.get(name);
}

/**
 * Returns the whole number a query parameter holds.
 *
 * @param text - The parameter's value.
 * @returns The number, or `null` if `text` is `null` or contains anything but digits.
 */
export function wholeNumberOf(text: string | null): number | null {
    return text !== null && /^\d+$/.test(text) ? Number(text) : null;
}
