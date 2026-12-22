import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import type { SortOrder } from './sort';

/**
 * Provides a table heading that sorts the table by its column. It wraps the heading's content in a button, and shows
 * the sort direction with an arrow and `aria-sort`.
 *
 * @remarks
 * Put it on the `th` itself, as `<th mdlSortHeader column="total" [order]="order()" (sort)="sortBy($event)">`. It does
 * not change the order: on `sort`, set the order from {@link nextOrder}. The heading has `scope="col"`, and the class
 * `mdl-sorted` while the table is sorted by its column. The button has the class `mdl-sort-button`.
 */
@Component({
    // The selector must match the th itself, because HTML allows no other element between tr and th.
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
