import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { PermissionCheckerService } from 'abp-ng2-module';
import { HelpMetadataServiceProxy } from '@shared/service-proxies/service-proxies';
import { of } from 'rxjs';
import { HelpField, HelpService } from './help.service';

/**
 * What these cover is the one thing that cannot be checked by reading the compiled help: whether
 * pressing F1 inside an open dialog finds the page that documents that dialog.
 *
 * Dialogs are not annotated -- nothing marks a create/edit form as documented -- so the service has
 * to recognise one from the ASP.NET Zero ids its inputs already carry. That recognition is worth a
 * test because it fails silently: a dialog it cannot name simply answers F1 with the screen behind
 * it, or with nothing, which is exactly what the feature looked like before it existed.
 */
describe('HelpService (F1 inside a dialog)', () => {
    let service: HelpService;
    let http: HttpTestingController;
    const added: HTMLElement[] = [];

    const INDEX = {
        dom: {
            Employee_Code: ['pa.employee.personal-info', 'pa.employee.edit'],
            Employee_FirstNameEn: ['pa.employee.edit'],
            Employee_LastNameEn: ['pa.employee.edit'],
            Nationality_Code: ['gmi.nationality.edit'],
        },
    };

    /** A dialog as Bootstrap leaves one when it is open, with the ids the real form carries. */
    function openDialog(ids: string[], zIndex = 1052): HTMLElement {
        const modal = document.createElement('div');
        modal.className = 'modal fade show';
        modal.style.zIndex = String(zIndex);
        for (const id of ids) {
            const input = document.createElement('input');
            input.id = id;
            modal.appendChild(input);
        }
        document.body.appendChild(modal);
        added.push(modal);
        return modal;
    }

    function pressF1(over: Element): void {
        over.dispatchEvent(new MouseEvent('mouseover', { bubbles: true }));
        document.dispatchEvent(new KeyboardEvent('keydown', { key: 'F1', bubbles: true }));
    }

    /** The service opens across two awaited fetches; let both land before asserting. */
    async function settle(): Promise<void> {
        await new Promise((resolve) => setTimeout(resolve));
    }

    beforeEach(() => {
        TestBed.configureTestingModule({
            providers: [
                HelpService,
                provideHttpClient(),
                provideHttpClientTesting(),
                { provide: PermissionCheckerService, useValue: { isGranted: () => false } },
                { provide: HelpMetadataServiceProxy, useValue: {} },
            ],
        });
        service = TestBed.inject(HelpService);
        http = TestBed.inject(HttpTestingController);
    });

    afterEach(() => {
        for (const el of added.splice(0)) el.remove();
        service.close();
        service.ngOnDestroy(); // the tests keep their injectors, and with them the F1 listener
        http.verify();
    });

    it('opens the page that documents the dialog, with no page registered behind it', async () => {
        const dialog = openDialog(['Employee_Code', 'Employee_FirstNameEn', 'Employee_LastNameEn']);

        pressF1(dialog.querySelector('#Employee_FirstNameEn')!);
        await settle();
        http.expectOne('assets/help/index.json').flush(INDEX);
        await settle();

        const request = http.expectOne('assets/help/en/pa.employee.edit.json');
        request.flush({
            helpId: 'pa.employee.edit',
            lang: 'en',
            title: 'Employee',
            entity: 'HCMv3.PersonnelAdministration.Employee',
            overviewHtml: '',
            aliasIndex: { 'dom:Employee_FirstNameEn': 'Employee.FirstNameEn' },
            fields: [],
        });
        await settle();

        expect(service.isOpen()).toBeTrue();
        expect(service.content()?.helpId).toBe('pa.employee.edit');
        expect(service.activeFieldId()).toBe('Employee.FirstNameEn');
    });

    it('prefers the page that matches most of the dialog, not the first that matches one field', async () => {
        // Employee_Code alone belongs to both the read view and the edit form; the rest decide it.
        const dialog = openDialog(['Employee_Code', 'Employee_FirstNameEn', 'Employee_LastNameEn']);

        pressF1(dialog);
        await settle();
        http.expectOne('assets/help/index.json').flush(INDEX);
        await settle();

        http.expectOne('assets/help/en/pa.employee.edit.json').flush({
            helpId: 'pa.employee.edit',
            lang: 'en',
            title: 'Employee',
            entity: 'HCMv3.PersonnelAdministration.Employee',
            overviewHtml: '',
            aliasIndex: {},
            fields: [],
        });
        await settle();

        expect(service.content()?.helpId).toBe('pa.employee.edit');
    });

    it('answers for the screen behind when the dialog is not documented', async () => {
        const host = document.createElement('div');
        host.innerHTML = '<span data-help-loc="Code">x</span>';
        document.body.appendChild(host);
        added.push(host);
        service.registerPage('pa.employee.personal-info', host);

        const dialog = openDialog(['SomeUndocumented_Thing']);

        pressF1(dialog);
        await settle();
        http.expectOne('assets/help/index.json').flush(INDEX);
        await settle();

        http.expectOne('assets/help/en/pa.employee.personal-info.json').flush({
            helpId: 'pa.employee.personal-info',
            lang: 'en',
            title: 'Personal Information',
            entity: 'HCMv3.PersonnelAdministration.Employee',
            overviewHtml: '',
            aliasIndex: {},
            fields: [],
        });
        await settle();

        expect(service.content()?.helpId).toBe('pa.employee.personal-info');
    });

    it('goes back to the screen once the dialog has closed', async () => {
        const host = document.createElement('div');
        document.body.appendChild(host);
        added.push(host);
        service.registerPage('pa.employee.personal-info', host);

        const dialog = openDialog(['Employee_FirstNameEn']);
        pressF1(dialog);
        await settle();
        http.expectOne('assets/help/index.json').flush(INDEX);
        await settle();
        http.expectOne('assets/help/en/pa.employee.edit.json').flush({
            helpId: 'pa.employee.edit',
            lang: 'en',
            title: 'Employee',
            entity: 'HCMv3.PersonnelAdministration.Employee',
            overviewHtml: '',
            aliasIndex: {},
            fields: [],
        });
        await settle();
        service.close();

        dialog.remove();
        pressF1(host);
        await settle();

        http.expectOne('assets/help/en/pa.employee.personal-info.json').flush({
            helpId: 'pa.employee.personal-info',
            lang: 'en',
            title: 'Personal Information',
            entity: 'HCMv3.PersonnelAdministration.Employee',
            overviewHtml: '',
            aliasIndex: {},
            fields: [],
        });
        await settle();

        expect(service.content()?.helpId).toBe('pa.employee.personal-info');
    });
});

/**
 * F1 has to answer for the caption as well as the control, however the form draws them: a label wired to
 * its input, a label wired to nothing, a grid cell that has only its column heading.
 */
describe('HelpService (what the user is pointing at)', () => {
    let service: HelpService;
    let http: HttpTestingController;
    let dialog: HTMLElement;
    let technical = false;
    const getEntitySchema = jasmine.createSpy('getEntitySchema');

    const field = (id: string, label: string, extra: Partial<HelpField> = {}): HelpField => ({
        id, label, section: 'Loan', aliases: [], rules: null, when: null, html: '<p>x</p>', adminHtml: '', stub: false, ...extra,
    });
    const PAGE = {
        helpId: 'pa.loan.edit',
        lang: 'en',
        title: 'Loan',
        entity: 'HCMv3.Loan',
        overviewHtml: '',
        aliasIndex: { 'dom:Loan_Amount': 'Loan.Amount', 'dom:Loan_StartDate': 'Loan.StartDate', 'dom:Loan_Level#': 'Loan.Balance' },
        fields: [
            field('Loan.Amount', 'Amount'),
            field('Loan.StartDate', 'Start Date'),
            field('Loan.Balance', 'Balance', { column: null }),
            field('LoanLine.WageTypeId', 'Wage Type', { column: { entity: 'HCMv3.LoanLine', property: 'WageTypeId' } }),
        ],
    };

    async function settle(): Promise<void> {
        await new Promise((resolve) => setTimeout(resolve));
    }

    /** F1 on a first press, with the index and the page fetched along the way. */
    async function f1(): Promise<string | null> {
        document.dispatchEvent(new KeyboardEvent('keydown', { key: 'F1', bubbles: true }));
        await settle();
        http.match('assets/help/index.json').forEach((r) =>
            r.flush({ dom: { Loan_Amount: ['pa.loan.edit'], Loan_StartDate: ['pa.loan.edit'] } })
        );
        await settle();
        http.match('assets/help/en/pa.loan.edit.json').forEach((r) => r.flush(PAGE));
        await settle();
        return service.activeFieldId();
    }

    const click = (selector: string): void => {
        const el = dialog.querySelector<HTMLElement>(selector)!;
        el.dispatchEvent(new MouseEvent('mousedown', { bubbles: true }));
        el.focus?.();
    };

    beforeEach(() => {
        technical = false;
        getEntitySchema.calls.reset();
        getEntitySchema.and.returnValue(
            of({ tableName: 'Loans', properties: [{ propertyName: 'Amount', columnName: 'Amount' }] })
        );
        TestBed.configureTestingModule({
            providers: [
                HelpService,
                provideHttpClient(),
                provideHttpClientTesting(),
                { provide: PermissionCheckerService, useValue: { isGranted: () => technical } },
                { provide: HelpMetadataServiceProxy, useValue: { getEntitySchema } },
            ],
        });
        service = TestBed.inject(HelpService);
        http = TestBed.inject(HttpTestingController);

        dialog = document.createElement('div');
        dialog.className = 'modal fade show';
        dialog.innerHTML = `
            <div class="mb-5"><label id="lblAmount" for="Loan_Amount">Amount *</label><input id="Loan_Amount" /></div>
            <div class="mb-5"><label for="Loan_StartDate">Start Date</label><input id="Loan_StartDate" disabled /></div>
            <div class="mb-5"><label class="loose">Balance :</label><input class="bare" /></div>
            <table>
                <thead><tr><th>No</th><th>Wage Type</th></tr></thead>
                <tbody><tr><td>1</td><td><input class="cell" /></td></tr></tbody>
            </table>`;
        document.body.appendChild(dialog);
    });

    afterEach(() => {
        dialog.remove();
        service.close();
        service.ngOnDestroy(); // the tests keep their injectors, and with them the F1 listener
        http.verify();
    });

    it('answers for a label by the input it is wired to', async () => {
        click('#lblAmount');
        expect(await f1()).toBe('Loan.Amount');
    });

    it('answers for the label of a disabled input, though the focus stays on another field', async () => {
        dialog.querySelector<HTMLElement>('#Loan_Amount')!.focus();
        click('label[for="Loan_StartDate"]');
        expect(await f1()).toBe('Loan.StartDate');
    });

    it('answers for a label wired to nothing by its words', async () => {
        click('label.loose');
        expect(await f1()).toBe('Loan.Balance');
    });

    it('answers for one of a numbered set of pickers', async () => {
        dialog.insertAdjacentHTML('beforeend', '<div><label for="Loan_Level3">Section</label><input id="Loan_Level3" /></div>');
        click('label[for="Loan_Level3"]');
        expect(await f1()).toBe('Loan.Balance');
    });

    it('answers for an input with no id by the label beside it', async () => {
        click('input.bare');
        expect(await f1()).toBe('Loan.Balance');
    });

    it('answers for a value on a read-only header by the caption above it', async () => {
        dialog.insertAdjacentHTML('beforeend', '<div><div class="text-muted">Balance</div><div class="value">120.000</div></div>');
        click('.value');
        expect(await f1()).toBe('Loan.Balance');
    });

    it('answers for a grid cell by its column heading', async () => {
        click('input.cell');
        expect(await f1()).toBe('LoanLine.WageTypeId');
    });

    it('follows the keyboard once the user tabs away from what they clicked', async () => {
        click('#lblAmount');
        document.dispatchEvent(new KeyboardEvent('keydown', { key: 'Tab', bubbles: true }));
        dialog.querySelector<HTMLElement>('input.cell')!.focus();
        expect(await f1()).toBe('LoanLine.WageTypeId');
    });

    it('shows the column behind the field without another click, to someone allowed to see it', async () => {
        technical = true;
        click('#Loan_Amount');
        await f1();
        expect(getEntitySchema).toHaveBeenCalledOnceWith('HCMv3.Loan');
        expect(service.isTechnicalOpen('Loan.Amount')).toBeTrue();
        expect(service.technicalInfo('Loan.Amount').column?.columnName).toBe('Amount');
    });

    it('says a worked-out value is not stored, and asks the server nothing', async () => {
        technical = true;
        click('input.bare');
        await f1();
        expect(service.technicalInfo('Loan.Balance').state).toBe('notStored');
        expect(getEntitySchema).not.toHaveBeenCalled();
    });

    it('asks nothing about columns for someone without the permission', async () => {
        click('#Loan_Amount');
        await f1();
        expect(service.isTechnicalOpen('Loan.Amount')).toBeFalse();
        expect(getEntitySchema).not.toHaveBeenCalled();
    });
});
