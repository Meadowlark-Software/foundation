import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { afterEach, describe, expect, it } from 'vitest';
import { accessibilityViolations, assertAccessible } from './accessibility';

function render(html: string): HTMLElement {
    const element = document.createElement('div');
    element.innerHTML = html;
    document.body.append(element);
    return element;
}

@Component({
    selector: 'mdl-order-form',
    template: `
        <form>
            <label for="email">Email</label>
            <input id="email" type="email" />
            <button type="submit">Place order</button>
        </form>
    `,
})
class OrderForm {}

describe('accessibilityViolations', () => {
    afterEach(() => {
        document.body.replaceChildren();
    });

    it('names each rule broken, how bad it is, how to mend it and where', async () => {
        const element = render('<button id="close"></button>');

        expect(await accessibilityViolations(element)).toEqual([
            {
                rule: 'button-name',
                impact: 'critical',
                help: 'Buttons must have discernible text',
                targets: ['#close'],
            },
        ]);
    });

    it('checks only the element given and what it holds', async () => {
        render('<button></button>');
        const element = render('<button>Save</button>');

        expect(await accessibilityViolations(element)).toEqual([]);
    });

    it('asks a part of a page nothing only a whole page can answer, such as being inside a landmark', async () => {
        const element = render('<p>Outside any landmark</p>');

        expect(await accessibilityViolations(element)).toEqual([]);
    });

    it('leaves out the rules a test skips', async () => {
        const element = render('<input type="text" />');

        expect((await accessibilityViolations(element)).map((violation) => violation.rule)).toEqual(['label']);
        expect(await accessibilityViolations(element, { skip: ['label'] })).toEqual([]);
    });

    it('runs checks asked for together one after another, since axe runs one at a time', async () => {
        const named = render('<button>Save</button>');
        const unnamed = render('<button></button>');

        const [first, second] = await Promise.all([accessibilityViolations(named), accessibilityViolations(unnamed)]);

        expect(first).toEqual([]);
        expect(second.map((violation) => violation.rule)).toEqual(['button-name']);
    });
});

describe('assertAccessible', () => {
    afterEach(() => {
        document.body.replaceChildren();
    });

    it('passes a component whose controls are all named', async () => {
        const fixture = TestBed.createComponent(OrderForm);
        fixture.detectChanges();

        await expect(assertAccessible(fixture.nativeElement as HTMLElement)).resolves.toBeUndefined();
    });

    it('fails listing each rule broken and where', async () => {
        const element = render('<button id="close"></button><input id="email" />');

        await expect(assertAccessible(element)).rejects.toThrow(
            [
                '2 accessibility rule(s) are broken:',
                '- button-name (critical): Buttons must have discernible text, at #close',
                '- label (critical): Form elements must have labels, at #email',
            ].join('\n'),
        );
    });
});
