import { describe, expect, it } from 'vitest';
import { domOf, textOf, wordsOf } from './dom';
import { keydown } from './keydown';

function host(html: string): HTMLElement {
    const element = document.createElement('div');
    element.innerHTML = html;
    return element;
}

describe('textOf', () => {
    it('collapses the white space of an element’s text', () => {
        expect(textOf(host('<p>  Hauler\n   ready </p>'))).toBe('Hauler ready');
        expect(textOf(null)).toBeUndefined();
    });
});

describe('wordsOf', () => {
    it('keeps each piece of text apart, and leaves out a closed popover and what it is told to skip', () => {
        const row = host('<span>Hauler</span><span>42<span class="hint">opens a note</span></span><div popover>Why</div>');

        expect(wordsOf(row, { skip: '.hint' })).toBe('Hauler 42');
        expect(wordsOf(row)).toBe('Hauler 42 opens a note');
        expect(wordsOf(undefined)).toBeUndefined();
    });
});

describe('domOf', () => {
    it('finds elements afresh on each call', () => {
        let element = host('<button class="save">Save</button>');
        const { button, text, all } = domOf(() => element);
        expect(button('.save')?.textContent).toBe('Save');

        element = host('<li>One</li><li> Two </li>');

        expect(all('li')).toHaveLength(2);
        expect(text('li:last-child')).toBe('Two');
    });
});

describe('keydown', () => {
    it('carries the key and its key code, and bubbles', () => {
        const event = keydown('Escape');

        // the CDK reads the deprecated keyCode, which is what this checks
        // eslint-disable-next-line @typescript-eslint/no-deprecated
        expect([event.key, event.keyCode, event.bubbles]).toEqual(['Escape', 27, true]);
        expect(keydown('Space').key).toBe(' ');
    });
});
