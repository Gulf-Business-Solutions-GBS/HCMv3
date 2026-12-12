import { Component, computed, inject, output, signal, viewChild } from '@angular/core';
import { AppComponentBase } from '@shared/common/app-component-base';
import {
    CreateOrEditEmployeeBenefitExceptionDto,
    EmployeeBenefitExceptionsServiceProxy,
    ExceptionBenefitType,
    GetEmployeeBenefitExceptionEmployeesInput,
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

/** Legacy's "no end" date, what a new exception runs to unless someone changes it. */
const OPEN_END_DATE = '9999-12-31';

/**
 * One benefit exception, laid out as legacy (LHRMS) EmployeeBenefitException_DetailView: Employee, Exception Benefit
 * Type, Start Date, End Date, Amount, Comments.
 *
 * <p>Opened two ways: from inside an employee's record (employee given, shown read-only) or from the "Benefit
 * Exception" list (no employee given, chosen here from every employee, as legacy's lookup).</p>
 */
@Component({
    selector: 'createOrEditEmployeeBenefitExceptionModal',
    templateUrl: './create-or-edit-employee-benefit-exception-modal.component.html',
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
export class CreateOrEditEmployeeBenefitExceptionModalComponent extends AppComponentBase {
    private _service = inject(EmployeeBenefitExceptionsServiceProxy);

    readonly modal = viewChild<ModalDirective>('createOrEditModal');
    readonly modalSave = output<void>();

    readonly active = signal<boolean>(false);
    readonly saving = signal<boolean>(false);
    readonly record = signal<CreateOrEditEmployeeBenefitExceptionDto>(new CreateOrEditEmployeeBenefitExceptionDto());

    /** True when opened from the list, so the employee is chosen (or changed) in the dialog. */
    readonly choosesEmployee = signal<boolean>(false);
    readonly employees = signal<SimpleLookupDto[]>([]);
    readonly employeeOptions = computed(() =>
        this.employees().map((e) => ({ id: e.id, label: this.employeeLabel(e.code, e.nameEn) }))
    );
    /** The employee's code and name, shown read-only when the dialog belongs to one person. */
    readonly employeeName = signal<string>('');

    readonly exceptionBenefitTypes = [
        { value: ExceptionBenefitType.Ticket, name: 'Ticket' },
        { value: ExceptionBenefitType.HealthReimbursment, name: 'HealthReimbursment' },
    ];

    /**
     * @param employeeId whose record this is, or undefined to choose the employee in the dialog.
     * @param id the record to edit, or omitted to add one.
     */
    show(employeeId: number | undefined, id?: number): void {
        this.choosesEmployee.set(!employeeId);
        this.employeeName.set('');
        this.active.set(true);
        this.loadEmployees(employeeId);

        if (!id) {
            const record = new CreateOrEditEmployeeBenefitExceptionDto();
            record.employeeId = employeeId;
            record.exceptionBenefitType = ExceptionBenefitType.Ticket;
            // Legacy AfterConstruction: from today, with no end. Nothing is filled in from an earlier exception: one
            // of the same type in force on the same date is an overlap, not a template.
            record.startDate = DateTime.local().startOf('day');
            record.endDate = DateTime.fromISO(OPEN_END_DATE);
            record.amount = 0;
            this.record.set(record);
            this.modal().show();
        } else {
            this._service.getEmployeeBenefitExceptionForEdit(id).subscribe((result) => {
                const exception = result.employeeBenefitException;
                this.record.set(exception);
                this.employeeName.set(this.employeeLabel(result.employeeCode, result.employeeFullNameEn));
                this.employees.set(
                    this.withEmployees(this.employees(), [
                        new SimpleLookupDto({
                            id: exception.employeeId,
                            code: result.employeeCode,
                            nameEn: result.employeeFullNameEn,
                            nameAr: undefined,
                        }),
                    ])
                );
                this.modal().show();
            });
        }
    }

    /** Legacy's employee lookup has no criteria: every employee is offered. */
    private loadEmployees(employeeId: number | undefined): void {
        this._service
            .getEmployeesForLookup(new GetEmployeeBenefitExceptionEmployeesInput({ filter: undefined }))
            .subscribe((result) => {
                const chosen = this.employees().filter((e) => e.id === this.record().employeeId);
                this.employees.set(this.withEmployees(result.items, chosen));
                // Opened from an employee's record to add a row: name that employee.
                if (employeeId && !this.employeeName()) {
                    const employee = result.items.find((e) => e.id === employeeId);
                    if (employee) {
                        this.employeeName.set(this.employeeLabel(employee.code, employee.nameEn));
                    }
                }
            });
    }

    /** The record's own employee stays selectable even if the lookup has not come back yet. */
    private withEmployees(items: SimpleLookupDto[], employees: SimpleLookupDto[]): SimpleLookupDto[] {
        return [...employees.filter((employee) => !items.some((e) => e.id === employee.id)), ...items];
    }

    private employeeLabel(code: string | undefined, name: string | undefined): string {
        return [code, name].filter((part) => !!part).join(' - ');
    }

    onShown(): void {
        const focusId = this.choosesEmployee()
            ? 'EmployeeBenefitException_EmployeeId'
            : 'EmployeeBenefitException_ExceptionBenefitType';
        document.getElementById(focusId)?.focus();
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

    updateField(field: keyof CreateOrEditEmployeeBenefitExceptionDto, value: any): void {
        const current = this.record();
        (current as any)[field] = value;
        const next = new CreateOrEditEmployeeBenefitExceptionDto();
        Object.assign(next, current);
        this.record.set(next);
    }

    updateDateField(field: keyof CreateOrEditEmployeeBenefitExceptionDto, value: string): void {
        this.updateField(field, value ? DateTime.fromISO(value) : (undefined as any));
    }

    updateNumberField(field: keyof CreateOrEditEmployeeBenefitExceptionDto, value: string): void {
        this.updateField(field, value !== null && value !== undefined && value !== '' ? Number(value) : 0);
    }
}
