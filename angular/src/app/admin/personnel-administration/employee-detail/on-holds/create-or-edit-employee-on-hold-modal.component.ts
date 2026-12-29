import { Component, computed, inject, output, signal, viewChild } from '@angular/core';
import { AppComponentBase } from '@shared/common/app-component-base';
import {
    CreateOrEditEmployeeOnHoldDto,
    EmployeeOnHoldsServiceProxy,
    GetEmployeeOnHoldEmployeesInput,
    OnHoldStatus,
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
import { EmployeeActionContext } from '../actions/employee-action-context';
import { attachEffectiveDatedPrefill } from '@app/shared/common/effective-dated/attach-effective-dated-prefill';
import { SelectModule } from 'primeng/select';
import { resolveTenantDateFormat } from '@shared/utils/tenant-date-format';
import { DateInputDirective } from '@shared/common/dates/date-input.directive';

/**
 * One payroll hold, laid out as legacy (LHRMS) EmployeeOnHold: Employee, Start Date, End Date, Bank Transfer; then
 * On Hold, Basic Pay, Leave Pay, Indemnity Pay / Air Ticket Pay, Loan Deduction, All Earnings, All Deductions;
 * then Comments. The Employee Action link is kept but not shown, as in legacy.
 *
 * <p>Opened two ways: from inside an employee's record (employee given, shown read-only) or from the Personnel
 * Administration "Employee On-Hold" list (no employee given, chosen here).</p>
 *
 * <p>Legacy calculation, shown as it happens rather than only on save: a hold covers whole months, so the Start
 * Date moves to the 1st of its month and the End Date to the last day of its month. The server does the same.</p>
 */
@Component({
    selector: 'createOrEditEmployeeOnHoldModal',
    templateUrl: './create-or-edit-employee-on-hold-modal.component.html',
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
export class CreateOrEditEmployeeOnHoldModalComponent extends AppComponentBase {
    private _service = inject(EmployeeOnHoldsServiceProxy);

    readonly modal = viewChild<ModalDirective>('createOrEditModal');
    readonly modalSave = output<void>();

    readonly active = signal<boolean>(false);
    readonly saving = signal<boolean>(false);
    readonly record = signal<CreateOrEditEmployeeOnHoldDto>(new CreateOrEditEmployeeOnHoldDto());

    /** Adding, not editing: only a new record is filled in from the one in force on the date typed. */
    readonly isNew = signal<boolean>(false);

    /** True when opened with no employee given, so the employee is chosen in the dialog. */
    readonly choosesEmployee = signal<boolean>(false);

    readonly employees = signal<SimpleLookupDto[]>([]);

    readonly employeeOptions = computed(() =>
        this.employees().map((e) => ({ id: e.id, label: this.employeeLabel(e.code, e.nameEn) }))
    );

    /** The employee's name, shown read-only when the dialog belongs to one person. */
    readonly employeeName = signal<string>('');

    /** Legacy: "EndDate cannot be earlier than Start Date." Blocks saving. */
    readonly isEndBeforeStart = computed(() => {
        const r = this.record();
        return !!r.startDate && !!r.endDate && r.endDate < r.startDate;
    });

    readonly bankTransferOptions = [
        { value: OnHoldStatus.NA, name: 'NA' },
        { value: OnHoldStatus.Hold, name: 'Hold' },
        { value: OnHoldStatus.Unhold, name: 'Unhold' },
    ];

    constructor() {
        super();

        attachEffectiveDatedPrefill({
            recordType: 'EmployeeOnHold',
            record: this.record,
            isNew: this.isNew,
            keys: () => ({ EmployeeId: this.record().employeeId }),
            onPrefilled: (sourceDate) => this.notify.info(this.l('PrefilledFrom', sourceDate.toFormat(resolveTenantDateFormat('date')))),
        });
    }

    /**
     * @param employeeId whose record this is, or undefined to choose the employee in the dialog.
     * @param id the hold to edit, or omitted to add one.
     */
    /** `action` is given when the record is opened from an Employee Action: a new record is linked to it and starts on its date. */
    show(employeeId: number | undefined, id?: number, action?: EmployeeActionContext): void {
        this.isNew.set(!id);
        this.choosesEmployee.set(!employeeId);
        this.employeeName.set('');
        this.active.set(true);

        this._service
            .getEmployeesForLookup(new GetEmployeeOnHoldEmployeesInput({ filter: undefined }))
            .subscribe((result) => {
                this.employees.set(result.items);

                if (!this.choosesEmployee() && !this.employeeName()) {
                    const employee = result.items.find((e) => e.id === employeeId);
                    this.employeeName.set(employee ? this.employeeLabel(employee.code, employee.nameEn) : '');
                }
            });

        if (!id) {
            // Legacy EmployeeOnHold.AfterConstruction: Start Date and End Date both default to today, which the
            // whole-month rule then turns into this month.
            const today = DateTime.now().startOf('day');
            const record = new CreateOrEditEmployeeOnHoldDto();
            record.employeeId = employeeId;
            record.startDate = this.monthStart(today);
            record.endDate = this.monthEnd(today);
            record.bankTransfer = OnHoldStatus.NA;
            if (action) {
                // The whole-month rule applies to the action's date as it does to today.
                record.employeeActionId = action.employeeActionId;
                record.startDate = this.monthStart(action.startDate);
                record.endDate = this.monthEnd(action.startDate);
            }
            this.record.set(record);
            this.modal().show();
        } else {
            this._service.getEmployeeOnHoldForEdit(id).subscribe((result) => {
                this.record.set(result.employeeOnHold);
                this.employeeName.set(this.employeeLabel(result.employeeCode, result.employeeFullNameEn));
                this.modal().show();
            });
        }
    }

    onShown(): void {
        document
            .getElementById(this.choosesEmployee() ? 'EmployeeOnHold_EmployeeId' : 'EmployeeOnHold_StartDate')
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

    updateField(field: keyof CreateOrEditEmployeeOnHoldDto, value: any): void {
        const current = this.record();
        (current as any)[field] = value;
        const next = new CreateOrEditEmployeeOnHoldDto();
        Object.assign(next, current);
        this.record.set(next);
    }

    /** Start Date moves to the 1st of its month (legacy PerformValidations). */
    updateStartDate(value: string): void {
        const date = value ? DateTime.fromISO(value) : undefined;
        this.updateField('startDate', date?.isValid ? this.monthStart(date) : (undefined as any));
    }

    /** End Date moves to the last day of its month (legacy PerformValidations). */
    updateEndDate(value: string): void {
        const date = value ? DateTime.fromISO(value) : undefined;
        this.updateField('endDate', date?.isValid ? this.monthEnd(date) : (undefined as any));
    }

    employeeLabel(code: string, name: string): string {
        return [code, name].filter((part) => !!part).join(' - ');
    }

    private monthStart(date: DateTime): DateTime {
        return date.startOf('month').startOf('day');
    }

    private monthEnd(date: DateTime): DateTime {
        return date.endOf('month').startOf('day');
    }
}
