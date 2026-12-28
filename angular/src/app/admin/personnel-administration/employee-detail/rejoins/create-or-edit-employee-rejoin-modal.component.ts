import { Component, computed, inject, output, signal, viewChild } from '@angular/core';
import { AppComponentBase } from '@shared/common/app-component-base';
import {
    CreateOrEditEmployeeRejoinDto,
    EmployeeRejoinBalancesDto,
    EmployeeRejoinsServiceProxy,
    GetEmployeeRejoinEmployeesInput,
    SimpleLookupDto,
} from '@shared/service-proxies/service-proxies';
import { ModalDirective } from 'ngx-bootstrap/modal';
import { finalize } from 'rxjs/operators';
import { AppBsModalDirective } from '@shared/common/appBsModal/app-bs-modal.directive';
import { FormsModule } from '@angular/forms';
import { DecimalPipe } from '@angular/common';
import { ValidationMessagesComponent } from '@shared/utils/validation-messages.component';
import { ButtonBusyDirective } from '@shared/utils/button-busy.directive';
import { LocalizePipe } from '@shared/common/pipes/localize.pipe';
import { LuxonFormatPipe } from '@shared/utils/luxon-format.pipe';
import { DateTime } from 'luxon';
import { DateInputDirective } from '@shared/common/dates/date-input.directive';
import { SelectModule } from 'primeng/select';
import { resolveTenantDateFormat } from '@shared/utils/tenant-date-format';

/** What saving does with one balance, given the ticks. */
type Outcome = 'none' | 'kept' | 'zeroed' | 'opened' | 'notCarried' | 'recovered' | 'merged';

/** Legacy: a merged loan runs for 2 years from rejoining (EmployeeRejoinService.MergedLoanYears). */
const MERGED_LOAN_YEARS = 2;

/**
 * One employee rejoin, laid out as legacy (LHRMS) EmployeeRejoin_DetailView: Employee, Start Date, Create New
 * Employee Code, Rejoin With Previous Leave / Ticket / Indemnity Accrual, Rejoin With Previous Loan; Comments below.
 *
 * <p>Legacy left the right half of the form empty; here it shows the old employee's balances, read exactly as the
 * save reads them, and what saving will do with each for the ticks chosen: kept, set to zero the day before the start
 * date, opened on the new employee, or not carried.</p>
 *
 * <p>Opened two ways: from inside an employee's record (employee given, shown read-only) or from the Personnel
 * Administration "Employee Rejoin" list (no employee given, chosen here from employees with a Full &amp; Final
 * payment, legacy AllowedEmployeeList).</p>
 */
@Component({
    selector: 'createOrEditEmployeeRejoinModal',
    templateUrl: './create-or-edit-employee-rejoin-modal.component.html',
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
export class CreateOrEditEmployeeRejoinModalComponent extends AppComponentBase {
    private _service = inject(EmployeeRejoinsServiceProxy);

    readonly modal = viewChild<ModalDirective>('createOrEditModal');
    readonly modalSave = output<void>();

    readonly active = signal<boolean>(false);
    readonly saving = signal<boolean>(false);
    readonly record = signal<CreateOrEditEmployeeRejoinDto>(new CreateOrEditEmployeeRejoinDto());

    /** True when opened with no employee given, so the employee is chosen in the dialog. */
    readonly choosesEmployee = signal<boolean>(false);
    readonly employees = signal<SimpleLookupDto[]>([]);
    readonly employeeOptions = computed(() =>
        this.employees().map((e) => ({ id: e.id, label: this.employeeLabel(e.code, e.nameEn) }))
    );
    /** The employee's name, shown read-only when the dialog belongs to one person. */
    readonly employeeName = signal<string>('');

    /** The old employee's balances, as the save reads them. */
    readonly balances = signal<EmployeeRejoinBalancesDto | undefined>(undefined);
    readonly loadingBalances = signal<boolean>(false);

    /** Legacy: every zeroing record is dated the day before the start date. */
    readonly dayBefore = computed(() => this.record().rejoinDate?.minus({ days: 1 }));

    readonly leaveOutcome = computed(() =>
        this.quotaOutcome(this.balances()?.leaveBalance, this.record().carryForwardLeaveBalance)
    );
    readonly ticketOutcome = computed(() =>
        this.quotaOutcome(this.balances()?.ticketBalance, this.record().carryForwardTicketBalance)
    );
    readonly indemnityOutcome = computed(() =>
        this.quotaOutcome(this.balances()?.indemnityBalance, this.record().carryForwardIndemnityBalance)
    );
    readonly loanOutcome = computed<Outcome>(() => {
        const balances = this.balances();
        if (!balances || !balances.openLoanCount) {
            return 'none';
        }
        const carried = !!this.record().carryForwardLoanBalance;
        if (this.record().createNewEmployeeCode) {
            return carried ? 'merged' : 'notCarried';
        }
        return carried ? 'kept' : 'recovered';
    });

    /**
     * @param employeeId whose entry this is, or undefined to choose the employee in the dialog.
     * @param id the entry to edit, or omitted to add one.
     */
    show(employeeId: number | undefined, id?: number): void {
        this.choosesEmployee.set(!employeeId && !id);
        this.employeeName.set('');
        this.balances.set(undefined);
        this.active.set(true);

        if (!id) {
            // Legacy AfterConstruction: the start date starts as today; every tick starts off.
            const record = new CreateOrEditEmployeeRejoinDto();
            record.employeeId = employeeId;
            record.rejoinDate = DateTime.local().startOf('day');
            record.carryForwardLeaveBalance = false;
            record.carryForwardTicketBalance = false;
            record.carryForwardIndemnityBalance = false;
            record.carryForwardLoanBalance = false;
            record.createNewEmployeeCode = false;
            this.record.set(record);

            if (this.choosesEmployee()) {
                // Legacy AllowedEmployeeList: only employees with a Full & Final payment are offered.
                this._service
                    .getEmployeesForLookup(new GetEmployeeRejoinEmployeesInput({ filter: undefined }))
                    .subscribe((result) => this.employees.set(result.items));
            } else {
                this.loadBalances(employeeId);
            }

            this.modal().show();
        } else {
            this._service.getEmployeeRejoinForEdit(id).subscribe((result) => {
                this.record.set(result.employeeRejoin);
                this.employeeName.set(this.employeeLabel(result.employeeCode, result.employeeFullNameEn));
                // As they were before this rejoin set any to zero: what a re-save undoes and zeroes again.
                this.balances.set(result.balances);
                this.modal().show();
            });
        }
    }

    onShown(): void {
        const focusId =
            this.choosesEmployee() && !this.record().id ? 'EmployeeRejoin_EmployeeId' : 'EmployeeRejoin_RejoinDate';
        document.getElementById(focusId)?.focus();
    }

    onEmployeeChanged(employeeId: number): void {
        this.updateField('employeeId', employeeId);
        this.balances.set(undefined);
        if (employeeId) {
            this.loadBalances(employeeId);
        }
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

    updateField(field: keyof CreateOrEditEmployeeRejoinDto, value: any): void {
        const current = this.record();
        (current as any)[field] = value;
        const next = new CreateOrEditEmployeeRejoinDto();
        Object.assign(next, current);
        this.record.set(next);
    }

    updateRejoinDate(value: string): void {
        this.updateField('rejoinDate', value ? DateTime.fromISO(value) : (undefined as any));
    }

    /** The sentence shown for an outcome. */
    outcomeText(outcome: Outcome): string {
        switch (outcome) {
            case 'kept':
                return this.l('RejoinBalanceKept');
            case 'zeroed':
                return this.l('RejoinBalanceSetToZero', this.dayBefore()?.toFormat(resolveTenantDateFormat('date')) ?? '');
            case 'opened':
                return this.l('RejoinBalanceOpenedOnNewEmployee');
            case 'notCarried':
                return this.l('RejoinBalanceNotCarried');
            case 'recovered':
                return this.l('RejoinLoanRecovered');
            case 'merged':
                return this.l('RejoinLoanMerged', MERGED_LOAN_YEARS);
            default:
                return '';
        }
    }

    outcomeClass(outcome: Outcome): string {
        switch (outcome) {
            case 'zeroed':
            case 'recovered':
                return 'text-danger';
            case 'notCarried':
            case 'none':
                return 'text-muted';
            default:
                return 'text-success';
        }
    }

    /** Legacy SaveEmployeeInformation, per quota: which branch the ticks take. */
    private quotaOutcome(balance: number | undefined, carried: boolean | undefined): Outcome {
        if (balance === undefined || balance === null) {
            return 'none';
        }
        if (this.record().createNewEmployeeCode) {
            return carried ? 'opened' : 'notCarried';
        }
        return carried ? 'kept' : 'zeroed';
    }

    private loadBalances(employeeId: number | undefined): void {
        if (!employeeId) {
            return;
        }
        this.loadingBalances.set(true);
        this._service
            .getRejoinBalances(employeeId)
            .pipe(finalize(() => this.loadingBalances.set(false)))
            .subscribe((result) => {
                // Ignore an answer for an employee no longer chosen.
                if (result.employeeId !== this.record().employeeId) {
                    return;
                }
                this.balances.set(result);
                if (!this.employeeName()) {
                    this.employeeName.set(this.employeeLabel(result.employeeCode, result.employeeFullNameEn));
                }
            });
    }

    private employeeLabel(code: string | undefined, name: string | undefined): string {
        return [code, name].filter((p) => !!p).join(' - ');
    }
}
