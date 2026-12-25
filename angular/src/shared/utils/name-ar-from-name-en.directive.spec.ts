import { Component, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { FormsModule } from '@angular/forms';
import { NameArFromNameEnDirective } from './name-ar-from-name-en.directive';

/** The binding shape the product's forms use: one-way `[ngModel]` plus `(ngModelChange)` into a signal. */
@Component({
    imports: [FormsModule, NameArFromNameEnDirective],
    template: `
        <form>
            <input
                name="NameEn"
                nameArFromNameEn
                [ngModel]="nameEn()"
                (ngModelChange)="nameEn.set($event)" />
            <input name="NameAr" [ngModel]="nameAr()" (ngModelChange)="nameAr.set($event)" />
            <textarea
                name="Comments"
                nameArFromNameEn="CommentAr"
                [ngModel]="comments()"
                (ngModelChange)="comments.set($event)"></textarea>
            <textarea name="CommentAr" [ngModel]="commentAr()" (ngModelChange)="commentAr.set($event)"></textarea>
        </form>
    `,
})
class HostComponent {
    readonly nameEn = signal<string>('');
    readonly nameAr = signal<string>('');
    readonly comments = signal<string>('');
    readonly commentAr = signal<string>('');
}

describe('NameArFromNameEnDirective', () => {
    let fixture: ComponentFixture<HostComponent>;
    let host: HostComponent;

    const box = (name: string): HTMLInputElement => fixture.nativeElement.querySelector(`[name="${name}"]`);

    /** What a browser raises when a box loses focus: `blur` on the box, then `focusout`, which bubbles. */
    async function typeAndLeave(name: string, text: string): Promise<void> {
        const target = box(name);
        target.value = text;
        target.dispatchEvent(new Event('input'));
        target.dispatchEvent(new Event('blur'));
        target.dispatchEvent(new Event('focusout', { bubbles: true }));
        fixture.detectChanges();
        await fixture.whenStable();
    }

    const typeAndLeaveEnglish = (text: string): Promise<void> => typeAndLeave('NameEn', text);

    beforeEach(async () => {
        await TestBed.configureTestingModule({ imports: [HostComponent] }).compileComponents();
        fixture = TestBed.createComponent(HostComponent);
        // Attached, as a real screen is: leaving the Arabic box is heard on the document.
        document.body.appendChild(fixture.nativeElement);
        host = fixture.componentInstance;
        fixture.detectChanges();
        await fixture.whenStable();
    });

    afterEach(() => {
        fixture.nativeElement.remove();
    });

    it('should fill an empty Arabic name with the English name on leaving the English field', async () => {
        await typeAndLeaveEnglish('Kuwait');

        expect(host.nameAr()).toBe('Kuwait');
        expect(box('NameAr').value).toBe('Kuwait');
    });

    it('should leave an Arabic name that is already filled', async () => {
        host.nameAr.set('الكويت');
        fixture.detectChanges();
        await fixture.whenStable();

        await typeAndLeaveEnglish('Kuwait');

        expect(host.nameAr()).toBe('الكويت');
    });

    it('should not follow a later change to the English name', async () => {
        await typeAndLeaveEnglish('Kuwait');
        await typeAndLeaveEnglish('State of Kuwait');

        expect(host.nameAr()).toBe('Kuwait');
    });

    it('should do nothing while the English name is blank', async () => {
        await typeAndLeaveEnglish('   ');

        expect(host.nameAr()).toBe('');
    });

    it('should fill an empty English name with the Arabic name on leaving the Arabic field', async () => {
        await typeAndLeave('NameAr', 'الكويت');

        expect(host.nameEn()).toBe('الكويت');
        expect(box('NameEn').value).toBe('الكويت');
    });

    it('should leave an English name that is already filled', async () => {
        host.nameEn.set('Kuwait');
        fixture.detectChanges();
        await fixture.whenStable();

        await typeAndLeave('NameAr', 'الكويت');

        expect(host.nameEn()).toBe('Kuwait');
    });

    it('should not follow a later change to the Arabic name', async () => {
        await typeAndLeave('NameAr', 'الكويت');
        await typeAndLeave('NameAr', 'دولة الكويت');

        expect(host.nameEn()).toBe('الكويت');
    });

    it('should do nothing while the Arabic name is blank', async () => {
        await typeAndLeave('NameAr', '   ');

        expect(host.nameEn()).toBe('');
    });

    it('should copy both ways between a pair named outright, textareas included', async () => {
        await typeAndLeave('Comments', 'Office closed');
        expect(host.commentAr()).toBe('Office closed');

        host.comments.set('');
        fixture.detectChanges();
        await fixture.whenStable();

        await typeAndLeave('CommentAr', 'المكتب مغلق');
        expect(host.comments()).toBe('المكتب مغلق');
    });

    it('should not copy into a different pair', async () => {
        await typeAndLeave('NameAr', 'الكويت');

        expect(host.comments()).toBe('');
        expect(host.commentAr()).toBe('');
    });
});
