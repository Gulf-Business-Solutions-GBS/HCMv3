import { Directive, ElementRef, HostListener, inject } from '@angular/core';

/**
 * Legacy NameEn setter, in one place: on leaving Name (En), an empty Name (Ar) takes the same text.
 *
 * Legacy carried `NameAr = NameAr == "" || NameAr == null ? NameEn : NameAr;` in the NameEn setter of nearly
 * every master-data class. The rule only ever fills an EMPTY Arabic name: it never overwrites one, and a later
 * edit to the English name does not flow through. It runs on leaving the field, as legacy did on commit --
 * per keystroke it would copy only the first letter.
 *
 * Put it on the English input; the Arabic input is found by name in the same form (`NameEn` -> `NameAr`), so
 * the form's component needs no code of its own. The Arabic box is filled the way a user would fill it (its
 * value is set and an `input` event raised), so whatever binding the form uses -- `[(ngModel)]`, or
 * `[ngModel]` with `(ngModelChange)` -- sees the change and validation re-runs.
 *
 * The server applies the same rule on save (NameArFromNameEn in HCMv3.Core) for records that never pass
 * through a screen.
 */
@Directive({
    selector: 'input[nameArFromNameEn]',
})
export class NameArFromNameEnDirective {
    private readonly _english = inject<ElementRef<HTMLInputElement>>(ElementRef).nativeElement;

    @HostListener('blur')
    onLeave(): void {
        const english = this._english.value;
        if (!english || !english.trim()) {
            return;
        }

        const arabic = this.findArabicInput();
        if (!arabic || arabic.disabled || arabic.readOnly || arabic.value.trim()) {
            return;
        }

        arabic.value = english;
        arabic.dispatchEvent(new Event('input', { bubbles: true }));
    }

    private findArabicInput(): HTMLInputElement | null {
        const englishName = this._english.getAttribute('name');
        if (!englishName || !/En$/.test(englishName)) {
            return null;
        }

        const arabicName = englishName.replace(/En$/, 'Ar');
        const scope: ParentNode = this._english.form ?? document;
        return scope.querySelector<HTMLInputElement>(`input[name="${arabicName}"]`);
    }
}
