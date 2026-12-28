import { MenuItem } from 'primeng/api';

const EDIT_ICON = 'pi-pencil';

function isShown(item: MenuItem): boolean {
    return !!item && item.visible !== false && !item.separator;
}

/**
 * The actions of a row that are shown as icons, straight on the row: Edit, and nothing else.
 *
 * Edit is what people open a row for, so it is one click away. Every other action of the row (history,
 * view, delete...) is behind "More", which keeps the column narrow and the same on every list.
 */
export function pickDirectRowActions(items: MenuItem[] | null | undefined): MenuItem[] {
    return (items ?? [])
        .filter((item) => isShown(item) && !item.items?.length && (item.icon ?? '').includes(EDIT_ICON))
        .slice(0, 1);
}

/** Whether the row has actions other than its Edit icon, so that "More" has something to show. */
export function hasMoreRowActions(items: MenuItem[] | null | undefined): boolean {
    const shown = (items ?? []).filter(isShown);
    return shown.length > pickDirectRowActions(items).length;
}
