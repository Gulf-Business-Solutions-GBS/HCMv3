import { Component, computed, inject, output, signal, viewChild } from '@angular/core';
import { AppComponentBase } from '@shared/common/app-component-base';
import {
    CreateOrEditEmployeeSocialSecurityClaimDto,
    EmployeeSocialSecurityClaimsServiceProxy,
    EmployeesServiceProxy,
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
    selector: 'createOrEditEmployeeSocialSecurityClaimModal',
    templateUrl: './create-or-edit-employee-social-security-claim-modal.component.html',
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
export class CreateOrEditEmployeeSocialSecurityClaimModalComponent extends AppComponentBase {
    private _service = inject(EmployeeSocialSecurityClaimsServiceProxy);
    private _employeesService = inject(EmployeesServiceProxy);

    readonly modal = viewChild<ModalDirective>('createOrEditModal');
    readonly modalSave = output<void>();

    readonly active = signal<boolean>(false);
    readonly saving = signal<boolean>(false);
    readonly record = signal<CreateOrEditEmployeeSocialSecurityClaimDto>(
        new CreateOrEditEmployeeSocialSecurityClaimDto()
    );

    /** Opened from the all-employees list rather than an employee's record: the employee is chosen here. */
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

    private employeeSearchTimer: ReturnType<typeof setTimeout> | undefined;

    /**
     * @param employeeId fixed employee (the employee's own record); undefined to choose one (all-employees list).
     * @param employeeLabel "code name" of the record's employee when editing from the list.
     */
    show(employeeId: number | undefined, id?: number, employeeLabel?: string): void {
        this.loadEmployees(employeeId);
        this.active.set(true);

        if (!id) {
            const record = new CreateOrEditEmployeeSocialSecurityClaimDto();
            record.employeeId = employeeId;
            record.employeeContributionAmount = 0;
            record.employerContributionAmount = 0;
            // Legacy AfterConstruction: a new claim is dated today.
            record.claimDate = DateTime.now().startOf('day');
            this.record.set(record);
            this.modal().show();
        } else {
            this._service.getEmployeeSocialSecurityClaimForEdit(id).subscribe((result) => {
                this.record.set(result.employeeSocialSecurityClaim);
                if (employeeLabel) {
                    this.currentEmployee.set({ id: result.employeeSocialSecurityClaim.employeeId, label: employeeLabel });
                }
                this.modal().show();
            });
        }
    }

    onShown(): void {
        document.getElementById('EmployeeSocialSecurityClaim_ClaimDate')?.focus();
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
                this.employees.set(result.items.map((e) => ({ id: e.id, label: `${e.code} ${e.fullNameEn ?? ''}`.trim() })))
            );
    }

    /** Fixed employee: its code and name for the read-only field; otherwise the first options to choose from. */
    private loadEmployees(employeeId: number | undefined): void {
        this.choosesEmployee.set(!employeeId);
        this.currentEmployee.set(undefined);
        this.employees.set([]);

        if (employeeId) {
            this._employeesService
                .getEmployeeProfile(employeeId)
                .subscribe((e) =>
                    this.currentEmployee.set({ id: employeeId, label: `${e.code ?? ''} ${e.fullNameEn ?? ''}`.trim() })
                );
        } else {
            this.searchEmployees('');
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

    updateField(field: keyof CreateOrEditEmployeeSocialSecurityClaimDto, value: any): void {
        const current = this.record();
        (current as any)[field] = value;
        const next = new CreateOrEditEmployeeSocialSecurityClaimDto();
        Object.assign(next, current);
        this.record.set(next);
    }

    updateDateField(field: keyof CreateOrEditEmployeeSocialSecurityClaimDto, value: string): void {
        this.updateField(field, value ? DateTime.fromISO(value) : (undefined as any));
    }

    updateNumberField(field: keyof CreateOrEditEmployeeSocialSecurityClaimDto, value: string): void {
        this.updateField(field, value !== null && value !== undefined && value !== '' ? Number(value) : 0);
    }
}
