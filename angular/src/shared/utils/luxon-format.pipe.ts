import { Pipe, PipeTransform } from '@angular/core';
import { DateTime } from 'luxon';
import { isTenantDateFormatName, resolveTenantDateFormat, toDateTime } from './tenant-date-format';

/**
 * Formats a date.
 *
 * Give it a name, `'date'`, `'dateTime'`, `'dateTimeSeconds'` or `'time'`, to show the value the way the
 * tenant set it under General Settings (Date Display Format / Time Display Format). That is what a screen
 * should use for anything a person reads.
 *
 * Any other text is a Luxon format used as it is, for the few places that need a fixed shape (a month
 * heading, a file name).
 */
@Pipe({ name: 'luxonFormat' })
export class LuxonFormatPipe implements PipeTransform {
    transform(value: DateTime | Date | string | null | undefined, format: string): string {
        const date = toDateTime(value);
        if (!date) {
            return '';
        }

        return date.toFormat(isTenantDateFormatName(format) ? resolveTenantDateFormat(format) : format);
    }
}
