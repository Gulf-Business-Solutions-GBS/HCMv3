import { Component, computed, inject, output, signal, viewChild } from '@angular/core';
import { AppComponentBase } from '@shared/common/app-component-base';
import {
    CreateOrEditEmployeeWorkflowRoleDto,
    EmployeeWorkflowRolesServiceProxy,
    GetAllWorkflowRolesInput,
    GetEmployeeWorkflowRoleEmployeesInput,
    SimpleLookupDto,
    WorkflowRoleDto,
    WorkflowRolesServiceProxy,
} from '@shared/service-proxies/service-proxies';
import { ModalDirective } from 'ngx-bootstrap/modal';
import { DateTime } from 'luxon';
import { finalize } from 'rxjs/operators';
import { AppBsModalDirective } from '@shared/common/appBsModal/app-bs-modal.directive';
import { FormsModule } from '@angular/forms';
import { ValidationMessagesComponent } from '@shared/utils/validation-messages.component';
import { ButtonBusyDirective } from '@shared/utils/button-busy.directive';
import { LocalizePipe } from '@shared/common/pipes/localize.pipe';
import { SelectModule } from 'primeng/select';
import { DateInputDirective } from '@shared/common/dates/date-input.directive';

/**
 * Assigns one employee to one workflow role for a date range, laid out as legacy (LHRMS) EmployeeWorkflowRole:
 * Employee, Workflow Role, Start Date, End Date.
 *
 * <p>Opened two ways: from inside an employee's record (employee given, shown read-only) or from the Personnel
 * Administration "Workflow Role" list (no employee given, chosen here).</p>
 *
 * <p>The dates are the easiest thing to get wrong: approver resolution only sees an assignment while today falls
 * inside the range, so a row dated in the past is a chain that reaches nobody. A new assignment therefore starts
 * today by default rather than empty.</p>
 */
@Component({
    selector: 'createOrEditEmployeeWorkflowRoleModal',
    templateUrl: './create-or-edit-employee-workflow-role-modal.component.html',
    imports: [DateInputDirective, AppBsModalDirective, FormsModule, ValidationMessagesComponent, ButtonBusyDirective, LocalizePipe, SelectModule],
})
export class CreateOrEditEmployeeWorkflowRoleModalComponent extends AppComponentBase {
    private _service = inject(EmployeeWorkflowRolesServiceProxy);
    private _workflowRolesService = inject(WorkflowRolesServiceProxy);

    readonly modal = viewChild<ModalDirective>('createOrEditModal');
    readonly modalSave = output<void>();

    readonly active = signal<boolean>(false);
    readonly saving = signal<boolean>(false);
    readonly record = signal<CreateOrEditEmployeeWorkflowRoleDto>(new CreateOrEditEmployeeWorkflowRoleDto());
    readonly workflowRoles = signal<WorkflowRoleDto[]>([]);

    /** True when opened with no employee given, so the employee is chosen in the dialog. */
    readonly choosesEmployee = signal<boolean>(false);

    readonly employees = signal<SimpleLookupDto[]>([]);

    readonly employeeOptions = computed(() =>
        this.employees().map((e) => ({ id: e.id, label: this.employeeLabel(e.code, e.nameEn) }))
    );

    /** The employee's name, shown read-only when the dialog belongs to one person. */
    readonly employeeName = signal<string>('');

    /**
     * True when the range being entered does not include today, so the assignment will save correctly and
     * still resolve to nobody. Shown rather than blocked: dating an assignment ahead of a transfer is a
     * legitimate thing to do, and so is recording one that has ended.
     */
    readonly isNotActiveToday = signal<boolean>(false);

    /** Legacy: "EndDate cannot be earlier than Start Date." Blocks saving. */
    readonly isEndBeforeStart = signal<boolean>(false);

    /**
     * @param employeeId whose record this is, or undefined to choose the employee in the dialog.
     * @param id the assignment to edit, or omitted to add one.
     */
    show(employeeId: number | undefined, id?: number): void {
        this.choosesEmployee.set(!employeeId);
        this.employeeName.set('');
        this.active.set(true);

        this._service
            .getEmployeesForLookup(new GetEmployeeWorkflowRoleEmployeesInput({ filter: undefined }))
            .subscribe((result) => {
                this.employees.set(result.items);

                if (!this.choosesEmployee() && !this.employeeName()) {
                    const employee = result.items.find((e) => e.id === employeeId);
                    this.employeeName.set(employee ? this.employeeLabel(employee.code, employee.nameEn) : '');
                }
            });

        this._workflowRolesService
            .getAll(
                new GetAllWorkflowRolesInput({
                    maxResultCount: 1000,
                    skipCount: 0,
                    sorting: undefined,
                    filter: undefined,
                })
            )
            .subscribe((result) => this.workflowRoles.set(result.items));

        if (!id) {
            // Legacy EmployeeWorkflowRole.AfterConstruction: Start Date and End Date both default to today.
            const record = new CreateOrEditEmployeeWorkflowRoleDto();
            record.employeeId = employeeId;
            record.startDate = DateTime.now().startOf('day');
            record.endDate = DateTime.now().startOf('day');
            this.record.set(record);
            this.refreshWarning();
            this.modal().show();
        } else {
            this._service.getEmployeeWorkflowRoleForEdit(id).subscribe((result) => {
                this.record.set(result.employeeWorkflowRole);
                this.employeeName.set(this.employeeLabel(result.employeeCode, result.employeeFullNameEn));
                this.refreshWarning();
                this.modal().show();
            });
        }
    }

    onShown(): void {
        document
            .getElementById(this.choosesEmployee() ? 'EmployeeWorkflowRole_EmployeeId' : 'EmployeeWorkflowRole_WorkflowRoleId')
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

    employeeLabel(code: string | undefined, name: string | undefined): string {
        return [code, name].filter((part) => !!part).join(' - ');
    }

    updateField(field: keyof CreateOrEditEmployeeWorkflowRoleDto, value: any): void {
        const current = this.record();
        (current as any)[field] = value;

        // A new instance, not a mutation: the signal compares by reference, so editing in place leaves the
        // template and the warnings below reading stale values.
        const next = new CreateOrEditEmployeeWorkflowRoleDto();
        Object.assign(next, current);
        this.record.set(next);

        this.refreshWarning();
    }

    updateDateField(field: keyof CreateOrEditEmployeeWorkflowRoleDto, value: string): void {
        this.updateField(field, value ? DateTime.fromISO(value) : (undefined as any));
    }

    private refreshWarning(): void {
        const record = this.record();

        if (!record.startDate || !record.endDate) {
            this.isNotActiveToday.set(false);
            this.isEndBeforeStart.set(false);
            return;
        }

        const start = record.startDate.startOf('day');
        const end = record.endDate.startOf('day');
        const today = DateTime.now().startOf('day');

        this.isEndBeforeStart.set(end < start);
        this.isNotActiveToday.set(start > today || end < today);
    }
}
