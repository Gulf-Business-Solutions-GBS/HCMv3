import { Component, computed, inject, output, signal, viewChild } from '@angular/core';
import { AppComponentBase } from '@shared/common/app-component-base';
import {
    CreateOrEditEmployeeSeparationDto,
    EmployeeSeparationsServiceProxy,
    GetAllEmployeeSeparationsInput,
    GetAllSeparationReasonsInput,
    GetEmployeeSeparationEmployeesInput,
    GetEmployeeSeparationNoticePeriodInput,
    OnHoldStatus,
    SeparationReasonDto,
    SeparationReasonsServiceProxy,
    SeparationType,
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
import { DateInputDirective } from '@shared/common/dates/date-input.directive';
import { AttachmentsComponent } from '@app/shared/common/attachments/attachments.component';
import { SelectModule } from 'primeng/select';

/**
 * One employee exit, laid out as legacy (LHRMS) EmployeeSeparation_DetailView "Employee Exit": Employee; Submission
 * Date, Last Day In Service, Notice Period Days | Planned Last Day In Service, Separation Type, Separation Reason;
 * "Hold information"; Comments; Attachment; "Revoke Information".
 *
 * <p>Calculated as legacy: the submission date starts as today; a blank last day in service takes the submission
 * date; the notice period follows the two dates (read-only); the planned last day follows the last day in service
 * on a new exit and then stays as first planned (read-only). Save works all of these out again on the server.</p>
 *
 * <p>Opened two ways: from inside an employee's record (employee given, shown read-only) or from the Personnel
 * Administration "Employee Exit" list (no employee given, chosen here).</p>
 */
@Component({
    selector: 'createOrEditEmployeeSeparationModal',
    templateUrl: './create-or-edit-employee-separation-modal.component.html',
    imports: [
        DateInputDirective,
        AppBsModalDirective,
        FormsModule,
        ValidationMessagesComponent,
        ButtonBusyDirective,
        LocalizePipe,
        AttachmentsComponent,
        SelectModule,
    ],
})
export class CreateOrEditEmployeeSeparationModalComponent extends AppComponentBase {
    private _service = inject(EmployeeSeparationsServiceProxy);
    private _separationReasonsService = inject(SeparationReasonsServiceProxy);

    readonly modal = viewChild<ModalDirective>('createOrEditModal');
    readonly modalSave = output<void>();

    readonly active = signal<boolean>(false);
    readonly saving = signal<boolean>(false);
    readonly record = signal<CreateOrEditEmployeeSeparationDto>(new CreateOrEditEmployeeSeparationDto());
    readonly separationReasons = signal<SeparationReasonDto[]>([]);
    readonly separationTypes = [
        { value: SeparationType.Resignation, name: this.l('Resignation') },
        { value: SeparationType.Termination, name: this.l('Termination') },
    ];

    /** True when opened with no employee given, so the employee is chosen in the dialog. */
    readonly choosesEmployee = signal<boolean>(false);
    readonly employees = signal<SimpleLookupDto[]>([]);
    readonly employeeOptions = computed(() =>
        this.employees().map((e) => ({ id: e.id, label: this.employeeLabel(e.code, e.nameEn) }))
    );
    /** The employee's name, shown read-only when the dialog belongs to one person. */
    readonly employeeName = signal<string>('');

    /** Same choices as the On Hold tab: the separation writes an on-hold record with this value. */
    readonly bankTransferOptions = [
        { value: OnHoldStatus.NA, name: 'NA' },
        { value: OnHoldStatus.Hold, name: 'Hold' },
        { value: OnHoldStatus.Unhold, name: 'Unhold' },
    ];

    /** Legacy "Hold information" layout: two columns of four flags. */
    readonly holdFlagColumns: { field: keyof CreateOrEditEmployeeSeparationDto; label: string }[][] = [
        [
            { field: 'onHoldAll', label: 'OnHoldAll' },
            { field: 'onHoldBasicPay', label: 'OnHoldBasicPay' },
            { field: 'onHoldIndemnityPay', label: 'OnHoldIndemnityPay' },
            { field: 'onHoldAirTicketPay', label: 'OnHoldAirTicketPay' },
        ],
        [
            { field: 'onHoldLoanDeduction', label: 'OnHoldLoanDeduction' },
            { field: 'onHoldLeavePay', label: 'OnHoldLeavePay' },
            { field: 'onHoldAllEarnings', label: 'OnHoldAllEarnings' },
            { field: 'onHoldAllDeductions', label: 'OnHoldAllDeductions' },
        ],
    ];

    /**
     * @param employeeId whose exit this is, or undefined to choose the employee in the dialog.
     * @param id the exit to edit, or omitted to add one.
     */
    /** `action` is given when the record is opened from an Employee Action: a new record is linked to it and starts on its date. */
    show(employeeId: number | undefined, id?: number, action?: EmployeeActionContext): void {
        this.choosesEmployee.set(!employeeId);
        this.employeeName.set('');
        this.active.set(true);

        this._separationReasonsService
            .getAll(
                new GetAllSeparationReasonsInput({
                    maxResultCount: 1000,
                    skipCount: 0,
                    sorting: undefined,
                    filter: undefined,
                })
            )
            .subscribe((result) => this.separationReasons.set(result.items));

        if (this.choosesEmployee() || !id) {
            this._service
                .getEmployeesForLookup(new GetEmployeeSeparationEmployeesInput({ filter: undefined }))
                .subscribe((result) => {
                    this.employees.set(result.items);
                    if (!this.choosesEmployee() && !this.employeeName()) {
                        const employee = result.items.find((e) => e.id === employeeId);
                        this.employeeName.set(employee ? this.employeeLabel(employee.code, employee.nameEn) : '');
                    }
                });
        }

        if (!id) {
            // Legacy AfterConstruction + RecomputeLastDayInService/PlannedLastDate/NoticePeriod.
            const today = DateTime.local().startOf('day');
            const record = new CreateOrEditEmployeeSeparationDto();
            record.employeeId = employeeId;
            record.submissionDate = today;
            record.lastDayInService = today;
            record.plannedLastDayInService = today;
            record.noticePeriodDays = 1;
            record.separationType = SeparationType.Resignation;
            record.bankTransfer = OnHoldStatus.NA;
            if (action) {
                // Legacy: the exit is submitted on the action's date; the other dates follow it.
                record.employeeActionId = action.employeeActionId;
                record.submissionDate = action.startDate;
                record.lastDayInService = action.startDate;
                record.plannedLastDayInService = action.startDate;
            }
            this.record.set(record);
            this.modal().show();
            if (action && employeeId) {
                this.copyFromPreviousExit(employeeId, action.startDate);
            }
        } else {
            this._service.getEmployeeSeparationForEdit(id).subscribe((result) => {
                this.record.set(result.employeeSeparation);
                this.employeeName.set(this.employeeLabel(result.employeeCode, result.employeeFullNameEn));
                this.modal().show();
            });
        }
    }

    onShown(): void {
        document
            .getElementById(
                this.choosesEmployee() && !this.record().id
                    ? 'EmployeeSeparation_EmployeeId'
                    : 'EmployeeSeparation_SubmissionDate'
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

    updateField(field: keyof CreateOrEditEmployeeSeparationDto, value: any): void {
        const current = this.record();
        (current as any)[field] = value;
        const next = new CreateOrEditEmployeeSeparationDto();
        Object.assign(next, current);
        this.record.set(next);
    }

    /** Legacy SubmissionDate setter: defaults a blank last day in service, then recomputes the notice period. */
    updateSubmissionDate(value: string): void {
        const submissionDate = value ? DateTime.fromISO(value) : (undefined as any);
        this.updateField('submissionDate', submissionDate);
        if (submissionDate && !this.record().lastDayInService) {
            this.updateLastDayInService(value);
            return;
        }
        this.recomputeNoticePeriod();
    }

    /** Legacy LastDayInService setter: recomputes the planned last day (new exit only) and the notice period. */
    updateLastDayInService(value: string): void {
        const lastDay = value ? DateTime.fromISO(value) : (undefined as any);
        this.updateField('lastDayInService', lastDay);
        if (!this.record().id || !this.record().plannedLastDayInService) {
            this.updateField('plannedLastDayInService', lastDay);
        }
        this.recomputeNoticePeriod();
    }

    updateRevokeDate(value: string): void {
        this.updateField('revokeDate', value ? DateTime.fromISO(value) : (undefined as any));
    }

    updateOnHoldFromDate(value: string): void {
        this.updateField('onHoldFromDate', value ? DateTime.fromISO(value) : (undefined as any));
    }

    updateOnHoldTillDate(value: string): void {
        this.updateField('onHoldTillDate', value ? DateTime.fromISO(value) : (undefined as any));
    }

    flagValue(field: keyof CreateOrEditEmployeeSeparationDto): boolean {
        return !!(this.record() as any)[field];
    }

    /** Legacy RecomputeNoticePeriod, worked out on the server because it depends on a tenant setting. */
    private recomputeNoticePeriod(): void {
        const record = this.record();
        if (!record.submissionDate) {
            return;
        }

        this._service
            .getNoticePeriodDays(
                new GetEmployeeSeparationNoticePeriodInput({
                    submissionDate: record.submissionDate,
                    lastDayInService: record.lastDayInService,
                })
            )
            .subscribe((days) => this.updateField('noticePeriodDays', days));
    }

    /**
     * Legacy btnOpenSeparation: an exit opened from an Employee Action starts from the employee's previous exit --
     * its separation type and reason and its on-hold choices. The previous exit's dates are not carried over:
     * they lie before this exit's submission date, which the save refuses.
     */
    private copyFromPreviousExit(employeeId: number, before: DateTime): void {
        this._service
            .getAll(
                new GetAllEmployeeSeparationsInput({
                    maxResultCount: 1000,
                    skipCount: 0,
                    sorting: 'SubmissionDate DESC',
                    employeeId,
                    filter: undefined,
                })
            )
            .subscribe((result) => {
                const previous = result.items.find((item) => item.submissionDate < before);
                if (!previous) {
                    return;
                }

                this._service.getEmployeeSeparationForEdit(previous.id).subscribe((edit) => {
                    const source = edit.employeeSeparation;
                    const next = new CreateOrEditEmployeeSeparationDto();
                    Object.assign(next, this.record(), {
                        separationType: source.separationType,
                        separationReasonId: source.separationReasonId,
                        onHoldAll: source.onHoldAll,
                        onHoldBasicPay: source.onHoldBasicPay,
                        onHoldLeavePay: source.onHoldLeavePay,
                        onHoldIndemnityPay: source.onHoldIndemnityPay,
                        onHoldAirTicketPay: source.onHoldAirTicketPay,
                        onHoldLoanDeduction: source.onHoldLoanDeduction,
                        onHoldAllEarnings: source.onHoldAllEarnings,
                        onHoldAllDeductions: source.onHoldAllDeductions,
                    });
                    this.record.set(next);
                });
            });
    }

    private employeeLabel(code: string | undefined, name: string | undefined): string {
        return [code, name].filter((part) => !!part).join(' - ');
    }
}
