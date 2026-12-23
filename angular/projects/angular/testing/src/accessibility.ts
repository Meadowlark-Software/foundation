import axe from 'axe-core';

/** Represents a violation of an axe rule by one or more elements. */
export interface AccessibilityViolation {
    /** The axe rule's ID, such as `button-name`. */
    readonly rule: string;
    /** The violation's impact, such as `critical`, or `null` if axe reports none. */
    readonly impact: string | null;
    /** The axe rule's requirement, such as "Buttons must have discernible text". */
    readonly help: string;
    /** The CSS selectors of the elements that break the rule. */
    readonly targets: readonly string[];
}

/** Represents the options of an accessibility check. */
export interface AccessibilityOptions {
    /**
     * The IDs of axe rules to skip.
     *
     * @remarks
     * Under jsdom, `color-contrast` is always skipped, because jsdom does not render.
     */
    readonly skip?: readonly string[];
}

// jsdom does not render the page, so axe cannot determine contrast there, and jsdom warns about its missing canvas. In
// a real browser, the rule runs.
const NEEDS_A_BROWSER: readonly string[] = ['color-contrast'];

// axe does not allow concurrent runs, so each check waits for the previous one.
let queue: Promise<unknown> = Promise.resolve();

/**
 * Returns the axe rules an element and its descendants break.
 *
 * @remarks
 * Page-level rules, such as `region`, apply only when `element` is the whole document. Checks run one at a time.
 * Requires the optional peer dependency `axe-core`.
 *
 * @param element - The element to check.
 * @param options - The check's options.
 * @returns A promise of the violations, in the order axe reports them.
 */
export function accessibilityViolations(element: Element, options: AccessibilityOptions = {}): Promise<readonly AccessibilityViolation[]> {
    const skipped = [...(inJsdom() ? NEEDS_A_BROWSER : []), ...(options.skip ?? [])];
    const run = queue.then(async () => {
        const results = await axe.run(element, {
            rules: Object.fromEntries(skipped.map((rule) => [rule, { enabled: false }])),
            resultTypes: ['violations'],
        });
        return results.violations.map((violation): AccessibilityViolation => ({
            rule: violation.id,
            impact: violation.impact ?? null,
            help: violation.help,
            targets: violation.nodes.map((node) => node.target.join(' ')),
        }));
    });
    queue = run.catch(() => undefined);
    return run;
}

/**
 * Asserts that an element and its descendants break no axe rule, such as a button with no name.
 *
 * @remarks
 * Requires the optional peer dependency `axe-core`.
 *
 * @param element - The element to check.
 * @param options - The check's options.
 * @returns A promise that resolves if no rule is broken.
 * @throws `Error` listing each broken rule and its elements.
 */
export async function assertAccessible(element: Element, options: AccessibilityOptions = {}): Promise<void> {
    const violations = await accessibilityViolations(element, options);
    if (violations.length > 0) {
        throw new Error(
            [
                `${String(violations.length)} accessibility rule(s) are broken:`,
                ...violations.map(
                    (violation) => `- ${violation.rule} (${violation.impact ?? 'no impact given'}): ${violation.help}, at ${violation.targets.join(', ')}`,
                ),
            ].join('\n'),
        );
    }
}

function inJsdom(): boolean {
    return typeof navigator !== 'undefined' && navigator.userAgent.includes('jsdom');
}
