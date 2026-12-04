import type { ReadonlyFieldTree, ValidationError } from '@angular/forms/signals';
import { failureOf } from '../load/failure';
import { problemOf } from '../load/problem';

/**
 * What a failed submission says about the form, as errors for signal forms' `submit` to show: each code the API gave a
 * field is an error of that kind on the field, such as `taken` on `email`. A field the form does not have, or a failure
 * that names no field, is an error on the form itself, of the problem's `code` or else the failure's reason, such as
 * `orderShipped` or `unreachable`. The kinds are codes, for the page to word in its own messages.
 *
 * ```ts
 * submit(this.form, async (form) => {
 *     try {
 *         await firstValueFrom(this.orders.place(this.model()));
 *         return undefined;
 *     } catch (error) {
 *         return serverErrorsOf(form, error);
 *     }
 * });
 * ```
 */
export function serverErrorsOf(
    form: ReadonlyFieldTree<unknown>,
    error: unknown,
): ValidationError.WithOptionalFieldTree[] {
    const failure = failureOf(error);
    const problem = problemOf(failure);
    const fields = Object.entries(problem?.errors ?? {});
    if (fields.length === 0) {
        return [{ kind: problem?.code ?? failure.reason }];
    }

    return fields.flatMap(([path, codes]) => {
        const field = fieldAt(form, path);
        return codes.map((kind) => (field === undefined ? { kind } : { kind, fieldTree: field }));
    });
}

/** The field at a path such as `items[0].name`, or undefined when the form has none there. */
function fieldAt(form: ReadonlyFieldTree<unknown>, path: string): ReadonlyFieldTree<unknown> | undefined {
    let field: unknown = form;
    for (const segment of path.split(/[.[\]]+/).filter((part) => part !== '')) {
        if (typeof field !== 'function' && (typeof field !== 'object' || field === null)) {
            return undefined;
        }

        field = (field as Readonly<Record<string, unknown>>)[segment];
    }

    return field === undefined ? undefined : (field as ReadonlyFieldTree<unknown>);
}
