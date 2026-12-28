import { Component, computed, inject, output, signal, viewChild } from '@angular/core';
import { AppComponentBase } from '@shared/common/app-component-base';
import {
    CreateOrEditEmployeeNonPayrollTransDto,
    CurrenciesServiceProxy,
    CurrencyDto,
    EmployeeNonPayrollTransServiceProxy,
    GetAllCurrenciesInput,
    GetEmployeeNonPayrollTransEmployeesInput,
    NonPayrollWageTypeDto,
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
import { DateInputDirective } from '@shared/common/dates/date-input.directive';

/**
 * One non-payroll transaction, laid out as legacy (LHRMS) EmployeeNonPayrollTrans: Employee, Wage Type, Amount,
 * Currency; then Payment Date, Is Locked (read-only, set only by the Lock / Unlock actions), Payable By, Payment
 * Method; then Comments. A new one starts in the default currency (KWD), paid today (legacy AfterConstruction).
 *
 * <p>Opened two ways: from inside an employee's record (employee given, shown read-only) or from the Personnel
 * Management "NonPayroll Transaction" list (no employee given, chosen here).</p>
 */
@Component({
    selector: 'createOrEditEmployeeNonPayrollTranModal',
    templateUrl: './create-or-edit-employee-non-payroll-tran-modal.component.html',
    imports: [
        DateInputDirective,
        AppBsModalDirective,
        FormsModule,
        ValidationMessagesComponent,
        ButtonBusyDirective,
        LocalizePipe,
        SelectModule,
    ],
})
export class CreateOrEditEmployeeNonPayrollTranModalComponent extends AppComponentBase {
    private _service = inject(EmployeeNonPayrollTransServiceProxy);
    private _currenciesService = inject(CurrenciesServiceProxy);

    readonly modal = viewChild<ModalDirective>('createOrEditModal');
    readonly modalSave = output<void>();

    readonly active = signal<boolean>(false);
    readonly saving = signal<boolean>(false);
    readonly record = signal<CreateOrEditEmployeeNonPayrollTransDto>(new CreateOrEditEmployeeNonPayrollTransDto());

    /** Only the wage types legacy offered on a non-payroll transaction (server-filtered). */
    readonly wageTypes = signal<NonPayrollWageTypeDto[]>([]);
    readonly currencies = signal<CurrencyDto[]>([]);

    /** True when opened with no employee given, so the employee is chosen in the dialog. */
    readonly choosesEmployee = signal<boolean>(false);

    readonly employees = signal<SimpleLookupDto[]>([]);

    readonly employeeOptions = computed(() =>
        this.employees().map((e) => ({ id: e.id, label: this.employeeLabel(e.code, e.nameEn) }))
    );

    /** The employee's name, shown read-only when the dialog belongs to one person. */
    readonly employeeName = signal<string>('');

    /**
     * @param employeeId whose record this is, or undefined to choose the employee in the dialog.
     * @param id the transaction to edit, or undefined for a new one.
     */
    show(employeeId: number | undefined, id?: number): void {
        this.active.set(true);
        this.choosesEmployee.set(!employeeId);
        this.employeeName.set('');

        this.loadLookups();

        if (this.choosesEmployee() || !id) {
            this._service
                .getEmployeesForLookup(new GetEmployeeNonPayrollTransEmployeesInput({ filter: undefined }))
                .subscribe((result) => {
                    this.employees.set(result.items);
                    if (!this.choosesEmployee() && !this.employeeName()) {
                        const employee = result.items.find((e) => e.id === employeeId);
                        this.employeeName.set(employee ? this.employeeLabel(employee.code, employee.nameEn) : '');
                    }
                });
        }

        if (!id) {
            this._service.getDefaults().subscribe((defaults) => {
                const record = new CreateOrEditEmployeeNonPayrollTransDto();
                record.employeeId = employeeId;
                record.amount = 0;
                record.currencyId = defaults.currencyId;
                record.paymentDate = defaults.paymentDate;
                record.isLocked = false;
                record.notificationSent = false;
                this.record.set(record);
                this.modal().show();
            });
        } else {
            this._service.getEmployeeNonPayrollTransForEdit(id).subscribe((result) => {
                this.record.set(result.employeeNonPayrollTrans);
                this.employeeName.set(this.employeeLabel(result.employeeCode, result.employeeFullNameEn));
                this.modal().show();
            });
        }
    }

    private loadLookups(): void {
        this._service.getNonPayrollWageTypes().subscribe((result) => this.wageTypes.set(result.items));

        this._currenciesService
            .getAll(
                new GetAllCurrenciesInput({ maxResultCount: 1000, skipCount: 0, sorting: undefined, filter: undefined })
            )
            .subscribe((result) => this.currencies.set(result.items));
    }

    onShown(): void {
        document
            .getElementById(
                this.choosesEmployee() && !this.record().id
                    ? 'EmployeeNonPayrollTran_EmployeeId'
                    : 'EmployeeNonPayrollTran_WageTypeId'
            )
            ?.focus();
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

    updateField(field: keyof CreateOrEditEmployeeNonPayrollTransDto, value: any): void {
        const current = this.record();
        (current as any)[field] = value;
        const next = new CreateOrEditEmployeeNonPayrollTransDto();
        Object.assign(next, current);
        this.record.set(next);
    }

    updateDateField(field: keyof CreateOrEditEmployeeNonPayrollTransDto, value: string): void {
        const date = value ? DateTime.fromISO(value) : undefined;
        this.updateField(field, date?.isValid ? date : (undefined as any));
    }

    updateNumberField(field: keyof CreateOrEditEmployeeNonPayrollTransDto, value: string): void {
        this.updateField(field, value !== null && value !== undefined && value !== '' ? Number(value) : 0);
    }

    employeeLabel(code: string, name: string): string {
        return [code, name].filter((part) => !!part).join(' - ');
    }
}
