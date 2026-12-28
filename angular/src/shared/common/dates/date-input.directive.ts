import { Directive, ElementRef, HostListener, OnDestroy, OnInit, forwardRef, inject } from '@angular/core';
import { ControlValueAccessor, NG_VALUE_ACCESSOR } from '@angular/forms';
import {
    DEFAULT_DATE_FORMAT,
    autoSeparateDate,
    formatEditDate,
    parseEditDate,
    tenantDateFormats,
} from '@shared/utils/tenant-date-format';

/**
 * Every date field, typed and shown in the tenant's Date Edit Mask (System Settings > General Settings), as every
 * date field was in legacy HRMS -- whatever the browser's language is. dd/MM/yyyy when the tenant has not set one.
 *
 * A native date field takes its format from the browser, not from the page: the same screen shows dd/mm/yyyy to one
 * person and mm/dd/yyyy -- or a month typed as "Sep" -- to the next. This turns the field into a plain text box that
 * reads and writes dd/MM/yyyy everywhere, and keeps the calendar button: pressing it (or Alt+Down) hands over to the
 * browser's own picker for the moment it is open.
 *
 * The value passed in and out is unchanged: the ISO date the screens already bind (yyyy-MM-dd, yyyy-MM-ddTHH:mm for
 * a date and time, yyyy-MM for a month). Nothing in a template has to change beyond listing this directive in the
 * component. A month field reads mm/yyyy, for the same reason: the browser spells the month out as "September".
 */
@Directive({
    selector: 'input[type=date], input[type=datetime-local], input[type=month]',
    providers: [
        {
            provide: NG_VALUE_ACCESSOR,
            useExisting: forwardRef(() => DateInputDirective),
            multi: true,
        },
    ],
})
export class DateInputDirective implements ControlValueAccessor, OnInit, OnDestroy {
    private readonly element: HTMLInputElement = inject(ElementRef).nativeElement;

    /**
     * What the field was before it became a text box: a day, a day and a time, or a month on its own. It is also
     * what the picker is handed back when one is opened.
     */
    private kind: FieldKind = 'date';

    /** The tenant's Date Edit Mask, as a Luxon format. */
    private readonly mask = tenantDateFormats().dateEdit;

    /**
     * True when the tenant chose a mask other than dd/MM/yyyy. The field then reads and writes that mask. A month
     * field has no day to order, so it stays mm/yyyy either way.
     */
    private get masked(): boolean {
        return this.kind !== 'month' && this.mask !== DEFAULT_DATE_FORMAT;
    }

    /** The last value handed out, in ISO. Kept so the picker can open on it and so blur can restore it. */
    private iso: string | null = null;

    /**
     * What the field held after the last keystroke it accepted. A keystroke that could only make an impossible date --
     * a 22nd month -- is undone back to this, so the field never shows a date it will not hand over.
     */
    private lastText = '';

    /** True only while the browser's own picker is up, when the field briefly holds a native value. */
    private picking = false;

    /**
     * While the picker is up the field is native, and a native field shows the browser's format. This is the same
     * date in the tenant's format, laid over it, so what is on screen does not change.
     */
    private pickerText: HTMLElement | null = null;

    /**
     * Whether the calendar is believed to be up. The browser does not say when it closes one, so this is kept from
     * what can be seen: it is up once asked for, and down again after a day is picked, Escape, leaving the field, or
     * a press of the mouse anywhere on the page (which closes it) other than on the calendar button.
     */
    private calendarUp = false;

    private propagateChange: (value: string | null) => void = () => undefined;
    private propagateTouched: () => void = () => undefined;

    ngOnInit(): void {
        this.kind = FieldKinds.includes(this.element.type as FieldKind) ? (this.element.type as FieldKind) : 'date';

        this.element.type = 'text';
        this.element.autocomplete = 'off';
        // A mask with a month name (dd-MMM-yyyy) needs letters, and has no fixed length.
        const numeric = !this.masked || !/[A-Za-z]{3,}/.test(this.mask.replace(/y+/g, ''));
        if (numeric) {
            this.element.setAttribute('inputmode', 'numeric');
        }

        this.element.maxLength = this.masked ? 40 : Lengths[this.kind];

        if (!this.element.placeholder) {
            this.element.placeholder = this.masked
                ? this.mask.toLowerCase() + (this.kind === 'datetime-local' ? ' hh:mm' : '')
                : Placeholders[this.kind];
        }

        // The calendar button, drawn on the field itself rather than by wrapping it in more markup: a wrapper would
        // sit between Angular and the element every screen already styles and measures.
        this.element.style.backgroundImage = CalendarIcon;
        this.element.style.backgroundRepeat = 'no-repeat';
        this.element.style.backgroundPosition = 'right 0.65rem center';
        this.element.style.backgroundSize = '16px 16px';
        this.element.style.paddingRight = '2.1rem';
    }

    // ------------------------------------------------------------------ ControlValueAccessor

    writeValue(value: unknown): void {
        this.iso = normalizeIso(value, this.kind);
        this.element.value = this.iso ? this.show(this.iso) : '';
        this.lastText = this.element.value;
        this.element.classList.remove(IncompleteClass);
    }

    registerOnChange(fn: (value: string | null) => void): void {
        this.propagateChange = fn;
    }

    registerOnTouched(fn: () => void): void {
        this.propagateTouched = fn;
    }

    setDisabledState(isDisabled: boolean): void {
        this.element.disabled = isDisabled;
    }

    // ------------------------------------------------------------------ typing

    @HostListener('input')
    onInput(): void {
        if (this.picking) {
            // A value straight from the picker is already ISO.
            this.commit(this.element.value || null);
            if (this.pickerText) {
                this.pickerText.textContent = this.iso ? this.show(this.iso) : '';
            }
            return;
        }

        const caret = this.element.selectionStart ?? this.element.value.length;
        const caretAtEnd = caret === this.element.value.length;

        let typed = this.element.value;
        if (caretAtEnd) {
            // Separators as they type, so nobody has to reach for the slash key.
            typed = this.separate(typed);
        }

        // A part that can no longer come good is refused at the keystroke that made it, rather than accepted and
        // quietly dropped at the end. Typing 01222026 used to leave "01/22/2026" sitting in the field -- a 22nd month,
        // so nothing was handed over, and the form then complained that the date was missing while showing one.
        if (this.cannotBeDate(typed)) {
            this.element.value = this.lastText;
            const at = Math.max(0, Math.min(caret - 1, this.lastText.length));
            this.element.setSelectionRange(at, at);
            return;
        }

        if (typed !== this.element.value) {
            this.element.value = typed;
        }

        this.lastText = this.element.value;

        // Nothing is marked wrong mid-word: "01/2" is a perfectly good start. Blur is where a field that never became
        // a date says so.
        this.element.classList.remove(IncompleteClass);

        this.commit(this.read(this.element.value));
    }

    @HostListener('blur')
    onBlur(): void {
        if (this.picking) {
            this.stopPicking();
        }

        // Tidied to the canonical form once they leave: "9/9/2026" typed in a hurry comes back as 09/09/2026.
        if (this.iso) {
            this.element.value = this.show(this.iso);
        }

        this.lastText = this.element.value;

        // Half a date left behind -- "01/2", or a 31st of February -- is marked here. Without it the field looks
        // filled while holding nothing, and the only hint is a "required" message on a field that plainly has text.
        this.element.classList.toggle(IncompleteClass, !!this.element.value && !this.iso);

        this.propagateTouched();
    }

    // ------------------------------------------------------------------ the browser's picker

    @HostListener('click', ['$event'])
    onClick(event: MouseEvent): void {
        // Only the calendar button at the end of the field; a click anywhere else is somebody placing the cursor.
        if (this.element.disabled || this.element.readOnly) {
            return;
        }

        if (!this.withinButton(event)) {
            // A click on the date itself while the calendar is up is somebody going back to typing: the press has
            // closed the calendar, so the field is put back and the cursor placed where they clicked.
            if (this.picking) {
                this.stopPicking();
                this.placeCaret(event.offsetX);
            }
            return;
        }

        // The button toggles. The press that led to this click has already closed the browser's calendar, as a
        // press anywhere outside it does; what is left is to put the field back and not open it again.
        if (this.calendarUp) {
            this.stopPicking();
            return;
        }

        this.openPicker();
    }

    @HostListener('document:mousedown', ['$event'])
    onMouseDownAnywhere(event: MouseEvent): void {
        if (this.calendarUp && !(event.target === this.element && this.withinButton(event))) {
            this.calendarUp = false;
        }
    }

    /** Puts the cursor between the two characters nearest to a point, measured from the field's left edge. */
    private placeCaret(offsetX: number): void {
        const style = getComputedStyle(this.element);
        const text = this.element.value;
        const x = offsetX - parseFloat(style.paddingLeft || '0');

        let index = text.length;
        const context = document.createElement('canvas').getContext('2d');
        if (context) {
            context.font = style.font;
            for (let i = 0; i < text.length; i++) {
                const middle = (context.measureText(text.slice(0, i)).width + context.measureText(text.slice(0, i + 1)).width) / 2;
                if (x < middle) {
                    index = i;
                    break;
                }
            }
        }

        this.element.focus();
        this.element.setSelectionRange(index, index);
    }

    private withinButton(event: MouseEvent): boolean {
        return event.offsetX > this.element.clientWidth - 34;
    }

    @HostListener('keydown', ['$event'])
    onKeyDown(event: KeyboardEvent): void {
        if (event.altKey && event.key === 'ArrowDown') {
            event.preventDefault();
            this.openPicker();
        } else if (event.key === 'Escape') {
            this.calendarUp = false;
        }
    }

    @HostListener('change')
    onChange(): void {
        if (this.picking) {
            this.commit(this.element.value || null);
            this.stopPicking();
        }
    }

    private openPicker(): void {
        // Already native: the calendar was closed without a day being picked (Escape, or a click elsewhere on the
        // field), which the browser does not report. Asked for again, it is simply shown again.
        if (!this.picking) {
            // The calendar is opened on the field itself: it is the one place the browser reliably hangs it from.
            this.showPickerText();
            this.picking = true;
            this.element.type = this.kind;
            this.element.value = this.iso ?? '';
        }

        this.calendarUp = true;

        try {
            (this.element as unknown as { showPicker?: () => void }).showPicker?.();
        } catch {
            // Refused (an old browser, or no user gesture behind this): the field is native for the moment, which is
            // its own way of picking a date, and blur puts it back.
        }
    }

    /**
     * Lays the date, in the tenant's format, over the field while it is native. The browser's own text under it is
     * hidden (see PickingClass), so the format on screen does not change for as long as the calendar is up.
     */
    private showPickerText(): void {
        ensurePickingStyle();

        const style = getComputedStyle(this.element);
        const text = this.pickerText ?? document.createElement('span');
        text.setAttribute('data-date-picker-text', '');
        text.setAttribute('aria-hidden', 'true');
        text.textContent = this.iso ? this.show(this.iso) : '';
        Object.assign(text.style, {
            position: 'absolute',
            font: style.font,
            left: this.element.offsetLeft + 'px',
            top: this.element.offsetTop + 'px',
            height: this.element.offsetHeight + 'px',
            display: 'flex',
            alignItems: 'center',
            paddingInlineStart: `calc(${style.paddingInlineStart} + ${style.borderInlineStartWidth})`,
            color: style.color,
            whiteSpace: 'nowrap',
            pointerEvents: 'none',
        });

        if (!this.pickerText) {
            this.element.insertAdjacentElement('afterend', text);
            this.pickerText = text;
        }

        this.element.classList.add(PickingClass);
    }

    private removePickerText(): void {
        this.pickerText?.remove();
        this.pickerText = null;
        this.element.classList.remove(PickingClass);
    }

    ngOnDestroy(): void {
        this.removePickerText();
    }

    private stopPicking(): void {
        this.picking = false;
        this.calendarUp = false;
        this.removePickerText();
        this.element.type = 'text';
        this.element.style.backgroundImage = CalendarIcon;
        this.element.value = this.iso ? this.show(this.iso) : '';
        this.lastText = this.element.value;
    }

    // ------------------------------------------------------------------ dd/MM/yyyy, or the tenant's mask

    private show(iso: string): string {
        return this.masked ? maskDisplay(iso, this.kind, this.mask) : display(iso, this.kind);
    }

    private separate(text: string): string {
        return this.masked ? maskPunctuate(text, this.kind, this.mask) : punctuate(text, this.kind);
    }

    private read(text: string): string | null {
        return this.masked ? maskParse(text, this.kind, this.mask) : parse(text, this.kind);
    }

    /**
     * The keystroke-by-keystroke refusal knows where the day and the month sit in dd/MM/yyyy. For any other mask a
     * date that cannot be is left to blur, which marks the field.
     */
    private cannotBeDate(text: string): boolean {
        return this.masked ? false : impossible(text, this.kind);
    }

    /** Hands out an ISO value, or null while what is typed is not yet a date -- which is what makes "required" fire. */
    private commit(iso: string | null): void {
        const bounded = withinMinMax(iso, this.element) ? iso : null;
        if (bounded === this.iso) {
            return;
        }

        this.iso = bounded;
        this.propagateChange(bounded);
    }
}

/** On the field while it is native: hides the browser's own rendering of the date, which is in its own format. */
const PickingClass = 'date-input-picking';

let pickingStyleAdded = false;

function ensurePickingStyle(): void {
    if (pickingStyleAdded) {
        return;
    }

    pickingStyleAdded = true;
    const style = document.createElement('style');
    style.textContent =
        'input.' + PickingClass + '{color:transparent !important}' +
        'input.' + PickingClass + '::-webkit-datetime-edit{opacity:0}' +
        // The native field brings a calendar button of its own; the one drawn on the field stays instead.
        'input.' + PickingClass + '::-webkit-calendar-picker-indicator{display:none}';
    document.head.appendChild(style);
}

/** The three native fields this stands in for: a day, a day and a time, and a month on its own. */
type FieldKind = 'date' | 'datetime-local' | 'month';

const FieldKinds: FieldKind[] = ['date', 'datetime-local', 'month'];

const Lengths: Record<FieldKind, number> = { date: 10, 'datetime-local': 16, month: 7 };

const Placeholders: Record<FieldKind, string> = {
    date: 'dd/mm/yyyy',
    'datetime-local': 'dd/mm/yyyy hh:mm',
    month: 'mm/yyyy',
};

/** A calendar, drawn in the field. Grey enough to read as a button without competing with the text. */
const CalendarIcon =
    "url(\"data:image/svg+xml;charset=utf-8,%3Csvg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 16 16' fill='none' stroke='%237e8299' stroke-width='1.3'%3E%3Crect x='1.6' y='2.8' width='12.8' height='11.6' rx='1.6'/%3E%3Cpath d='M1.6 6.2h12.8M5 1.6v2.4M11 1.6v2.4'/%3E%3C/svg%3E\")";

function pad(value: number, length = 2): string {
    return value.toString().padStart(length, '0');
}

/**
 * What arrives from a screen: the ISO string they bind, or occasionally a Date. Only the shape matters here -- the
 * value is handed straight back out in the same form, never reinterpreted in a time zone.
 */
function normalizeIso(value: unknown, kind: FieldKind): string | null {
    if (value === null || value === undefined || value === '') {
        return null;
    }

    if (value instanceof Date) {
        const month = `${value.getFullYear()}-${pad(value.getMonth() + 1)}`;
        if (kind === 'month') {
            return month;
        }

        const date = `${month}-${pad(value.getDate())}`;
        return kind === 'datetime-local' ? `${date}T${pad(value.getHours())}:${pad(value.getMinutes())}` : date;
    }

    const text = String(value);
    return text.substring(0, kind === 'month' ? 7 : kind === 'datetime-local' ? 16 : 10);
}

function display(iso: string, kind: FieldKind): string {
    const [datePart, timePart] = iso.split('T');
    const [year, month, day] = datePart.split('-');
    if (!year || !month) {
        return '';
    }

    if (kind === 'month') {
        return `${month}/${year}`;
    }

    if (!day) {
        return '';
    }

    const date = `${day}/${month}/${year}`;
    return kind === 'datetime-local' && timePart ? `${date} ${timePart.substring(0, 5)}` : date;
}

/**
 * Slashes and the colon put in as they type, so the field fills the way the format reads.
 *
 * A separator they typed themselves ends that part, short or not: "9/9/2026" is the 9th of September, not the digits
 * 992026 read off in fours. Only the year is left alone -- a year is the one part nobody writes short and means.
 */
function punctuate(text: string, kind: FieldKind): string {
    // Where the year starts, and so the one part a lone digit is never padded into.
    const yearAt = kind === 'month' ? 2 : 4;

    let digits = '';
    let part = '';

    for (const character of text) {
        if (character >= '0' && character <= '9') {
            part += character;
            continue;
        }

        if (part.length === 1 && digits.length !== yearAt) {
            part = '0' + part;
        }

        digits += part;
        part = '';
    }

    digits = (digits + part).substring(0, kind === 'month' ? 6 : kind === 'datetime-local' ? 12 : 8);

    if (kind === 'month') {
        return digits.length > 2 ? digits.substring(0, 2) + '/' + digits.substring(2, 6) : digits;
    }

    let out = digits.substring(0, 2);
    if (digits.length > 2) {
        out += '/' + digits.substring(2, 4);
    }
    if (digits.length > 4) {
        out += '/' + digits.substring(4, 8);
    }
    if (kind === 'datetime-local' && digits.length > 8) {
        out += ' ' + digits.substring(8, 10);
    }
    if (kind === 'datetime-local' && digits.length > 10) {
        out += ':' + digits.substring(10, 12);
    }

    return out;
}

/** Put on a field left holding something that is not a date, so it is obvious before anybody presses Save. */
const IncompleteClass = 'is-invalid';

/**
 * Whether what is now in the field can never become a date, so the keystroke behind it should be refused.
 *
 * Judged only on parts that are finished -- two digits for a day, a month, an hour or a minute, four for a year. A
 * part still being typed is left alone: "3" is the start of the 3rd or the 31st, and "1" of January, October,
 * November or December. Whether the day exists in that particular month is a separate question, answered by
 * <c>parse</c> once the month is known, because 31 is only wrong once February is typed beside it.
 */
function impossible(text: string, kind: FieldKind): boolean {
    const [datePart, timePart] = text.split(' ');
    const parts = datePart.split('/');

    if (kind === 'month') {
        return outOfRange(parts[0], 1, 12) || outOfRange(parts[1], 1, 9999, 4);
    }

    if (outOfRange(parts[0], 1, 31) || outOfRange(parts[1], 1, 12) || outOfRange(parts[2], 1, 9999, 4)) {
        return true;
    }

    if (kind !== 'datetime-local' || !timePart) {
        return false;
    }

    const [hour, minute] = timePart.split(':');
    return outOfRange(hour, 0, 23) || outOfRange(minute, 0, 59);
}

/** True once a part is as long as it will get and still outside what it could mean. */
function outOfRange(part: string | undefined, low: number, high: number, length = 2): boolean {
    if (part === undefined || part.length < length) {
        return false;
    }

    const value = Number(part);
    return !Number.isNaN(value) && (value < low || value > high);
}

/**
 * dd/MM/yyyy, and the ways people actually type it: dashes, dots, or nothing at all between the parts. A two-digit
 * year is refused rather than guessed -- "80" in a date of birth is not 2080, and nobody would notice the difference
 * until a length of service came out a century short.
 */
function parse(text: string, kind: FieldKind): string | null {
    const trimmed = (text ?? '').trim();
    if (!trimmed) {
        return null;
    }

    if (kind === 'month') {
        const monthMatch = trimmed.match(/^(\d{1,2})[\/\-. ]?(\d{4})$/);
        if (!monthMatch) {
            return null;
        }

        const onlyMonth = Number(monthMatch[1]);
        return onlyMonth >= 1 && onlyMonth <= 12 ? `${monthMatch[2]}-${pad(onlyMonth)}` : null;
    }

    const match = trimmed.match(/^(\d{1,2})[\/\-. ]?(\d{1,2})[\/\-. ]?(\d{4})(?:[ T,]+(\d{1,2}):?(\d{2}))?$/);
    if (!match) {
        return null;
    }

    const day = Number(match[1]);
    const month = Number(match[2]);
    const year = Number(match[3]);

    // A real day of a real month: 31/02 is not a date, however well it is spelled.
    const asDate = new Date(year, month - 1, day);
    if (asDate.getFullYear() !== year || asDate.getMonth() !== month - 1 || asDate.getDate() !== day) {
        return null;
    }

    const iso = `${pad(year, 4)}-${pad(month)}-${pad(day)}`;
    if (kind !== 'datetime-local') {
        return iso;
    }

    const hour = match[4] === undefined ? 0 : Number(match[4]);
    const minute = match[5] === undefined ? 0 : Number(match[5]);
    if (hour > 23 || minute > 59) {
        return null;
    }

    return `${iso}T${pad(hour)}:${pad(minute)}`;
}

/** The min and max a screen set on the field still hold: they were the browser's job until the field became text. */
function withinMinMax(iso: string | null, element: HTMLInputElement): boolean {
    if (!iso) {
        return true;
    }

    const min = bound(element.getAttribute('min'));
    const max = bound(element.getAttribute('max'));

    return (!min || iso >= min) && (!max || iso <= max);
}

/**
 * A min or max worth holding a date to: one that is itself a date. A screen that binds <c>[min]="nothing"</c> leaves
 * the attribute holding the word "null", and comparing against that refused every date typed into the field.
 */
function bound(value: string | null): string | null {
    return value && /^\d{4}-\d{2}/.test(value) ? value : null;
}

// ---------------------------------------------------------------------- a Date Edit Mask other than dd/MM/yyyy

/** An ISO value in the tenant's mask; a date and time keeps its HH:mm after the date. */
function maskDisplay(iso: string, kind: FieldKind, mask: string): string {
    const [datePart, timePart] = iso.split('T');
    const date = formatEditDate(datePart, mask);
    if (!date) {
        return '';
    }

    return kind === 'datetime-local' && timePart ? `${date} ${timePart.substring(0, 5)}` : date;
}

/** What was typed in the tenant's mask, as ISO; null while it is not a date. */
function maskParse(text: string, kind: FieldKind, mask: string): string | null {
    const trimmed = (text ?? '').trim();
    if (!trimmed) {
        return null;
    }

    if (kind !== 'datetime-local') {
        return parseEditDate(trimmed, mask) || null;
    }

    // The time is whatever follows the date: "05-03-2026 14:30". No time typed means midnight, as it does above.
    const withTime = /^(.*\S)\s+(\d{1,2}):?(\d{2})$/.exec(trimmed);
    const date = parseEditDate(withTime ? withTime[1] : trimmed, mask);
    if (!date) {
        return null;
    }

    const hour = withTime ? Number(withTime[2]) : 0;
    const minute = withTime ? Number(withTime[3]) : 0;
    if (hour > 23 || minute > 59) {
        return null;
    }

    return `${date}T${pad(hour)}:${pad(minute)}`;
}

/** Separators put in as they type, in the tenant's mask; then the space and the colon of a time. */
function maskPunctuate(text: string, kind: FieldKind, mask: string): string {
    if (kind !== 'datetime-local') {
        return autoSeparateDate(text, mask);
    }

    // A mask with a month name has no digits to count: left as typed.
    const probe = '99999999999999';
    if (autoSeparateDate(probe, mask) === probe) {
        return text;
    }

    // Where the date ends and the time begins: at the space they typed, or, typing digits straight through, after
    // as many digits as a date in this mask has.
    const space = text.search(/\s/);
    let split = space > 0 ? space : text.length;

    if (space <= 0) {
        const dateDigits = formatEditDate('2000-12-28', mask).replace(/\D/g, '').length;
        let seen = 0;

        for (let i = 0; i < text.length; i++) {
            if (/\d/.test(text[i]) && ++seen > dateDigits) {
                split = i;
                break;
            }
        }
    }

    const date = autoSeparateDate(text.substring(0, split), mask);
    const digits = text.substring(split).replace(/\D/g, '').substring(0, 4);
    if (!digits) {
        return space > 0 ? `${date} ` : date;
    }

    const time = digits.length > 2 ? `${digits.substring(0, 2)}:${digits.substring(2)}` : digits;

    return `${date} ${time}`;
}
