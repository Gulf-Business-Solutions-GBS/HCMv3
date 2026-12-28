import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { MenuItem } from 'primeng/api';
import { LocalizePipe } from '@shared/common/pipes/localize.pipe';
import { hasMoreRowActions, pickDirectRowActions } from './row-actions';

/**
 * The actions of one row of a list: its most used ones as icons, the rest behind "More".
 *
 * It replaces the "Actions" dropdown button every list had, where even Edit took two clicks. The list
 * keeps building its menu exactly as before -- `items` is its getMenuItems(record) -- and "More" opens
 * the list's own menu through the list's own showMenu, so no list's permissions or commands move here:
 *
 *     <row-actions [items]="getMenuItems(record)" (more)="showMenu($event, record, actionsMenu)" />
 */
@Component({
    selector: 'row-actions',
    templateUrl: './row-actions.component.html',
    styleUrl: './row-actions.component.css',
    imports: [LocalizePipe],
    changeDetection: ChangeDetectionStrategy.OnPush,
})
export class RowActionsComponent {
    readonly items = input<MenuItem[]>([]);

    /** "More" was clicked; carries the click, which the list's popup menu needs to place itself. */
    readonly more = output<Event>();

    readonly direct = computed(() => pickDirectRowActions(this.items()));
    readonly hasMore = computed(() => hasMoreRowActions(this.items()));

    run(item: MenuItem, event: Event): void {
        if (item.disabled) {
            return;
        }

        item.command?.({ originalEvent: event, item });
    }
}
