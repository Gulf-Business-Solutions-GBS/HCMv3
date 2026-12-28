import { DateTime } from 'luxon';

/**
 * The date and time formats a tenant chose under System Settings > General Settings, as legacy HRMS applied
 * them (HCM10 Module.cs, "Apply DateTime format"): Date Edit Mask is how a date is typed, Date Display Format
 * is how it is shown, and the same pair for time.
 *
 * The settings are .NET format strings (the display ones wrapped as `{0:dd/MM/yyyy}`); this file turns them
 * into the Luxon and PrimeNG formats the screens use and keeps the current tenant's set. It is plain
 * functions, not a service, so a pipe, a directive and component code can all use it.
 */

/** What the session sends (TenantLoginInfoDto); every one may be missing, e.g. for a host user. */
export interface TenantDateFormatSettings {
    dateEditMask?: string;
    dateDisplayFormat?: string;
    timeEditMask?: string;
    timeDisplayFormat?: string;
}

/** Luxon formats, ready to use. */
export interface TenantDateFormats {
    dateEdit: string;
    dateDisplay: string;
    timeEdit: string;
    timeDisplay: string;
}

/** The formats a screen can ask for by name, e.g. `value | luxonFormat: 'date'`. */
export type TenantDateFormatName = 'date' | 'dateTime' | 'dateTimeSeconds' | 'time';

export const DEFAULT_DATE_FORMAT = 'dd/MM/yyyy';
export const DEFAULT_TIME_FORMAT = 'HH:mm';

const DEFAULT_FORMATS: TenantDateFormats = {
    dateEdit: DEFAULT_DATE_FORMAT,
    dateDisplay: DEFAULT_DATE_FORMAT,
    timeEdit: DEFAULT_TIME_FORMAT,
    timeDisplay: DEFAULT_TIME_FORMAT,
};

let current: TenantDateFormats = { ...DEFAULT_FORMATS };

/**
 * A .NET custom format string as a Luxon one. The letters legacy masks use (d, M, y, H, h, m, s) mean the
 * same in both; the ones that differ are translated. Anything that is not a usable custom format (blank, a
 * one-letter standard format such as "d", no date or time letter at all) gives the fallback, so a mistyped
 * setting cannot blank every date on screen.
 */
export function dotNetFormatToLuxon(format: string | null | undefined, fallback: string): string {
    let text = (format ?? '').trim();

    // "{0:dd/MM/yyyy}" -> "dd/MM/yyyy"
    const composite = /^\{\s*\d+\s*:(.*)\}$/.exec(text);
    if (composite) {
        text = composite[1].trim();
    }

    if (text.length < 2) {
        return fallback;
    }

    let result = '';
    let hasDateOrTimeLetter = false;
    let i = 0;

    while (i < text.length) {
        const ch = text[i];

        // \x : the next character as it is. Luxon has no backslash escape; quote it when it is a letter.
        if (ch === '\\' && i + 1 < text.length) {
            const next = text[i + 1];
            result += /[A-Za-z]/.test(next) ? `'${next}'` : next;
            i += 2;
            continue;
        }

        // 'text' : quoted the same way in both.
        if (ch === "'") {
            const end = text.indexOf("'", i + 1);
            const stop = end < 0 ? text.length : end + 1;
            result += text.slice(i, stop);
            i = stop;
            continue;
        }

        if (/[A-Za-z]/.test(ch)) {
            let run = 1;
            while (i + run < text.length && text[i + run] === ch) {
                run++;
            }

            const token = translateToken(ch, run);
            if (token === null) {
                return fallback;
            }

            hasDateOrTimeLetter = true;
            result += token;
            i += run;
            continue;
        }

        result += ch;
        i++;
    }

    return hasDateOrTimeLetter ? result : fallback;
}

function translateToken(letter: string, count: number): string | null {
    switch (letter) {
        case 'd':
            // d, dd: day of month. ddd, dddd: day name, which Luxon spells ccc / cccc.
            return count <= 2 ? 'd'.repeat(count) : count === 3 ? 'ccc' : 'cccc';
        case 'M':
            return 'M'.repeat(Math.min(count, 4));
        case 'y':
            return count <= 2 ? 'yy' : 'yyyy';
        case 'H':
        case 'h':
        case 'm':
        case 's':
            return letter.repeat(Math.min(count, 2));
        case 't':
            // t, tt: AM/PM.
            return 'a';
        case 'f':
        case 'F':
            // Fractions of a second.
            return count >= 3 ? 'SSS' : 'S';
        default:
            return null;
    }
}

/** A Luxon date format as PrimeNG's date picker spells it (dd/MM/yyyy -> dd/mm/yy). */
export function luxonFormatToPrimeNg(format: string): string {
    return format.replace(/y+|M+|d+|c+/g, (token) => {
        switch (token[0]) {
            case 'y':
                return token.length <= 2 ? 'y' : 'yy';
            case 'M':
                return token.length === 1 ? 'm' : token.length === 2 ? 'mm' : token.length === 3 ? 'M' : 'MM';
            case 'd':
                return token.length === 1 ? 'd' : 'dd';
            default:
                return token.length <= 3 ? 'D' : 'DD';
        }
    });
}

/** Called once the session is known. Without a tenant (host user) the legacy defaults apply. */
export function setTenantDateFormats(settings: TenantDateFormatSettings | null | undefined): void {
    current = {
        dateEdit: dotNetFormatToLuxon(settings?.dateEditMask, DEFAULT_DATE_FORMAT),
        dateDisplay: dotNetFormatToLuxon(settings?.dateDisplayFormat, DEFAULT_DATE_FORMAT),
        timeEdit: dotNetFormatToLuxon(settings?.timeEditMask, DEFAULT_TIME_FORMAT),
        timeDisplay: dotNetFormatToLuxon(settings?.timeDisplayFormat, DEFAULT_TIME_FORMAT),
    };
}

export function tenantDateFormats(): TenantDateFormats {
    return current;
}

export function isTenantDateFormatName(format: string): format is TenantDateFormatName {
    return format === 'date' || format === 'dateTime' || format === 'dateTimeSeconds' || format === 'time';
}

/** The Luxon format behind a name, for the current tenant. */
export function resolveTenantDateFormat(name: TenantDateFormatName): string {
    switch (name) {
        case 'date':
            return current.dateDisplay;
        case 'time':
            return current.timeDisplay;
        case 'dateTime':
            return `${current.dateDisplay} ${current.timeDisplay}`;
        case 'dateTimeSeconds':
            return `${current.dateDisplay} ${withSeconds(current.timeDisplay)}`;
    }
}

function withSeconds(timeFormat: string): string {
    if (/s/.test(timeFormat)) {
        return timeFormat;
    }

    // HH:mm -> HH:mm:ss, hh:mm a -> hh:mm:ss a
    return /m+/.test(timeFormat) ? timeFormat.replace(/m+/, (minutes) => `${minutes}:ss`) : timeFormat;
}

/** Whatever a screen holds a date in, as a Luxon DateTime; null when there is no usable date. */
export function toDateTime(value: unknown): DateTime | null {
    if (value === null || value === undefined || value === '') {
        return null;
    }

    let result: DateTime;
    if (DateTime.isDateTime(value)) {
        result = value;
    } else if (value instanceof Date) {
        result = DateTime.fromJSDate(value);
    } else if (typeof value === 'string') {
        result = DateTime.fromISO(value);
    } else if (typeof value === 'number') {
        result = DateTime.fromMillis(value);
    } else {
        return null;
    }

    return result.isValid ? result : null;
}

/** A date as the tenant wants it shown. Empty text for no date. */
export function formatTenantDate(value: unknown, name: TenantDateFormatName = 'date'): string {
    const date = toDateTime(value);

    return date ? date.toFormat(resolveTenantDateFormat(name)) : '';
}

// ---------------------------------------------------------------------------------------------------------
// Typing a date (Date Edit Mask)
// ---------------------------------------------------------------------------------------------------------

// A date box always reads and writes Western digits and English month names, whatever language the screen
// is in, so that what is typed and what is parsed cannot disagree.
const EDIT_LOCALE = { locale: 'en-US', numberingSystem: 'latn' } as const;

/** yyyy-MM-dd (what the screens keep) as the text of a date box. */
export function formatEditDate(iso: string | null | undefined, mask: string = current.dateEdit): string {
    if (!iso) {
        return '';
    }

    const date = DateTime.fromISO(iso.slice(0, 10));

    return date.isValid ? date.reconfigure(EDIT_LOCALE).toFormat(mask) : '';
}

/**
 * The text of a date box as yyyy-MM-dd; '' when it is not (yet) a date. Lenient about leading zeros, so
 * 5/3/2026 is accepted for dd/MM/yyyy.
 */
export function parseEditDate(text: string | null | undefined, mask: string = current.dateEdit): string {
    const trimmed = (text ?? '').trim();
    if (!trimmed) {
        return '';
    }

    const lenient = mask.replace(/d+|M+/g, (token) => (token.length === 2 ? token[0] : token));
    const date = DateTime.fromFormat(trimmed, lenient, EDIT_LOCALE);

    // A year typed as "26" would otherwise be read as the year 26.
    return date.isValid && date.year >= 1000 ? date.toISODate() : '';
}

interface MaskPart {
    digits: number; // 0 for a separator
    text: string;
}

/** The mask as digit groups and separators, or null when it is not all digits (e.g. has a month name). */
function numericMaskParts(mask: string): MaskPart[] | null {
    const parts: MaskPart[] = [];
    // A whole run of one letter at a time, so MMM is not mistaken for MM followed by M.
    const pattern = /(d+|M+|y+)|([^A-Za-z']+)|(.)/g;
    let match: RegExpExecArray | null;

    while ((match = pattern.exec(mask))) {
        if (match[1]) {
            const letter = match[1][0];
            const numeric = letter === 'y' ? match[1].length === 2 || match[1].length === 4 : match[1].length <= 2;
            if (!numeric) {
                return null;
            }

            parts.push({ digits: letter === 'y' ? (match[1].length <= 2 ? 2 : 4) : 2, text: match[1] });
        } else if (match[2]) {
            parts.push({ digits: 0, text: match[2] });
        } else {
            return null;
        }
    }

    return parts.some((part) => part.digits > 0) ? parts : null;
}

/**
 * Puts the separators in while a date is being typed: 05032026 becomes 05/03/2026 for dd/MM/yyyy. A
 * separator typed by hand ends its group early (5/3/2026 stays as typed). A mask with a month name, or any
 * other letter group, is left exactly as typed.
 */
export function autoSeparateDate(text: string, mask: string = current.dateEdit): string {
    const parts = numericMaskParts(mask);
    if (!parts) {
        return text;
    }

    let result = '';
    let index = 0; // part being filled
    let filled = 0; // digits in it so far

    const skipSeparator = () => {
        if (index < parts.length && parts[index].digits === 0) {
            result += parts[index].text;
            index++;
        }
    };

    for (const ch of text) {
        if (index >= parts.length) {
            break;
        }

        if (/\d/.test(ch)) {
            if (parts[index].digits === 0) {
                skipSeparator();
                if (index >= parts.length) {
                    break;
                }
            }

            result += ch;
            filled++;

            if (filled === parts[index].digits) {
                index++;
                filled = 0;
                skipSeparator();
            }
        } else if (filled > 0) {
            // A separator typed before the group was full: 5/ closes the day.
            index++;
            filled = 0;
            skipSeparator();
        }
    }

    return result;
}
