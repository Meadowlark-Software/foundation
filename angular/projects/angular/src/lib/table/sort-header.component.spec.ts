import { Component, signal } from '@angular/core';
import { render, screen } from '@testing-library/angular';
import { assertAccessible } from '@meadowlark-software/angular/testing';
import { describe, expect, it } from 'vitest';
import type { SortOrder } from './sort';
import { nextOrder } from './sort';
import { SortHeaderComponent } from './sort-header.component';

type Column = 'name' | 'total';

@Component({
    imports: [SortHeaderComponent],
    template: `<table>
        <thead>
            <tr>
                <th mdlSortHeader column="name" [order]="order()" (sort)="sortBy($event)">Name</th>
                <th mdlSortHeader column="total" [order]="order()" (sort)="sortBy($event)">Total</th>
            </tr>
        </thead>
        <tbody>
            <tr>
                <td>Hauler</td>
                <td>42</td>
            </tr>
        </tbody>
    </table>`,
})
class OrdersTable {
    readonly order = signal<SortOrder<Column>>({ by: 'name', descending: false });

    sortBy(column: Column): void {
        this.order.set(nextOrder(this.order(), column));
    }
}

describe('SortHeaderComponent', () => {
    it('says which column the table is sorted by and which way', async () => {
        await render(OrdersTable);

        const name = screen.getByRole('columnheader', { name: /Name/ });
        expect(name.getAttribute('aria-sort')).toBe('ascending');
        expect(name.classList.contains('mdl-sorted')).toBe(true);
        expect(screen.getByRole('columnheader', { name: /Total/ }).hasAttribute('aria-sort')).toBe(false);
    });

    it('tells the table when its heading is clicked', async () => {
        const { fixture } = await render(OrdersTable);

        screen.getByRole('button', { name: 'Total' }).click();
        fixture.detectChanges();

        expect(screen.getByRole('columnheader', { name: /Total/ }).getAttribute('aria-sort')).toBe('descending');
        expect(screen.getByRole('columnheader', { name: /Name/ }).hasAttribute('aria-sort')).toBe(false);
    });

    it('names each button by its heading alone, and passes axe', async () => {
        const { container } = await render(OrdersTable);

        expect(screen.getByRole('button', { name: 'Name' }).dataset['sort']).toBe('name');
        await assertAccessible(container);
    });
});
