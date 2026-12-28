import { Component, computed, inject, output, signal, viewChild } from '@angular/core';
import { AppComponentBase } from '@shared/common/app-component-base';
import {
    AccountInfoDto,
    AccountInfosServiceProxy,
    CreateOrEditEmployeeWageAccountDto,
    EmployeeWageAccountsServiceProxy,
    GetAllAccountInfosInput,
    GetAllWageTypesInput,
    GetEmployeeWageAccountEmployeesInput,
    SimpleLookupDto,
    WageTypeDto,
    WageTypesServiceProxy,
} from '@shared/service-proxies/service-proxies';
import { ModalDirective } from 'ngx-bootstrap/modal';
import { finalize } from 'rxjs/operators';
import { AppBsModalDirective } from '@shared/common/appBsModal/app-bs-modal.directive';
import { FormsModule } from '@angular/forms';
import { ValidationMessagesComponent } from '@shared/utils/validation-messages.component';
import { ButtonBusyDirective } from '@shared/utils/button-busy.directive';
import { LocalizePipe } from '@shared/common/pipes/localize.pipe';
import { CostElementSlotFieldsComponent } from '@app/shared/common/cost-element-slots/cost-element-slot-fields.component';
import { DateTime } from 'luxon';
import { attachEffectiveDatedPrefill } from '@app/shared/common/effective-dated/attach-effective-dated-prefill';
import { DateInputDirective } from '@shared/common/dates/date-input.directive';
import { SelectModule } from 'primeng/select';
import { resolveTenantDateFormat } from '@shared/utils/tenant-date-format';

/**
 * One "WageAccount Assignment" row, laid out as legacy (LHRMS) EmployeeWageAccount_DetailView: an
 * "Employee Wage Account" group (Employee, Effective Date, Wage Type, Cost Percentage, Account Info, Offset Account
 * Info, Merge Offset Account) and a "Cost Elements" group.
 *
 * <p>Opened two ways: from inside an employee's record (employee given, shown read-only) or from the Finance
 * Posting Management list (no employee given, chosen here from every employee, as legacy's lookup).</p>
 */
@Component({
    selector: 'createOrEditEmployeeWageAccountModal',
    templateUrl: './create-or-edit-employee-wage-account-modal.component.html',
    imports: [
        DateInputDirective,
        AppBsModalDirective,
        FormsModule,
        ValidationMessagesComponent,
        ButtonBusyDirective,
        LocalizePipe,
        CostElementSlotFieldsComponent,
        SelectModule,
    ],
})
export class CreateOrEditEmployeeWageAccountModalComponent extends AppComponentBase {
    private _service = inject(EmployeeWageAccountsServiceProxy);
    private _wageTypesService = inject(WageTypesServiceProxy);
    private _accountInfosService = inject(AccountInfosServiceProxy);

    readonly modal = viewChild<ModalDirective>('createOrEditModal');
    readonly modalSave = output<void>();

    readonly active = signal<boolean>(false);
    readonly saving = signal<boolean>(false);
    readonly record = signal<CreateOrEditEmployeeWageAccountDto>(new CreateOrEditEmployeeWageAccountDto());

    /** Adding, not editing: only a new record is filled in from the one in force on the date typed. */
    readonly isNew = signal<boolean>(false);

    /** True when opened from the Finance Posting list, so the employee is chosen in the dialog. */
    readonly choosesEmployee = signal<boolean>(false);
    readonly employees = signal<SimpleLookupDto[]>([]);
    readonly employeeOptions = computed(() =>
        this.employees().map((e) => ({ id: e.id, label: this.employeeLabel(e.code, e.nameEn) }))
    );
    /** The employee's code and name, shown read-only when the dialog belongs to one person. */
    readonly employeeName = signal<string>('');

    constructor() {
        super();

        attachEffectiveDatedPrefill({
            recordType: 'EmployeeWageAccount',
            record: this.record,
            isNew: this.isNew,
            keys: () => ({ EmployeeId: this.record().employeeId, WageTypeId: this.record().wageTypeId }),
            onPrefilled: (sourceDate) => this.notify.info(this.l('PrefilledFrom', sourceDate.toFormat(resolveTenantDateFormat('date')))),
        });
    }

    readonly wageTypes = signal<WageTypeDto[]>([]);
    readonly accountInfos = signal<AccountInfoDto[]>([]);

    /**
     * @param employeeId whose record this is, or undefined to choose the employee in the dialog.
     * @param id the record to edit, or omitted to add one.
     */
    show(employeeId: number | undefined, id?: number): void {
        this.isNew.set(!id);
        this.choosesEmployee.set(!employeeId);
        this.employeeName.set('');
        this.active.set(true);

        this.loadLookups();
        this.loadEmployees(employeeId);

        if (!id) {
            const record = new CreateOrEditEmployeeWageAccountDto();
            record.employeeId = employeeId;
            // Legacy AfterConstruction: Effective Date starts as today.
            record.startDate = DateTime.local().startOf('day');
            this.record.set(record);
            this.modal().show();
        } else {
            this._service.getEmployeeWageAccountForEdit(id).subscribe((result) => {
                this.record.set(result.employeeWageAccount);
                this.employeeName.set(this.employeeLabel(result.employeeCode, result.employeeFullNameEn));
                this.employees.set(
                    this.withEmployee(
                        this.employees(),
                        new SimpleLookupDto({
                            id: result.employeeWageAccount.employeeId,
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

    private loadLookups(): void {
        this._wageTypesService
            .getAll(
                new GetAllWageTypesInput({ maxResultCount: 1000, skipCount: 0, sorting: undefined, filter: undefined })
            )
            .subscribe((result) => this.wageTypes.set(result.items));

        this._accountInfosService
            .getAll(
                new GetAllAccountInfosInput({
                    maxResultCount: 1000,
                    skipCount: 0,
                    sorting: undefined,
                    filter: undefined,
                })
            )
            .subscribe((result) => this.accountInfos.set(result.items));
    }

    /** Legacy's employee lookup has no criteria: every employee is offered. */
    private loadEmployees(employeeId: number | undefined): void {
        this._service
            .getEmployeesForLookup(new GetEmployeeWageAccountEmployeesInput({ filter: undefined }))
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

    private employeeLabel(code: string | undefined, name: string | undefined): string {
        return [code, name].filter((part) => !!part).join(' - ');
    }

    onShown(): void {
        const focusId = this.choosesEmployee() ? 'EmployeeWageAccount_EmployeeId' : 'EmployeeWageAccount_WageTypeId';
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

    updateField(field: keyof CreateOrEditEmployeeWageAccountDto, value: any): void {
        const current = this.record();
        (current as any)[field] = value;
        const next = new CreateOrEditEmployeeWageAccountDto();
        Object.assign(next, current);
        this.record.set(next);
    }

    updateStartDate(value: string): void {
        this.updateField('startDate', value ? DateTime.fromISO(value) : (undefined as any));
    }
}
