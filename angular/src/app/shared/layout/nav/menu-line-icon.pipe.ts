import { Pipe, PipeTransform } from '@angular/core';
import { menuLineIcon } from './menu-line-icon';

/** `item.icon | menuLineIcon`: the line icon to draw for a menu entry. See menu-line-icon.ts. */
@Pipe({ name: 'menuLineIcon' })
export class MenuLineIconPipe implements PipeTransform {
    transform(icon: string | null | undefined): string {
        return menuLineIcon(icon);
    }
}
