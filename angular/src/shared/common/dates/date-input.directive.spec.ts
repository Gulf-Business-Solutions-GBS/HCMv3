import { Component, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { setTenantDateFormats } from '@shared/utils/tenant-date-format';
import { DateInputDirective } from './date-input.directive';

@Component({
    template: `<input type="date" name="startDate" [ngModel]="value()" (ngModelChange)="value.set($event)" />`,
    imports: [FormsModule, DateInputDirective],
})
class DateHostComponent {
    readonly value = signal<string | null>(null);
}

@Component({
    template: `<input type="datetime-local" name="when" [ngModel]="value()" (ngModelChange)="value.set($event)" />`,
    imports: [FormsModule, DateInputDirective],
})
class DateTimeHostComponent {
    readonly value = signal<string | null>(null);
}

@Component({
    template: `<input type="month" name="month" [ngModel]="value()" (ngModelChange)="value.set($event)" />`,
    imports: [FormsModule, DateInputDirective],
})
class MonthHostComponent {
    readonly value = signal<string | null>(null);
}

/** ngModel writes through a microtask, and a value written back reaches the field on the next change detection. */
function settle(fixture: ComponentFixture<unknown>): Promise<void> {
    return fixture.whenStable().then(() => {
        fixture.detectChanges();
    });
}

describe('DateInputDirective', () => {
    let fixture: ComponentFixture<DateHostComponent>;
    let host: DateHostComponent;
    let input: HTMLInputElement;

    async function type(text: string): Promise<void> {
        input.value = text;
        input.setSelectionRange(text.length, text.length);
        input.dispatchEvent(new Event('input'));
        await settle(fixture);
    }

    beforeEach(async () => {
        await TestBed.configureTestingModule({ imports: [DateHostComponent] }).compileComponents();

        fixture = TestBed.createComponent(DateHostComponent);
        fixture.autoDetectChanges(true);
        await fixture.whenStable();

        host = fixture.componentInstance;
        input = fixture.nativeElement.querySelector('input');
    });

    it('turns the native date field into a text box that says how to type it', () => {
        expect(input.type).toBe('text');
        expect(input.placeholder).toBe('dd/mm/yyyy');
    });

    it('shows a value it is given as dd/MM/yyyy', async () => {
        host.value.set('2026-09-24');
        await settle(fixture);

        expect(input.value).toBe('24/09/2026');
    });

    it('hands back the ISO date for a day typed as dd/MM/yyyy', async () => {
        await type('24/09/2026');

        expect(host.value()).toBe('2026-09-24');
    });

    it('puts the slashes in while they type', async () => {
        await type('24092026');

        expect(input.value).toBe('24/09/2026');
        expect(host.value()).toBe('2026-09-24');
    });

    it('reads 09 as September rather than as the day', async () => {
        await type('01/09/2026');

        expect(host.value()).toBe('2026-09-01');
    });

    it('holds nothing back while the date is half typed', async () => {
        await type('24/09');

        expect(host.value()).toBeNull();
    });

    it('refuses a day that month does not have', async () => {
        await type('31/02/2026');

        expect(host.value()).toBeNull();
    });

    it('refuses a two-digit year rather than guessing the century', async () => {
        await type('24/09/26');

        expect(host.value()).toBeNull();
    });

    it('clears the value when the field is emptied', async () => {
        await type('24/09/2026');
        await type('');

        expect(host.value()).toBeNull();
    });

    it('tidies what they typed once they leave the field', async () => {
        await type('9/9/2026');
        input.dispatchEvent(new Event('blur'));
        await settle(fixture);

        expect(input.value).toBe('09/09/2026');
        expect(host.value()).toBe('2026-09-09');
    });

    it('refuses a date beyond the latest the screen allows', async () => {
        input.setAttribute('max', '2026-09-30');

        await type('01/10/2026');

        expect(host.value()).toBeNull();
    });

    // What [min]="null" in a template leaves behind: the attribute holding the word "null". On the leave screen's
    // Amend form that refused every date typed, and the server then said it could not read a date.
    it('takes no notice of an earliest or latest date that is not a date', async () => {
        input.setAttribute('min', 'null');
        input.setAttribute('max', 'undefined');

        await type('01/10/2026');

        expect(host.value()).toBe('2026-10-01');
    });

    // The 22nd month, typed on the exit permit screen by somebody expecting mm/dd/yyyy. It used to sit in the field
    // looking like a date while nothing was handed over, so the form said the date was missing.
    it('will not let a month past December be typed', async () => {
        await type('01/2');
        await type('01/22');

        expect(input.value).toBe('01/2');
        expect(host.value()).toBeNull();
    });

    it('will not let a day past the 31st be typed', async () => {
        await type('3');
        await type('32');

        expect(input.value).toBe('3');
    });

    it('will not let a day or a month be typed as zero', async () => {
        await type('0');
        await type('00');

        expect(input.value).toBe('0');
    });

    it('takes the second digit once it makes a month there is', async () => {
        await type('01/1');
        await type('01/12');
        await type('01/12/2026');

        expect(host.value()).toBe('2026-12-01');
    });

    it('marks a field left holding half a date', async () => {
        await type('01/2');
        input.dispatchEvent(new Event('blur'));
        await settle(fixture);

        expect(input.classList).toContain('is-invalid');
        expect(host.value()).toBeNull();
    });

    it('stops marking it as soon as they go back to it', async () => {
        await type('01/2');
        input.dispatchEvent(new Event('blur'));
        await settle(fixture);
        await type('01/02');

        expect(input.classList).not.toContain('is-invalid');
    });

    it('leaves a finished date unmarked', async () => {
        await type('24/09/2026');
        input.dispatchEvent(new Event('blur'));
        await settle(fixture);

        expect(input.classList).not.toContain('is-invalid');
    });

    describe('with the calendar open', () => {
        const shownText = () => fixture.nativeElement.querySelector('[data-date-picker-text]') as HTMLElement | null;

        beforeEach(() => {
            spyOn(HTMLInputElement.prototype as unknown as { showPicker: () => void }, 'showPicker').and.stub();
        });

        async function open(): Promise<void> {
            input.dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowDown', altKey: true }));
            await settle(fixture);
        }

        async function pick(iso: string): Promise<void> {
            input.value = iso;
            input.dispatchEvent(new Event('input'));
            input.dispatchEvent(new Event('change'));
            await settle(fixture);
        }

        it('should open the calendar on the field itself, so it hangs under the field', async () => {
            await type('24/09/2026');

            await open();

            expect(input.type).toBe('date');
            expect(input.value).toBe('2026-09-24');
        });

        /** A press and a click on the calendar button, at the end of the field. */
        async function clickButton(): Promise<void> {
            const at = { bubbles: true, clientX: input.getBoundingClientRect().right - 10, clientY: input.getBoundingClientRect().top + 5 };
            input.dispatchEvent(new MouseEvent('mousedown', at));
            input.dispatchEvent(new MouseEvent('click', at));
            await settle(fixture);
        }

        /** A press and a click on the date itself, a given distance from the field's left edge. */
        async function clickText(fromLeft: number): Promise<void> {
            const at = { bubbles: true, clientX: input.getBoundingClientRect().left + fromLeft, clientY: input.getBoundingClientRect().top + 5 };
            input.dispatchEvent(new MouseEvent('mousedown', at));
            input.dispatchEvent(new MouseEvent('click', at));
            await settle(fixture);
        }

        it('should go back to typing when the date is clicked while the calendar is open', async () => {
            await type('24/09/2026');
            await clickButton();

            await clickText(3);

            expect(input.type).toBe('text');
            expect(input.value).toBe('24/09/2026');
            expect(shownText()).toBeNull();
        });

        it('should put the cursor where the date was clicked', async () => {
            await type('24/09/2026');
            await clickButton();

            await clickText(1);

            expect(document.activeElement).toBe(input);
            expect(input.selectionStart).toBe(0);
            expect(input.selectionEnd).toBe(0);
        });

        it('should put the cursor at the end when the click is past the date', async () => {
            await type('24/09/2026');
            await clickButton();

            await clickText(input.clientWidth - 40);

            expect(input.selectionStart).toBe(10);
        });

        it('should open the calendar on the next click of its button after the date was clicked', async () => {
            const showPicker = (HTMLInputElement.prototype as unknown as { showPicker: jasmine.Spy }).showPicker;
            await clickButton();
            await clickText(3);

            await clickButton();

            expect(showPicker).toHaveBeenCalledTimes(2);
            expect(input.type).toBe('date');
        });

        it('should close the calendar when its button is clicked while it is open', async () => {
            const showPicker = (HTMLInputElement.prototype as unknown as { showPicker: jasmine.Spy }).showPicker;
            await type('24/09/2026');
            await clickButton();

            await clickButton();

            expect(showPicker).toHaveBeenCalledTimes(1);
            expect(input.type).toBe('text');
            expect(input.value).toBe('24/09/2026');
            expect(shownText()).toBeNull();
        });

        it('should open the calendar on the third click of its button', async () => {
            const showPicker = (HTMLInputElement.prototype as unknown as { showPicker: jasmine.Spy }).showPicker;
            await clickButton();
            await clickButton();

            await clickButton();

            expect(showPicker).toHaveBeenCalledTimes(2);
            expect(input.type).toBe('date');
        });

        it('should open the calendar again after a click elsewhere on the page closed it', async () => {
            const showPicker = (HTMLInputElement.prototype as unknown as { showPicker: jasmine.Spy }).showPicker;
            await clickButton();
            document.body.dispatchEvent(new MouseEvent('mousedown', { bubbles: true }));

            await clickButton();

            expect(showPicker).toHaveBeenCalledTimes(2);
            expect(input.type).toBe('date');
        });

        it('should open the calendar again after Escape closed it', async () => {
            const showPicker = (HTMLInputElement.prototype as unknown as { showPicker: jasmine.Spy }).showPicker;
            await clickButton();
            input.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape' }));

            await clickButton();

            expect(showPicker).toHaveBeenCalledTimes(2);
        });

        it('should open the calendar again when asked a second time', async () => {
            const showPicker = (HTMLInputElement.prototype as unknown as { showPicker: jasmine.Spy }).showPicker;
            await type('24/09/2026');
            await open();

            await open();

            expect(showPicker).toHaveBeenCalledTimes(2);
            expect(input.value).toBe('2026-09-24');
            expect(shownText()?.textContent).toBe('24/09/2026');
        });

        it('should go on showing the date in the same format', async () => {
            await type('24/09/2026');

            await open();

            expect(shownText()?.textContent).toBe('24/09/2026');
        });

        it('should hide the date as the browser writes it', async () => {
            await type('24/09/2026');

            await open();

            expect(getComputedStyle(input).color).toBe('rgba(0, 0, 0, 0)');
        });

        it('should lay the shown date over the field', async () => {
            await type('24/09/2026');

            await open();

            expect(shownText()!.previousElementSibling).toBe(input);
            expect(Math.round(shownText()!.getBoundingClientRect().top)).toBe(Math.round(input.getBoundingClientRect().top));
        });

        it('should take the day picked and show it in the same format', async () => {
            await type('24/09/2026');
            await open();

            await pick('2026-10-05');

            expect(host.value()).toBe('2026-10-05');
            expect(input.type).toBe('text');
            expect(input.value).toBe('05/10/2026');
            expect(shownText()).toBeNull();
        });

        it('should put the field back as it was when it is left without picking', async () => {
            await type('24/09/2026');
            await open();

            input.dispatchEvent(new Event('blur'));
            await settle(fixture);

            expect(input.type).toBe('text');
            expect(input.value).toBe('24/09/2026');
            expect(shownText()).toBeNull();
            expect(getComputedStyle(input).color).not.toBe('rgba(0, 0, 0, 0)');
        });
    });
});

describe('DateInputDirective on a date and time', () => {
    let fixture: ComponentFixture<DateTimeHostComponent>;
    let host: DateTimeHostComponent;
    let input: HTMLInputElement;

    beforeEach(async () => {
        await TestBed.configureTestingModule({ imports: [DateTimeHostComponent] }).compileComponents();

        fixture = TestBed.createComponent(DateTimeHostComponent);
        fixture.autoDetectChanges(true);
        await fixture.whenStable();

        host = fixture.componentInstance;
        input = fixture.nativeElement.querySelector('input');
    });

    it('shows the day before the time', async () => {
        host.value.set('2026-09-24T07:30');
        await settle(fixture);

        expect(input.value).toBe('24/09/2026 07:30');
    });

    it('hands back the day and the time it was given', async () => {
        input.value = '24/09/2026 07:30';
        input.setSelectionRange(16, 16);
        input.dispatchEvent(new Event('input'));
        await settle(fixture);

        expect(host.value()).toBe('2026-09-24T07:30');
    });
});

describe('DateInputDirective on a month', () => {
    let fixture: ComponentFixture<MonthHostComponent>;
    let host: MonthHostComponent;
    let input: HTMLInputElement;

    async function type(text: string): Promise<void> {
        input.value = text;
        input.setSelectionRange(text.length, text.length);
        input.dispatchEvent(new Event('input'));
        await settle(fixture);
    }

    beforeEach(async () => {
        await TestBed.configureTestingModule({ imports: [MonthHostComponent] }).compileComponents();

        fixture = TestBed.createComponent(MonthHostComponent);
        fixture.autoDetectChanges(true);
        await fixture.whenStable();

        host = fixture.componentInstance;
        input = fixture.nativeElement.querySelector('input');
    });

    it('asks for the month in figures rather than by name', () => {
        expect(input.type).toBe('text');
        expect(input.placeholder).toBe('mm/yyyy');
    });

    it('shows a stored month as mm/yyyy', async () => {
        host.value.set('2026-09');
        await settle(fixture);

        expect(input.value).toBe('09/2026');
    });

    it('hands back the month they typed', async () => {
        await type('092026');

        expect(input.value).toBe('09/2026');
        expect(host.value()).toBe('2026-09');
    });

    it('takes a month typed short, with its own slash', async () => {
        await type('9/2026');

        expect(host.value()).toBe('2026-09');
    });

    it('refuses a month there is no such thing as', async () => {
        await type('13/2026');

        expect(host.value()).toBeNull();
    });

    it('holds nothing back while the year is half typed', async () => {
        await type('09/20');

        expect(host.value()).toBeNull();
    });
});

describe('DateInputDirective with a Date Edit Mask set in General Settings', () => {
    async function build<T>(component: new () => T, mask: string) {
        setTenantDateFormats({ dateEditMask: mask });
        await TestBed.configureTestingModule({ imports: [component] }).compileComponents();

        const fixture = TestBed.createComponent(component);
        fixture.autoDetectChanges(true);
        await fixture.whenStable();

        const input: HTMLInputElement = fixture.nativeElement.querySelector('input');
        const type = async (text: string): Promise<void> => {
            input.value = text;
            input.setSelectionRange(text.length, text.length);
            input.dispatchEvent(new Event('input'));
            await settle(fixture);
        };

        return { fixture, host: fixture.componentInstance, input, type };
    }

    afterEach(() => setTenantDateFormats(null));

    it('says how to type a date in that mask', async () => {
        const { input } = await build(DateHostComponent, 'MM/dd/yyyy');

        expect(input.type).toBe('text');
        expect(input.placeholder).toBe('mm/dd/yyyy');
    });

    it('shows a stored date in the mask', async () => {
        const { fixture, host, input } = await build(DateHostComponent, 'MM/dd/yyyy');

        host.value.set('2026-09-24');
        await settle(fixture);

        expect(input.value).toBe('09/24/2026');
    });

    it('hands back the ISO date for a day typed in the mask', async () => {
        const { host, type } = await build(DateHostComponent, 'MM/dd/yyyy');

        await type('09/24/2026');

        expect(host.value()).toBe('2026-09-24');
    });

    it('puts the separators of the mask in as they type', async () => {
        const { host, input, type } = await build(DateHostComponent, 'yyyy-MM-dd');

        await type('20260924');

        expect(input.value).toBe('2026-09-24');
        expect(host.value()).toBe('2026-09-24');
    });

    it('takes a mask with a month name', async () => {
        const { fixture, host, input, type } = await build(DateHostComponent, 'dd-MMM-yyyy');

        host.value.set('2026-09-24');
        await settle(fixture);
        expect(input.value).toBe('24-Sep-2026');

        await type('05-Mar-2027');
        expect(host.value()).toBe('2027-03-05');
    });

    it('holds nothing back while the date is half typed, and marks it when left', async () => {
        const { host, input, type } = await build(DateHostComponent, 'MM/dd/yyyy');

        await type('09/2');
        expect(host.value()).toBeNull();

        input.dispatchEvent(new Event('blur'));
        expect(input.classList).toContain('is-invalid');
    });

    it('refuses a day that month does not have', async () => {
        const { host, type } = await build(DateHostComponent, 'MM/dd/yyyy');

        await type('02/31/2026');

        expect(host.value()).toBeNull();
    });

    it('shows a date and time with the day in the mask and the time after it', async () => {
        const { fixture, host, input } = await build(DateTimeHostComponent, 'MM/dd/yyyy');

        host.value.set('2026-09-24T14:30');
        await settle(fixture);

        expect(input.value).toBe('09/24/2026 14:30');
    });

    it('hands back the day and the time typed in the mask', async () => {
        const { host, input, type } = await build(DateTimeHostComponent, 'MM/dd/yyyy');

        await type('092420261430');

        expect(input.value).toBe('09/24/2026 14:30');
        expect(host.value()).toBe('2026-09-24T14:30');
    });

    it('leaves a month field as mm/yyyy', async () => {
        const { fixture, host, input } = await build(MonthHostComponent, 'yyyy-MM-dd');

        host.value.set('2026-09');
        await settle(fixture);

        expect(input.placeholder).toBe('mm/yyyy');
        expect(input.value).toBe('09/2026');
    });
});
