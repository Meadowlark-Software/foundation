import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import type { SortOrder } from './sort';

/**
 * Provides a table heading that sorts the table by its column: a button with the heading's content, an arrow on the
 * column the table is sorted by, and `aria-sort` saying which way.
 *
 * @remarks
 * Put it on the `th` itself, as `<th mdlSortHeader column="total" [order]="order()" (sort)="sortBy($event)">`. The table
 * keeps the order and sets it from {@link nextOrder} when told. The heading gets `scope="col"` and the class
 * `mdl-sorted` while the table is sorted by its column; the button has the class `mdl-sort-button`.
 */
@Component({
    // a heading must be the th itself, since a table allows no element of its own between tr and th
    // eslint-disable-next-line @angular-eslint/component-selector
    selector: 'th[mdlSortHeader]',
    changeDetection: ChangeDetectionStrategy.OnPush,
    host: {
        scope: 'col',
        '[attr.aria-sort]': 'ariaSort()',
        '[class.mdl-sorted]': 'sorted()',
    },
    template: `<button type="button" class="mdl-sort-button" [attr.data-sort]="column()" (click)="sort.emit(column())">
        <ng-content />
        @if (arrow(); as shown) {
            <span aria-hidden="true">{{ shown }}</span>
        }
    </button>`,
})
export class SortHeaderComponent<K extends string = string> {
    /** The column this heading sorts by. */
    readonly column = input.required<K>();
    /** The table's sort order. */
    readonly order = input.required<SortOrder<K>>();
    /** Emits the column when the heading is clicked. */
    readonly sort = output<K>();

    protected readonly sorted = computed(() => this.order().by === this.column());
    protected readonly arrow = computed(() => (this.sorted() ? (this.order().descending ? ' ↓' : ' ↑') : null));
    protected readonly ariaSort = computed(() => (this.sorted() ? (this.order().descending ? 'descending' : 'ascending') : null));
}
