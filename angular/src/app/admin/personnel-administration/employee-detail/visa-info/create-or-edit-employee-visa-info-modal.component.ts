import { Component, computed, inject, output, signal, viewChild } from '@angular/core';
import { AppComponentBase } from '@shared/common/app-component-base';
import {
    CreateOrEditEmployeeVisaInfoDto,
    EmployeeVisaInfosServiceProxy,
    GetAllSimpleLookupsInput,
    GetEmployeeVisaInfoEmployeesInput,
    PassportTypesServiceProxy,
    SimpleLookupDto,
} from '@shared/service-proxies/service-proxies';
import { ModalDirective } from 'ngx-bootstrap/modal';
import { finalize } from 'rxjs/operators';
import { AppBsModalDirective } from '@shared/common/appBsModal/app-bs-modal.directive';
import { FormsModule } from '@angular/forms';
import { ValidationMessagesComponent } from '@shared/utils/validation-messages.component';
import { ButtonBusyDirective } from '@shared/utils/button-busy.directive';
import { LocalizePipe } from '@shared/common/pipes/localize.pipe';
import { DateTime } from 'luxon';
import { SelectModule } from 'primeng/select';

/**
 * One visa record of an employee, laid out as legacy (LHRMS) EmployeeVisaInfo_DetailView, "Employee Visa/Wazara Form
 * Informations": Employee; Residency Information (Visa Number, Residency Number, Passport Type, Issue Place of
 * Passport, Passport Issue / Expiry Date); Company Related Information (Authorized Sign, Current Contract Salary, New
 * Profession, New Profession Arabic); Previous Company Information (Old Company Name, Old Sponsor Name, Old
 * Profession); Old Company Information (Old File / Contract / License Number, Old Contract Salary, Old Residency
 * Period); Other Information (Entry (First Time), Termination Date, Start Date, End Date).
 *
 * <p>Legacy hides Current File / Contract / License No, MOI File Number, Current Residency Period and Type Of
 * Passport from the form, so they are not shown here either; an edit sends back whatever they already hold. Legacy
 * has no calculated fields on this record.</p>
 *
 * <p>Legacy kept a visa history per employee (renewals, transfers between sponsors), so this edits a single row of
 * that history. Opened two ways: from inside an employee's record (employee given, shown read-only) or from the
 * Personnel Administration "Visa Info" list (no employee given, chosen here from every employee, as legacy's
 * lookup).</p>
 */
import { NameArFromNameEnDirective } from '@shared/utils/name-ar-from-name-en.directive';
import { DateInputDirective } from '@shared/common/dates/date-input.directive';

@Component({
    selector: 'createOrEditEmployeeVisaInfoModal',
    templateUrl: './create-or-edit-employee-visa-info-modal.component.html',
    imports: [
        DateInputDirective,
        NameArFromNameEnDirective,
        AppBsModalDirective,
        FormsModule,
        ValidationMessagesComponent,
        ButtonBusyDirective,
        LocalizePipe,
        SelectModule,
    ],
})
export class CreateOrEditEmployeeVisaInfoModalComponent extends AppComponentBase {
    private _service = inject(EmployeeVisaInfosServiceProxy);
    private _passportTypesService = inject(PassportTypesServiceProxy);

    readonly modal = viewChild<ModalDirective>('createOrEditModal');
    readonly modalSave = output<void>();

    readonly active = signal<boolean>(false);
    readonly saving = signal<boolean>(false);
    readonly record = signal<CreateOrEditEmployeeVisaInfoDto>(new CreateOrEditEmployeeVisaInfoDto());
    readonly passportTypes = signal<SimpleLookupDto[]>([]);

    /** True when opened from the list, so the employee is chosen (or changed) in the dialog. */
    readonly choosesEmployee = signal<boolean>(false);
    readonly employees = signal<SimpleLookupDto[]>([]);
    readonly employeeOptions = computed(() =>
        this.employees().map((e) => ({ id: e.id, label: this.employeeLabel(e.code, e.nameEn) }))
    );
    /** The employee's code and name, shown read-only when the dialog belongs to one person. */
    readonly employeeName = signal<string>('');

    /**
     * @param employeeId whose record this is, or undefined to choose the employee in the dialog.
     * @param id the record to edit, or omitted to add one.
     */
    show(employeeId: number | undefined, id?: number): void {
        this.choosesEmployee.set(!employeeId);
        this.employeeName.set('');
        this.active.set(true);
        this.loadLookups();
        this.loadEmployees(employeeId);

        if (!id) {
            // Legacy AfterConstruction: Start Date and End Date both start as today.
            const today = DateTime.local().startOf('day');
            const record = new CreateOrEditEmployeeVisaInfoDto();
            record.employeeId = employeeId;
            record.startDate = today;
            record.endDate = today;
            this.record.set(record);
            this.modal().show();
        } else {
            this._service.getEmployeeVisaInfoForEdit(id).subscribe((result) => {
                this.record.set(result.employeeVisaInfo);
                this.employeeName.set(this.employeeLabel(result.employeeCode, result.employeeFullNameEn));
                this.employees.set(
                    this.withEmployee(
                        this.employees(),
                        new SimpleLookupDto({
                            id: result.employeeVisaInfo.employeeId,
                            code: result.employeeCode,
                            nameEn: result.employeeFullNameEn,
                            nameAr: undefined,
                        })
                    )
                );
                this.modal().show();
            });
        }
    }

    /** Legacy's Employee lookup has no criteria: every employee is offered. */
    private loadEmployees(employeeId: number | undefined): void {
        this._service
            .getEmployeesForLookup(new GetEmployeeVisaInfoEmployeesInput({ filter: undefined }))
            .subscribe((result) => {
                const current = this.employees().find((e) => e.id === this.record().employeeId);
                this.employees.set(current ? this.withEmployee(result.items, current) : result.items);
                // Opened from an employee's record to add a row: name that employee.
                if (employeeId && !this.employeeName()) {
                    const employee = result.items.find((e) => e.id === employeeId);
                    if (employee) {
                        this.employeeName.set(this.employeeLabel(employee.code, employee.nameEn));
                    }
                }
            });
    }

    /** The record's own employee stays selectable even if the lookup has not come back yet. */
    private withEmployee(items: SimpleLookupDto[], employee: SimpleLookupDto): SimpleLookupDto[] {
        return items.some((e) => e.id === employee.id) ? items : [employee, ...items];
    }

    private loadLookups(): void {
        this._passportTypesService
            .getAll(
                new GetAllSimpleLookupsInput({
                    maxResultCount: 1000,
                    skipCount: 0,
                    sorting: undefined,
                    filter: undefined,
                })
            )
            .subscribe((result) => this.passportTypes.set(result.items));
    }

    onShown(): void {
        const focusId = this.choosesEmployee() ? 'VisaInfo_EmployeeId' : 'VisaInfo_VisaNum';
        document.getElementById(focusId)?.focus();
    }

    save(): void {
        this.saving.set(true);
        this._service
            .createOrEdit(this.record())
            .pipe(finalize(() => this.saving.set(false)))
            .subscribe(() => {
                this.notify.info(this.l('SavedSuccessfully'));
                this.close();
                this.modalSave.emit();
            });
    }

    close(): void {
        this.active.set(false);
        this.modal().hide();
    }

    updateField(field: keyof CreateOrEditEmployeeVisaInfoDto, value: any): void {
        const current = this.record();
        (current as any)[field] = value;
        const next = new CreateOrEditEmployeeVisaInfoDto();
        Object.assign(next, current);
        this.record.set(next);
    }

    updateDateField(
        field: 'passportIssueDate' | 'passportExpiryDate' | 'entryDate' | 'terminationDate' | 'startDate' | 'endDate',
        value: string
    ): void {
        this.updateField(field, value ? DateTime.fromISO(value) : (undefined as any));
    }

    /** A date field's value for the date input; legacy's empty date (0001-01-01) shows as blank. */
    dateValue(value: DateTime | undefined): string | undefined {
        return value && value.year > 1 ? value.toISODate() : undefined;
    }

    private employeeLabel(code: string | undefined, name: string | undefined): string {
        return [code, name].filter((part) => !!part).join(' - ');
    }
}
