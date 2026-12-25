import { Directive, ElementRef, HostListener, inject, input } from '@angular/core';

type TextBox = HTMLInputElement | HTMLTextAreaElement;

/**
 * Two-way copy between an English box and its Arabic twin: on leaving either one, the other takes the same
 * text if it is still empty.
 *
 * Legacy carried `NameAr = NameAr == "" || NameAr == null ? NameEn : NameAr;` in the NameEn setter of nearly
 * every master-data class; this is that rule, plus the same thing in the other direction. It only ever fills an
 * EMPTY box: it never overwrites one, and a later edit does not flow through. It runs on leaving the field, as
 * legacy did on commit -- per keystroke it would copy only the first letter.
 *
 * Put it on the English input or textarea; the Arabic one is found by name in the same form (`NameEn` ->
 * `NameAr`, `ShortDescriptionEn` -> `ShortDescriptionAr`), so the form's component needs no code of its own and
 * the Arabic box needs no attribute. Where the pair is not named that way, name the Arabic box outright:
 * `nameArFromNameEn="TitleAr"` on `Title`. The other box is filled the way a user would fill it (its value is set and
 * an `input` event raised), so whatever binding the form uses -- `[(ngModel)]`, or `[ngModel]` with
 * `(ngModelChange)` -- sees the change and validation re-runs.
 *
 * The server applies the English -> Arabic half on save (NameArFromNameEn in HCMv3.Core) for records that never
 * pass through a screen.
 */
@Directive({
    selector: 'input[nameArFromNameEn], textarea[nameArFromNameEn]',
})
export class NameArFromNameEnDirective {
    /** The Arabic box's `name`, for a pair that is not `...En` / `...Ar`. Empty: derived from the English name. */
    readonly arabicName = input<string>('', { alias: 'nameArFromNameEn' });

    private readonly _english = inject<ElementRef<TextBox>>(ElementRef).nativeElement;

    @HostListener('blur')
    onLeaveEnglish(): void {
        copyIfEmpty(this._english, this.findArabic());
    }

    /**
     * Leaving the Arabic box. It carries no directive of its own, so this listens for `focusout` (which bubbles,
     * unlike `blur`) and acts only when the box being left is this English box's twin.
     */
    @HostListener('document:focusout', ['$event.target'])
    onLeaveAnywhere(target: EventTarget | null): void {
        if (!target || target === this._english) {
            return;
        }

        const arabic = this.findArabic();
        if (arabic && arabic === target) {
            copyIfEmpty(arabic, this._english);
        }
    }

    private findArabic(): TextBox | null {
        const arabicName = this.arabicName() || this.derivedArabicName();
        if (!arabicName) {
            return null;
        }

        const scope: ParentNode = this._english.form ?? document;
        return scope.querySelector<TextBox>(`input[name="${arabicName}"], textarea[name="${arabicName}"]`);
    }

    private derivedArabicName(): string | null {
        const englishName = this._english.getAttribute('name');
        return englishName && /En$/.test(englishName) ? englishName.replace(/En$/, 'Ar') : null;
    }
}

function copyIfEmpty(from: TextBox, to: TextBox | null): void {
    const text = from.value;
    if (!text || !text.trim()) {
        return;
    }

    if (!to || to.disabled || to.readOnly || to.value.trim()) {
        return;
    }

    to.value = text;
    to.dispatchEvent(new Event('input', { bubbles: true }));
}
