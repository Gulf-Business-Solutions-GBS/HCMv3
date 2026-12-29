import { Component, computed, inject, output, signal, viewChild } from '@angular/core';
import { AppComponentBase } from '@shared/common/app-component-base';
import {
    CreateOrEditEmployeeFnFPaymentDto,
    EmployeeFnFPaymentsServiceProxy,
    FullAndFinalAmountsDto,
    FullAndFinalBalancesDto,
    GetEmployeeFnFPaymentEmployeesInput,
    GetFullAndFinalAmountsInput,
    ResidencyType,
    SimpleLookupDto,
} from '@shared/service-proxies/service-proxies';
import { ModalDirective } from 'ngx-bootstrap/modal';
import { finalize } from 'rxjs/operators';
import { AppBsModalDirective } from '@shared/common/appBsModal/app-bs-modal.directive';
import { FormsModule } from '@angular/forms';
import { ValidationMessagesComponent } from '@shared/utils/validation-messages.component';
import { ButtonBusyDirective } from '@shared/utils/button-busy.directive';
import { LocalizePipe } from '@shared/common/pipes/localize.pipe';
import { LuxonFormatPipe } from '@shared/utils/luxon-format.pipe';
import { DecimalPipe } from '@angular/common';
import { DateTime } from 'luxon';
import { EmployeeActionContext } from '../actions/employee-action-context';
import { DateInputDirective } from '@shared/common/dates/date-input.directive';
import { SelectModule } from 'primeng/select';

type FnFTab = 'leave' | 'indemnity' | 'basic' | 'sponsor' | 'bonus';

/**
 * One Full & Final payment, laid out as legacy (LHRMS) EmployeeFnFPayment_DetailView "End of Service": Employee,
 * Compensation Date; tabs Leave Detail, Indemnity Detail, Basic Info, Sponsor Info, Bonus Pay; Comments.
 *
 * <p>Calculated as legacy: the balances, suggested indemnity, joining / last day / unpaid days, basic pay and sponsor
 * come with the employee; the expected leave amount, indemnity compensate amount, suggested amount and total
 * indemnity pay follow the compensation date and the entered days (asked from the server, which also works the
 * indemnity compensate amount out again on save). A new entry is pre-filled from the tenant's auto-fill setting.</p>
 *
 * <p>Opened two ways: from inside an employee's record (employee given, shown read-only) or from the Personnel
 * Administration "End of Service" list (no employee given, chosen here from employees with an open exit).</p>
 */
@Component({
    selector: 'createOrEditEmployeeFnFPaymentModal',
    templateUrl: './create-or-edit-employee-fnf-payment-modal.component.html',
    imports: [
        DateInputDirective,
        AppBsModalDirective,
        FormsModule,
        ValidationMessagesComponent,
        ButtonBusyDirective,
        LocalizePipe,
        LuxonFormatPipe,
        DecimalPipe,
        SelectModule,
    ],
})
export class CreateOrEditEmployeeFnFPaymentModalComponent extends AppComponentBase {
    private _service = inject(EmployeeFnFPaymentsServiceProxy);

    readonly modal = viewChild<ModalDirective>('createOrEditModal');
    readonly modalSave = output<void>();

    readonly active = signal<boolean>(false);
    readonly saving = signal<boolean>(false);
    readonly record = signal<CreateOrEditEmployeeFnFPaymentDto>(new CreateOrEditEmployeeFnFPaymentDto());
    readonly activeTab = signal<FnFTab>('leave');

    /** What this employee can be settled for, the employee information and the open loans. */
    readonly balances = signal<FullAndFinalBalancesDto | undefined>(undefined);
    /** Legacy's calculated amounts for the entered date and days. */
    readonly amounts = signal<FullAndFinalAmountsDto | undefined>(undefined);

    /** True when opened with no employee given, so the employee is chosen in the dialog. */
    readonly choosesEmployee = signal<boolean>(false);
    readonly employees = signal<SimpleLookupDto[]>([]);
    readonly employeeOptions = computed(() =>
        this.employees().map((e) => ({ id: e.id, label: this.employeeLabel(e.code, e.nameEn) }))
    );
    /** The employee's name, shown read-only when the dialog belongs to one person. */
    readonly employeeName = signal<string>('');

    /** Legacy: with auto-fill on, the leave and indemnity days are editable only when the tenant allows it. */
    readonly compensateDaysEditable = computed(() => this.balances()?.compensateDaysEditable ?? true);

    readonly tabs: { id: FnFTab; label: string }[] = [
        { id: 'leave', label: 'LeaveDetail' },
        { id: 'indemnity', label: 'IndemnityDetail' },
        { id: 'basic', label: 'BasicInfo' },
        { id: 'sponsor', label: 'SponsorInfo' },
        { id: 'bonus', label: 'BonusPay' },
    ];

    private amountsTimer: any;

    /**
     * @param employeeId whose entry this is, or undefined to choose the employee in the dialog.
     * @param id the entry to edit, or omitted to add one.
     */
    /** `action` is given when the record is opened from an Employee Action: a new record is linked to it and starts on its date. */
    show(employeeId: number | undefined, id?: number, action?: EmployeeActionContext): void {
        this.choosesEmployee.set(!employeeId);
        this.employeeName.set('');
        this.balances.set(undefined);
        this.amounts.set(undefined);
        this.activeTab.set('leave');
        this.active.set(true);

        if (!id) {
            // Legacy AfterConstruction: the compensation date starts as today.
            const record = new CreateOrEditEmployeeFnFPaymentDto();
            record.employeeId = employeeId;
            record.compensationDate = DateTime.local().startOf('day');
            record.leaveCompensateDays = 0;
            record.gratuityCompensateDays = 0;
            record.indemnityCompensateAmount = 0;
            record.indemnityPayAdjustment = 0;
            record.ticketCompensateCount = 0;
            record.dependant1TicketCompensateCount = 0;
            record.dependant2TicketCompensateCount = 0;
            record.dependant3TicketCompensateCount = 0;
            record.compensateLoanAmount = 0;
            record.compensateBonusPay = 0;
            // Not stored: it only tells the save whether to recover the open loans (legacy's own tick box).
            record.settleLoanInEndOfService = false;
            if (action) {
                // Legacy: the compensation date is the action's date.
                record.employeeActionId = action.employeeActionId;
                record.compensationDate = action.startDate;
            }
            this.record.set(record);

            // Legacy EmpEmployee: only employees with an open exit and no F&F since are offered.
            this._service
                .getEmployeesForLookup(new GetEmployeeFnFPaymentEmployeesInput({ filter: undefined }))
                .subscribe((result) => {
                    this.employees.set(result.items);
                    if (!this.choosesEmployee()) {
                        const employee = result.items.find((e) => e.id === employeeId);
                        this.employeeName.set(employee ? this.employeeLabel(employee.code, employee.nameEn) : '');
                    }
                });

            this.modal().show();
            if (employeeId) {
                this.loadEmployee(employeeId, true);
            }
        } else {
            this._service.getEmployeeFnFPaymentForEdit(id).subscribe((result) => {
                const record = result.employeeFnFPayment;
                record.settleLoanInEndOfService = false;
                this.record.set(record);
                this.employeeName.set(this.employeeLabel(result.employeeCode, result.employeeFullNameEn));
                this.modal().show();
                // An existing entry keeps its saved figures; the balances are shown for reference only.
                this.loadEmployee(record.employeeId, false);
            });
        }
    }

    onShown(): void {
        document
            .getElementById(
                this.choosesEmployee() && !this.record().id
                    ? 'EmployeeFnFPayment_EmployeeId'
                    : 'EmployeeFnFPayment_CompensationDate'
            )
            ?.focus();
    }

    /** Legacy ImmediatePostData on Employee: everything shown depends on who is being settled. */
    onEmployeeChanged(employeeId: number): void {
        this.updateField('employeeId', employeeId);
        this.balances.set(undefined);
        this.amounts.set(undefined);
        if (employeeId) {
            // Legacy auto-fill only fills a compensate field still at zero on a new entry.
            this.updateField('leaveCompensateDays', 0);
            this.updateField('gratuityCompensateDays', 0);
            this.loadEmployee(employeeId, true);
        }
    }

    save(): void {
        const b = this.balances();
        const record = this.record();

        // Legacy EmployeeFnfPaymentController.CheckPendingLoans: list the open loans and offer to settle them all.
        if (b && b.loanBalanceDueAmount > 0 && !record.settleLoanInEndOfService) {
            this.confirmSettleLoans(b);
            return;
        }

        this.saving.set(true);
        this._service
            .createOrEdit(record)
            .pipe(finalize(() => this.saving.set(false)))
            .subscribe(() => {
                this.notify.info(this.l('SavedSuccessfully'));
                this.close();
                this.modalSave.emit();
            });
    }

    close(): void {
        clearTimeout(this.amountsTimer);
        this.active.set(false);
        this.modal().hide();
    }

    updateField(field: keyof CreateOrEditEmployeeFnFPaymentDto, value: any): void {
        const current = this.record();
        (current as any)[field] = value;
        const next = new CreateOrEditEmployeeFnFPaymentDto();
        Object.assign(next, current);
        this.record.set(next);
    }

    updateCompensationDate(value: string): void {
        this.updateField('compensationDate', value ? DateTime.fromISO(value) : (undefined as any));
        this.scheduleAmounts();
    }

    /** A day count or the adjustment changed: the amounts follow (legacy ImmediatePostData). */
    updateCalculatedNumber(field: keyof CreateOrEditEmployeeFnFPaymentDto, value: string): void {
        this.updateNumberField(field, value);
        this.scheduleAmounts();
    }

    updateNumberField(field: keyof CreateOrEditEmployeeFnFPaymentDto, value: string): void {
        this.updateField(field, value !== null && value !== undefined && value !== '' ? Number(value) : 0);
    }

    residencyTypeLabel(value: ResidencyType): string {
        const name = ResidencyType[value];
        return name ? this.l(name) : '';
    }

    private loadEmployee(employeeId: number, isNew: boolean): void {
        this._service.getFullAndFinalBalances(employeeId).subscribe((balances) => {
            if (this.record().employeeId !== employeeId) {
                return;
            }
            this.balances.set(balances);
            if (isNew) {
                // As legacy: a NEW entry is pre-filled with the leave balance and the smaller of the suggested and
                // remaining indemnity days (0 for both when the tenant has auto-fill switched off).
                this.updateField('leaveCompensateDays', balances.autoFillLeaveCompensateDays);
                this.updateField('gratuityCompensateDays', balances.autoFillGratuityCompensateDays);
            }
            this.loadAmounts();
        });
    }

    private scheduleAmounts(): void {
        clearTimeout(this.amountsTimer);
        this.amountsTimer = setTimeout(() => this.loadAmounts(), 300);
    }

    private loadAmounts(): void {
        const record = this.record();
        if (!record.employeeId) {
            this.amounts.set(undefined);
            return;
        }

        this._service
            .getFullAndFinalAmounts(
                new GetFullAndFinalAmountsInput({
                    employeeId: record.employeeId,
                    compensationDate: record.compensationDate,
                    leaveCompensateDays: record.leaveCompensateDays ?? 0,
                    gratuityCompensateDays: record.gratuityCompensateDays ?? 0,
                    indemnityPayAdjustment: record.indemnityPayAdjustment ?? 0,
                })
            )
            .subscribe((amounts) => {
                if (this.record().employeeId !== record.employeeId) {
                    return;
                }
                this.amounts.set(amounts);
                // Legacy IndemnityCompensateAmount is read-only and always the priced indemnity days.
                this.updateField('indemnityCompensateAmount', amounts.indemnityCompensateAmount);
            });
    }

    private confirmSettleLoans(b: FullAndFinalBalancesDto): void {
        const escape = (text: string) =>
            (text ?? '').replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;');
        const loans = (b.pendingLoans ?? [])
            .map((loan) => `${escape(loan.loanTypeName)} : ${this.formatAmount(loan.balanceDueAmount)}`)
            .join('<br/>');
        const employee = escape(this.choosesEmployee() ? this.selectedEmployeeLabel() : this.employeeName());
        const message = this.l(
            'PendingLoansSettleAllConfirm',
            employee,
            `<br/><br/>${loans}<br/><br/>`,
            this.formatAmount(b.loanBalanceDueAmount)
        );

        this.message.confirm(
            message,
            this.l('SettleLoanInEndOfService'),
            (isConfirmed) => {
                if (isConfirmed) {
                    this.updateField('settleLoanInEndOfService', true);
                    this.save();
                }
            },
            { isHtml: true, confirmButtonText: this.l('SettleAll'), cancelButtonText: this.l('Cancel') }
        );
    }

    private selectedEmployeeLabel(): string {
        return this.employeeOptions().find((e) => e.id === this.record().employeeId)?.label ?? '';
    }

    private formatAmount(value: number): string {
        return (value ?? 0).toLocaleString(undefined, { minimumFractionDigits: 3, maximumFractionDigits: 3 });
    }

    private employeeLabel(code: string | undefined, name: string | undefined): string {
        return [code, name].filter((part) => !!part).join(' - ');
    }
}
