import axe from 'axe-core';

/** A rule an element breaks, with what to do about it and the elements that break it. */
export interface AccessibilityViolation {
    /** The axe rule, such as `button-name`. */
    readonly rule: string;
    readonly impact: string | null;
    readonly help: string;
    /** CSS selectors for each element that breaks it. */
    readonly targets: readonly string[];
}

/** Which axe rules to leave out, on top of `color-contrast` under jsdom, which cannot paint a page to measure it. */
export interface AccessibilityOptions {
    readonly skip?: readonly string[];
}

// Contrast needs a page laid out and painted, which jsdom does not do, so there axe can only say it could not tell, and
// jsdom warns of the canvas it lacks. A test run in a real browser checks it.
const NEEDS_A_BROWSER: readonly string[] = ['color-contrast'];

// axe refuses to run while it is running, so checks from tests running together wait their turn.
let queue: Promise<unknown> = Promise.resolve();

/**
 * The axe rules `element` and what it holds break, in the order axe reports them. Rules about a whole page, such as
 * `region`, apply only when `element` is the whole document.
 */
export function accessibilityViolations(
    element: Element,
    options: AccessibilityOptions = {},
): Promise<readonly AccessibilityViolation[]> {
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
 * Fails, listing each rule broken and where, when `element` or what it holds breaks an axe rule, such as a button with
 * no name or an input with no label.
 */
export async function assertAccessible(element: Element, options: AccessibilityOptions = {}): Promise<void> {
    const violations = await accessibilityViolations(element, options);
    if (violations.length > 0) {
        throw new Error(
            [
                `${String(violations.length)} accessibility rule(s) broken:`,
                ...violations.map(
                    (violation) =>
                        `- ${violation.rule} (${violation.impact ?? 'no impact given'}): ${violation.help}, at ${violation.targets.join(', ')}`,
                ),
            ].join('\n'),
        );
    }
}

function inJsdom(): boolean {
    return typeof navigator !== 'undefined' && navigator.userAgent.includes('jsdom');
}
