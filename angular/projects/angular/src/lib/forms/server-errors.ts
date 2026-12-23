import type { ReadonlyFieldTree, ValidationError } from '@angular/forms/signals';
import type { Failure } from '../load/failure';
import { failureOf } from '../load/failure';
import { problemOf } from '../load/problem';

/**
 * Returns the validation errors of a failed submission, to return from a signal form's `submit`.
 *
 * @remarks
 * Each error code the API returns for a field becomes an error of that kind on the field, such as `taken` on `email`. A
 * code for a field the form does not have becomes an error on the form. A failure that names no field becomes one error
 * on the form, whose kind is the problem's `code` or, if it has none, the failure's {@link FailureReason}, and whose
 * `message` is the text from `words`. Signal forms show a field's error until the field changes.
 *
 * Requires the optional peer dependency `@angular/forms`.
 *
 * @example
 * ```ts
 * private readonly words = injectFailureWords({ failed: m.order_not_placed });
 *
 * submit(this.form, async (form) => {
 *     try {
 *         await firstValueFrom(this.orders.place(this.model()));
 *         return undefined;
 *     } catch (error) {
 *         return serverErrorsOf(form, error, this.words);
 *     }
 * });
 * ```
 *
 * @param form - The form that was submitted.
 * @param error - The error the submission failed with.
 * @param words - A function that returns the text for a failure that names no field, from {@link injectFailureWords}.
 * @returns The validation errors.
 */
export function serverErrorsOf(
    form: ReadonlyFieldTree<unknown>,
    error: unknown,
    words?: (failure: Failure) => string,
): ValidationError.WithOptionalFieldTree[] {
    const failure = failureOf(error);
    const problem = problemOf(failure);
    const fields = Object.entries(problem?.errors ?? {});
    if (fields.length === 0) {
        const kind = problem?.code ?? failure.reason;
        return [words === undefined ? { kind } : { kind, message: words(failure) }];
    }

    return fields.flatMap(([path, codes]) => {
        const field = fieldAt(form, path);
        return codes.map((kind) => (field === undefined ? { kind } : { kind, fieldTree: field }));
    });
}

/** Returns the field at a path, such as `items[0].name`, or `undefined` if there is none. */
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
