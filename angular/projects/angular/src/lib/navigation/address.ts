import { effect, inject } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';

/** Represents the options of {@link keepInAddress}. */
export interface KeepInAddressOptions {
    /**
     * Whether the parameters are the address's whole query, so a parameter not given is removed; otherwise, the address's
     * other parameters are kept.
     *
     * @defaultValue `false`
     */
    readonly whole?: boolean;
}

/**
 * Writes a page's choices to the address's query whenever they change, so a reload, a bookmark or Back shows them again.
 *
 * @remarks
 * Call it in an injection context, such as a field initializer. It replaces the history entry rather than adding one. A
 * parameter that is `null` is removed, as for a choice left where the page starts, such as from {@link sortParamOf}.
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
 * Returns a query parameter of the address the page opened at, for a choice to start from.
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
 * @returns The number, or `null` if `text` is missing or is not only digits.
 */
export function wholeNumberOf(text: string | null): number | null {
    return text !== null && /^\d+$/.test(text) ? Number(text) : null;
}
