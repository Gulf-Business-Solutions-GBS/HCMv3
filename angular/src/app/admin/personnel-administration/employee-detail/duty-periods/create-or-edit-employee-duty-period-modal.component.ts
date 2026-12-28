import { Component, computed, inject, output, signal, viewChild } from '@angular/core';
import { AppComponentBase } from '@shared/common/app-component-base';
import {
    CreateOrEditEmployeeDutyPeriodDto,
    DutyPeriodDto,
    DutyPeriodsServiceProxy,
    EmployeeDutyPeriodsServiceProxy,
    EmployeesServiceProxy,
    GetAllDutyPeriodsInput,
    GetAllEmployeesInput,
} from '@shared/service-proxies/service-proxies';
import { ModalDirective } from 'ngx-bootstrap/modal';
import { finalize } from 'rxjs/operators';
import { AppBsModalDirective } from '@shared/common/appBsModal/app-bs-modal.directive';
import { FormsModule } from '@angular/forms';
import { SelectModule } from 'primeng/select';
import { ValidationMessagesComponent } from '@shared/utils/validation-messages.component';
import { ButtonBusyDirective } from '@shared/utils/button-busy.directive';
import { LocalizePipe } from '@shared/common/pipes/localize.pipe';
import { DateTime } from 'luxon';
import { attachEffectiveDatedPrefill } from '@app/shared/common/effective-dated/attach-effective-dated-prefill';
import { DateInputDirective } from '@shared/common/dates/date-input.directive';
import { resolveTenantDateFormat } from '@shared/utils/tenant-date-format';

interface EmployeeOption {
    id: number;
    label: string;
}

@Component({
    selector: 'createOrEditEmployeeDutyPeriodModal',
    templateUrl: './create-or-edit-employee-duty-period-modal.component.html',
    imports: [
        DateInputDirective,
        AppBsModalDirective,
        FormsModule,
        SelectModule,
        ValidationMessagesComponent,
        ButtonBusyDirective,
        LocalizePipe,
    ],
})
export class CreateOrEditEmployeeDutyPeriodModalComponent extends AppComponentBase {
    private _service = inject(EmployeeDutyPeriodsServiceProxy);
    private _dutyPeriodsService = inject(DutyPeriodsServiceProxy);
    private _employeesService = inject(EmployeesServiceProxy);

    readonly modal = viewChild<ModalDirective>('createOrEditModal');
    readonly modalSave = output<void>();

    readonly active = signal<boolean>(false);
    readonly saving = signal<boolean>(false);
    readonly record = signal<CreateOrEditEmployeeDutyPeriodDto>(new CreateOrEditEmployeeDutyPeriodDto());

    /** Adding, not editing: only a new record is filled in from the one in force on the date typed. */
    readonly isNew = signal<boolean>(false);

    /** ManageTimeSettings.EnableRosterDuty: only then is the Start Point (where in the rotation the employee starts) asked for. */
    readonly enableRosterDuty = signal<boolean>(false);

    /** Opened from the all-employees list rather than an employee's record: the employee is shown and, when adding, chosen here. */
    readonly showsEmployee = signal<boolean>(false);
    readonly employees = signal<EmployeeOption[]>([]);
    /** "code name" of the record's employee (passed in from the row on edit), kept if not in the loaded list. */
    readonly currentEmployee = signal<EmployeeOption | undefined>(undefined);

    readonly employeeOptions = computed(() => {
        const list = this.employees();
        const current = this.currentEmployee();
        return current && !list.some((e) => e.id === current.id) ? [current, ...list] : list;
    });

    private employeeSearchTimer: ReturnType<typeof setTimeout> | undefined;

    constructor() {
        super();

        attachEffectiveDatedPrefill({
            recordType: 'EmployeeDutyPeriod',
            record: this.record,
            isNew: this.isNew,
            keys: () => ({ EmployeeId: this.record().employeeId }),
            onPrefilled: (sourceDate) => this.notify.info(this.l('PrefilledFrom', sourceDate.toFormat(resolveTenantDateFormat('date')))),
        });
    }

    readonly dutyPeriods = signal<DutyPeriodDto[]>([]);

    /**
     * @param employeeId fixed employee (employee's Duty Period tab); undefined to choose one (all-employees list).
     * @param employeeLabel "code name" of the record's employee when editing from the list.
     */
    show(employeeId: number | undefined, id?: number, employeeLabel?: string): void {
        this.isNew.set(!id);
        this.showsEmployee.set(!employeeId);
        this.currentEmployee.set(undefined);
        this.employees.set([]);
        this.active.set(true);

        this.loadLookups();

        if (!id) {
            const record = new CreateOrEditEmployeeDutyPeriodDto();
            record.employeeId = employeeId;
            // Sent as 0 when roster duty is off and the field is not shown.
            record.startPoint = 0;
            this.record.set(record);

            if (!employeeId) {
                this.searchEmployees('');
            }

            this.modal().show();
        } else {
            this._service.getEmployeeDutyPeriodForEdit(id).subscribe((result) => {
                this.record.set(result.employeeDutyPeriod);
                if (employeeLabel) {
                    this.currentEmployee.set({ id: result.employeeDutyPeriod.employeeId, label: employeeLabel });
                }
                this.modal().show();
            });
        }
    }

    /**
     * Employees are searched on the server as the user types (code or name), so every employee can be found:
     * a tenant can have far more employees than one page of options.
     */
    onEmployeeFilter(text: string): void {
        clearTimeout(this.employeeSearchTimer);
        this.employeeSearchTimer = setTimeout(() => this.searchEmployees(text), 300);
    }

    private searchEmployees(text: string): void {
        this._employeesService
            .getAll(
                new GetAllEmployeesInput({
                    maxResultCount: 50,
                    skipCount: 0,
                    sorting: undefined,
                    filter: text?.trim() || undefined,
                })
            )
            .subscribe((result) =>
                this.employees.set(
                    result.items.map((e) => ({ id: e.id, label: `${e.code} ${e.fullNameEn ?? ''}`.trim() }))
                )
            );
    }

    private loadLookups(): void {
        this._service.getSettings().subscribe((settings) => this.enableRosterDuty.set(settings.enableRosterDuty));

        this._dutyPeriodsService
            .getAll(
                new GetAllDutyPeriodsInput({
                    maxResultCount: 1000,
                    skipCount: 0,
                    sorting: undefined,
                    filter: undefined,
                })
            )
            .subscribe((result) => this.dutyPeriods.set(result.items));
    }

    onShown(): void {
        document.getElementById('EmployeeDutyPeriod_DutyPeriodId')?.focus();
    }

    save(): void {
        const record = this.record();
        // Never sent blank: a prefill from an older record, or an emptied box, must not leave it undefined.
        record.startPoint = Math.max(0, Math.trunc(Number(record.startPoint) || 0));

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
        this.active.set(false);
        this.modal().hide();
    }

    updateField(field: keyof CreateOrEditEmployeeDutyPeriodDto, value: any): void {
        const current = this.record();
        (current as any)[field] = value;
        const next = new CreateOrEditEmployeeDutyPeriodDto();
        Object.assign(next, current);
        this.record.set(next);
    }

    updateStartDate(value: string): void {
        this.updateField('startDate', value ? DateTime.fromISO(value) : (undefined as any));
    }
}
