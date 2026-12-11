import { Component, computed, inject, output, signal, viewChild } from '@angular/core';
import { AppComponentBase } from '@shared/common/app-component-base';
import {
    CreateOrEditEmployeeAttendanceQuotaDto,
    EmployeeAttendanceQuotasServiceProxy,
    GetEmployeeAttendanceQuotaEmployeesInput,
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
import { DateInputDirective } from '@shared/common/dates/date-input.directive';
import { SelectModule } from 'primeng/select';

/**
 * One attendance quota. Opened two ways: from inside an employee's record (employee given, shown read-only) or
 * from the Personnel Administration "Attendance Quota" list (no employee given, chosen here).
 */
@Component({
    selector: 'createOrEditEmployeeAttendanceQuotaModal',
    templateUrl: './create-or-edit-employee-attendance-quota-modal.component.html',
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
export class CreateOrEditEmployeeAttendanceQuotaModalComponent extends AppComponentBase {
    private _service = inject(EmployeeAttendanceQuotasServiceProxy);

    readonly modal = viewChild<ModalDirective>('createOrEditModal');
    readonly modalSave = output<void>();

    readonly active = signal<boolean>(false);
    readonly saving = signal<boolean>(false);
    readonly record = signal<CreateOrEditEmployeeAttendanceQuotaDto>(new CreateOrEditEmployeeAttendanceQuotaDto());

    /** True when opened with no employee given, so the employee is chosen in the dialog. */
    readonly choosesEmployee = signal<boolean>(false);
    readonly employees = signal<SimpleLookupDto[]>([]);
    readonly employeeOptions = computed(() =>
        this.employees().map((e) => ({ id: e.id, label: this.employeeLabel(e.code, e.nameEn) }))
    );
    /** The employee's name, shown read-only when the dialog belongs to one person. */
    readonly employeeName = signal<string>('');

    /**
     * @param employeeId whose quota this is, or undefined to choose the employee in the dialog.
     * @param id the quota to edit, or omitted to add one.
     */
    show(employeeId: number | undefined, id?: number): void {
        this.choosesEmployee.set(!employeeId);
        this.employeeName.set('');
        this.active.set(true);

        this._service
            .getEmployeesForLookup(new GetEmployeeAttendanceQuotaEmployeesInput({ filter: undefined }))
            .subscribe((result) => {
                this.employees.set(result.items);
                if (!this.choosesEmployee() && !this.employeeName()) {
                    const employee = result.items.find((e) => e.id === employeeId);
                    this.employeeName.set(employee ? this.employeeLabel(employee.code, employee.nameEn) : '');
                }
            });

        if (!id) {
            const record = new CreateOrEditEmployeeAttendanceQuotaDto();
            record.employeeId = employeeId;
            record.quotaAccrued = 0;
            record.quotaUsed = 0;
            this.record.set(record);
            this.modal().show();
        } else {
            this._service.getEmployeeAttendanceQuotaForEdit(id).subscribe((result) => {
                this.record.set(result.employeeAttendanceQuota);
                this.employeeName.set(this.employeeLabel(result.employeeCode, result.employeeFullNameEn));
                this.modal().show();
            });
        }
    }

    onShown(): void {
        document
            .getElementById(
                this.choosesEmployee() ? 'EmployeeAttendanceQuota_EmployeeId' : 'EmployeeAttendanceQuota_EntitlementFrom'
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

    updateField(field: keyof CreateOrEditEmployeeAttendanceQuotaDto, value: any): void {
        const current = this.record();
        (current as any)[field] = value;
        const next = new CreateOrEditEmployeeAttendanceQuotaDto();
        Object.assign(next, current);
        this.record.set(next);
    }

    updateDateField(field: keyof CreateOrEditEmployeeAttendanceQuotaDto, value: string): void {
        this.updateField(field, value ? DateTime.fromISO(value) : (undefined as any));
    }

    updateNumberField(field: keyof CreateOrEditEmployeeAttendanceQuotaDto, value: string): void {
        this.updateField(field, value !== null && value !== undefined && value !== '' ? Number(value) : 0);
    }

    private employeeLabel(code: string | undefined, name: string | undefined): string {
        return [code, name].filter((part) => !!part).join(' - ');
    }
}
