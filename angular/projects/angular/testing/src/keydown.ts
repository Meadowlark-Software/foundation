const KEY_CODES = { Enter: 13, Escape: 27, Space: 32, ArrowUp: 38, ArrowDown: 40, ArrowLeft: 37, ArrowRight: 39, Tab: 9 } as const;

/** Specifies a key {@link keydown} can press. */
export type TestKey = keyof typeof KEY_CODES;

/**
 * Creates a bubbling `keydown` event for a key, with the deprecated `keyCode` too, which the Angular CDK still reads.
 *
 * @param key - The key.
 * @returns The event, to dispatch on the focused element.
 */
export function keydown(key: TestKey): KeyboardEvent {
    const event = new KeyboardEvent('keydown', { key: key === 'Space' ? ' ' : key, bubbles: true, cancelable: true });
    Object.defineProperty(event, 'keyCode', { get: () => KEY_CODES[key] });
    return event;
}
