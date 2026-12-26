import { computed, effect, untracked } from '@angular/core';

/**
 * Loads a value whenever the argument to load it with changes, such as when the page's customer does.
 *
 * @remarks
 * Call it in an injection context; it stops when the component is destroyed. The first load starts as soon as there is an
 * argument. Nothing loads while the argument is `undefined`, such as before the page has loaded what it needs, and the
 * last load's state stays. Arguments are compared as JSON, so an equal object does not load again.
 *
 * For a load that takes no argument, call {@link Loadable.reload} in an effect. For an input that changes as the user
 * types, use {@link debouncedRequest}.
 *
 * @param load - The load, such as a {@link Loadable} or a {@link PagedLoadable}.
 * @param argument - A function that reads signals and returns the argument to load with, or `undefined` for none.
 */
export function reloadOnChange<A extends string | number | boolean | object | null>(
    load: { reload(argument: A): void },
    argument: () => NoInfer<A> | undefined,
): void {
    const latest = computed(argument, { equal: (a, b) => JSON.stringify(a) === JSON.stringify(b) });
    effect(() => {
        const next = latest();
        if (next !== undefined) {
            untracked(() => {
                load.reload(next);
            });
        }
    });
}
