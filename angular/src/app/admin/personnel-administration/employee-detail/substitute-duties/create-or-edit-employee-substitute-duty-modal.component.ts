import { Component, computed, inject, output, signal, viewChild } from '@angular/core';
import { AppComponentBase } from '@shared/common/app-component-base';
import {
    CreateOrEditEmployeeSubstituteDutyDto,
    DutiesServiceProxy,
    DutyDto,
    EmployeeSubstituteDutiesServiceProxy,
    EmployeesServiceProxy,
    GetAllDutiesInput,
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
    selector: 'createOrEditEmployeeSubstituteDutyModal',
    templateUrl: './create-or-edit-employee-substitute-duty-modal.component.html',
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
export class CreateOrEditEmployeeSubstituteDutyModalComponent extends AppComponentBase {
    private _service = inject(EmployeeSubstituteDutiesServiceProxy);
    private _dutiesService = inject(DutiesServiceProxy);
    private _employeesService = inject(EmployeesServiceProxy);

    readonly modal = viewChild<ModalDirective>('createOrEditModal');
    readonly modalSave = output<void>();

    readonly active = signal<boolean>(false);
    readonly saving = signal<boolean>(false);
    readonly record = signal<CreateOrEditEmployeeSubstituteDutyDto>(new CreateOrEditEmployeeSubstituteDutyDto());

    readonly duties = signal<DutyDto[]>([]);

    /** Adding, not editing: the employee can only be chosen for a new record. */
    readonly isNew = signal<boolean>(false);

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

    /**
     * @param employeeId fixed employee (employee's Substitute Duty tab); undefined to choose one (all-employees list).
     * @param employeeLabel "code name" of the record's employee when editing from the list.
     */
    show(employeeId: number | undefined, id?: number, employeeLabel?: string): void {
        this.isNew.set(!id);
        this.showsEmployee.set(!employeeId);
        this.currentEmployee.set(undefined);
        this.employees.set([]);
        this.active.set(true);

        if (!id) {
            const record = new CreateOrEditEmployeeSubstituteDutyDto();
            record.employeeId = employeeId;
            this.record.set(record);
            this.loadLookups([]);

            if (!employeeId) {
                this.searchEmployees('');
            }

            this.modal().show();
        } else {
            this._service.getEmployeeSubstituteDutyForEdit(id).subscribe((result) => {
                this.record.set(result.employeeSubstituteDuty);
                if (employeeLabel) {
                    this.currentEmployee.set({ id: result.employeeSubstituteDuty.employeeId, label: employeeLabel });
                }
                this.loadLookups([result.employeeSubstituteDuty.dutyId]);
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

    // Only active duties are offered; the one already on the record stays listed even if it was made
    // inactive since.
    private loadLookups(currentDutyIds: (number | undefined)[]): void {
        this._dutiesService
            .getAll(
                new GetAllDutiesInput({
                    maxResultCount: 1000,
                    skipCount: 0,
                    sorting: undefined,
                    filter: undefined,
                    isActive: true,
                    includeIds: currentDutyIds.filter((dutyId): dutyId is number => !!dutyId),
                })
            )
            .subscribe((result) => this.duties.set(result.items));
    }

    onShown(): void {
        document.getElementById('EmployeeSubstituteDuty_DutyId')?.focus();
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

    updateField(field: keyof CreateOrEditEmployeeSubstituteDutyDto, value: any): void {
        const current = this.record();
        (current as any)[field] = value;
        const next = new CreateOrEditEmployeeSubstituteDutyDto();
        Object.assign(next, current);
        this.record.set(next);
    }

    updateSubstituteDate(value: string): void {
        this.updateField('substituteDate', value ? DateTime.fromISO(value) : (undefined as any));
    }
}
