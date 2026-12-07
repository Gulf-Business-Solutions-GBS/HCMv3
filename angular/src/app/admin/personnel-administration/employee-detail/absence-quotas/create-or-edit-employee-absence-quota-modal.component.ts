import { Component, computed, inject, output, signal, viewChild } from '@angular/core';
import { AppComponentBase } from '@shared/common/app-component-base';
import {
    AbsenceTypeDto,
    AbsenceTypesServiceProxy,
    CreateOrEditEmployeeAbsenceQuotaDto,
    EmployeeAbsenceQuotasServiceProxy,
    EmployeesServiceProxy,
    GetAllAbsenceTypesInput,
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
import { DateInputDirective } from '@shared/common/dates/date-input.directive';

interface EmployeeOption {
    id: number;
    label: string;
}

@Component({
    selector: 'createOrEditEmployeeAbsenceQuotaModal',
    templateUrl: './create-or-edit-employee-absence-quota-modal.component.html',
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
export class CreateOrEditEmployeeAbsenceQuotaModalComponent extends AppComponentBase {
    private _service = inject(EmployeeAbsenceQuotasServiceProxy);
    private _absenceTypesService = inject(AbsenceTypesServiceProxy);
    private _employeesService = inject(EmployeesServiceProxy);

    readonly modal = viewChild<ModalDirective>('createOrEditModal');
    readonly modalSave = output<void>();

    readonly active = signal<boolean>(false);
    readonly saving = signal<boolean>(false);
    readonly record = signal<CreateOrEditEmployeeAbsenceQuotaDto>(new CreateOrEditEmployeeAbsenceQuotaDto());

    readonly absenceTypes = signal<AbsenceTypeDto[]>([]);

    /**
     * Read-only balance, as legacy's non-persistent QuotaBalance:
     * QuotaAccrued - (QuotaUsed + QuotaAdjusted + QuotaForfeited), rounded to 2 decimals.
     * On save the server may still lower QuotaAccrued when the balance is over the sub group's max limit.
     */
    readonly quotaBalance = computed(() => {
        const r = this.record();
        const balance = (r.quotaAccrued ?? 0) - ((r.quotaUsed ?? 0) + (r.quotaAdjusted ?? 0) + (r.quotaForfeited ?? 0));
        return Math.round(balance * 100) / 100;
    });

    /** Opened from the all-employees Leave Quota list rather than an employee's record: the employee is chosen here. */
    readonly choosesEmployee = signal<boolean>(false);
    readonly employees = signal<EmployeeOption[]>([]);
    /** "code name" of the record's employee (passed in from the row on edit), kept if not in the loaded list. */
    readonly currentEmployee = signal<EmployeeOption | undefined>(undefined);

    readonly employeeOptions = computed(() => {
        const list = this.employees();
        const current = this.currentEmployee();
        return current && !list.some((e) => e.id === current.id) ? [current, ...list] : list;
    });

    readonly employeeLabel = computed(
        () => this.employeeOptions().find((e) => e.id === this.record().employeeId)?.label ?? ''
    );

    /**
     * @param employeeId fixed employee (employee's Leave Quota tab); undefined to choose one (all-employees list).
     * @param employeeLabel "code name" of the record's employee when editing from the list.
     */
    show(employeeId: number | undefined, id?: number, employeeLabel?: string): void {
        this.active.set(true);
        this.choosesEmployee.set(!employeeId);
        this.currentEmployee.set(undefined);

        this.employees.set([]);
        if (employeeId) {
            // Fixed employee: show its code and name in the read-only field.
            this._employeesService
                .getEmployeeProfile(employeeId)
                .subscribe((e) =>
                    this.currentEmployee.set({ id: employeeId, label: `${e.code ?? ''} ${e.fullNameEn ?? ''}`.trim() })
                );
        } else {
            this.searchEmployees('');
        }

        this._absenceTypesService
            .getAll(
                new GetAllAbsenceTypesInput({
                    maxResultCount: 1000,
                    skipCount: 0,
                    sorting: undefined,
                    filter: undefined,
                })
            )
            .subscribe((result) => this.absenceTypes.set(result.items));

        if (!id) {
            const record = new CreateOrEditEmployeeAbsenceQuotaDto();
            record.employeeId = employeeId;
            record.quotaAccrued = 0;
            record.quotaUsed = 0;
            record.quotaAdjusted = 0;
            record.quotaForfeited = 0;
            this.record.set(record);
            this.modal().show();
        } else {
            this._service.getEmployeeAbsenceQuotaForEdit(id).subscribe((result) => {
                this.record.set(result.employeeAbsenceQuota);
                if (employeeLabel) {
                    this.currentEmployee.set({ id: result.employeeAbsenceQuota.employeeId, label: employeeLabel });
                }
                this.modal().show();
            });
        }
    }

    onShown(): void {
        document.getElementById('EmployeeAbsenceQuota_AbsenceTypeId')?.focus();
    }

    /**
     * Employees are searched on the server as the user types (code or name), so every employee can be found:
     * a tenant can have far more employees than one page of options.
     */
    onEmployeeFilter(text: string): void {
        clearTimeout(this.employeeSearchTimer);
        this.employeeSearchTimer = setTimeout(() => this.searchEmployees(text), 300);
    }

    private employeeSearchTimer: ReturnType<typeof setTimeout> | undefined;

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
                this.employees.set(result.items.map((e) => ({ id: e.id, label: `${e.code} ${e.fullNameEn ?? ''}`.trim() })))
            );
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

    updateField(field: keyof CreateOrEditEmployeeAbsenceQuotaDto, value: any): void {
        const current = this.record();
        (current as any)[field] = value;
        const next = new CreateOrEditEmployeeAbsenceQuotaDto();
        Object.assign(next, current);
        this.record.set(next);
    }

    updateDateField(field: keyof CreateOrEditEmployeeAbsenceQuotaDto, value: string): void {
        this.updateField(field, value ? DateTime.fromISO(value) : (undefined as any));
    }

    updateNumberField(field: keyof CreateOrEditEmployeeAbsenceQuotaDto, value: string): void {
        this.updateField(field, value !== null && value !== undefined && value !== '' ? Number(value) : 0);
    }
}
