/** Represents the options of {@link wordsOf}. */
export interface WordsOptions {
    /** A CSS selector of further elements whose text is left out, such as a label only screen readers read. */
    readonly skip?: string;
}

/**
 * Returns an element's text with its white space collapsed and trimmed.
 *
 * @param element - The element.
 * @returns The text, or `undefined` if there is no element.
 */
export function textOf(element: Element | null | undefined): string | undefined {
    return element?.textContent.replace(/\s+/g, ' ').trim();
}

/**
 * Returns an element's text as a reader sees it: each piece of text on its own, joined by a space, so a row's cells or a
 * label and its value do not run together.
 *
 * @remarks
 * The text of a closed popover is left out, as is that of any element {@link WordsOptions.skip} selects.
 *
 * @param element - The element.
 * @param options - The options.
 * @returns The text, or `undefined` if there is no element.
 */
export function wordsOf(element: Element | null | undefined, options: WordsOptions = {}): string | undefined {
    if (element === null || element === undefined) {
        return undefined;
    }

    const hidden = ['[popover]:not(:popover-open)', ...(options.skip === undefined ? [] : [options.skip])].join(', ');
    const walker = element.ownerDocument.createTreeWalker(element, NodeFilter.SHOW_TEXT, {
        acceptNode: (node) => (node.parentElement?.closest(hidden) === null ? NodeFilter.FILTER_ACCEPT : NodeFilter.FILTER_REJECT),
    });
    const pieces: string[] = [];
    for (let node = walker.nextNode(); node !== null; node = walker.nextNode()) {
        const piece = (node.textContent ?? '').replace(/\s+/g, ' ').trim();
        if (piece !== '') {
            pieces.push(piece);
        }
    }

    return pieces.join(' ');
}

/** Provides queries of a rendered component's elements, read again on each call so a new render is seen. */
export interface DomQueries {
    /**
     * Returns the first element a selector matches.
     *
     * @param selector - The CSS selector.
     * @returns The element, or `null` if none matches.
     */
    one(selector: string): HTMLElement | null;
    /**
     * Returns every element a selector matches.
     *
     * @param selector - The CSS selector.
     * @returns The elements, in document order.
     */
    all(selector: string): HTMLElement[];
    /**
     * Returns the first button a selector matches.
     *
     * @param selector - The CSS selector.
     * @returns The button, or `null` if none matches.
     */
    button(selector: string): HTMLButtonElement | null;
    /**
     * Returns the first input a selector matches.
     *
     * @param selector - The CSS selector.
     * @returns The input, or `null` if none matches.
     */
    input(selector: string): HTMLInputElement | null;
    /**
     * Returns the first select a selector matches.
     *
     * @param selector - The CSS selector.
     * @returns The select, or `null` if none matches.
     */
    select(selector: string): HTMLSelectElement | null;
    /**
     * Returns the text of the first element a selector matches, as {@link textOf} does.
     *
     * @param selector - The CSS selector.
     * @returns The text, or `undefined` if none matches.
     */
    text(selector: string): string | undefined;
}

/**
 * Returns queries of the elements under a host, such as `const { one, text } = domOf(() => fixture.nativeElement)`.
 *
 * @remarks
 * Prefer Testing Library's queries by role and text; use these where a selector says more, such as a table's cells.
 *
 * @param host - A function that returns the element the component rendered into.
 * @returns The queries.
 */
export function domOf(host: () => HTMLElement): DomQueries {
    return {
        one: (selector) => host().querySelector<HTMLElement>(selector),
        all: (selector) => [...host().querySelectorAll<HTMLElement>(selector)],
        button: (selector) => host().querySelector<HTMLButtonElement>(selector),
        input: (selector) => host().querySelector<HTMLInputElement>(selector),
        select: (selector) => host().querySelector<HTMLSelectElement>(selector),
        text: (selector) => textOf(host().querySelector(selector)),
    };
}
