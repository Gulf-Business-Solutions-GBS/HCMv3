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
        </form>
    `,
})
class HostComponent {
    readonly nameEn = signal<string>('');
    readonly nameAr = signal<string>('');
}

describe('NameArFromNameEnDirective', () => {
    let fixture: ComponentFixture<HostComponent>;
    let host: HostComponent;

    const input = (name: string): HTMLInputElement => fixture.nativeElement.querySelector(`input[name="${name}"]`);

    async function typeAndLeaveEnglish(text: string): Promise<void> {
        const english = input('NameEn');
        english.value = text;
        english.dispatchEvent(new Event('input'));
        english.dispatchEvent(new Event('blur'));
        fixture.detectChanges();
        await fixture.whenStable();
    }

    beforeEach(async () => {
        await TestBed.configureTestingModule({ imports: [HostComponent] }).compileComponents();
        fixture = TestBed.createComponent(HostComponent);
        host = fixture.componentInstance;
        fixture.detectChanges();
        await fixture.whenStable();
    });

    it('should fill an empty Arabic name with the English name on leaving the English field', async () => {
        await typeAndLeaveEnglish('Kuwait');

        expect(host.nameAr()).toBe('Kuwait');
        expect(input('NameAr').value).toBe('Kuwait');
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
});
