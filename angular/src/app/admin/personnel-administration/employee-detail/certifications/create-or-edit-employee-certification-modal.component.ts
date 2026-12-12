import { Component, computed, inject, output, signal, viewChild } from '@angular/core';
import { AppComponentBase } from '@shared/common/app-component-base';
import {
    CertificationType,
    CreateOrEditEmployeeCertificationDto,
    EmployeeCertificationsServiceProxy,
    GetAllInstitutionsInput,
    GetEmployeeCertificationEmployeesInput,
    InstitutionDto,
    InstitutionsServiceProxy,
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
 * One certification of an employee, laid out as legacy (LHRMS) EmployeeCertification_DetailView: Employee, Start Date,
 * End Date, Course, Institution, Duration, Certification Type, Certificate, Grade.
 *
 * <p>Opened two ways: from inside an employee's record (employee given, shown read-only) or from the Personnel
 * Administration "Certification" list (no employee given, chosen here from every employee, as legacy's lookup).</p>
 */

@Component({
    selector: 'createOrEditEmployeeCertificationModal',
    templateUrl: './create-or-edit-employee-certification-modal.component.html',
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
export class CreateOrEditEmployeeCertificationModalComponent extends AppComponentBase {
    private _service = inject(EmployeeCertificationsServiceProxy);
    private _institutionsService = inject(InstitutionsServiceProxy);

    readonly modal = viewChild<ModalDirective>('createOrEditModal');
    readonly modalSave = output<void>();

    readonly active = signal<boolean>(false);
    readonly saving = signal<boolean>(false);
    readonly record = signal<CreateOrEditEmployeeCertificationDto>(new CreateOrEditEmployeeCertificationDto());
    readonly institutions = signal<InstitutionDto[]>([]);

    readonly certificationTypes = [
        { value: CertificationType.Professional, name: 'Professional' },
        { value: CertificationType.Training, name: 'Training' },
    ];

    /** True when opened from the list, so the employee is chosen (or changed) in the dialog. */
    readonly choosesEmployee = signal<boolean>(false);
    readonly employees = signal<SimpleLookupDto[]>([]);
    readonly employeeOptions = computed(() =>
        this.employees().map((e) => ({ id: e.id, label: this.employeeLabel(e.code, e.nameEn) }))
    );
    /** The employee's code and name, shown read-only when the dialog belongs to one person. */
    readonly employeeName = signal<string>('');

    /**
     * @param employeeId whose record this is, or undefined to choose the employee in the dialog.
     * @param id the record to edit, or omitted to add one.
     */
    show(employeeId: number | undefined, id?: number): void {
        this.choosesEmployee.set(!employeeId);
        this.employeeName.set('');
        this.active.set(true);
        this.loadEmployees(employeeId);

        this._institutionsService
            .getAll(
                new GetAllInstitutionsInput({
                    maxResultCount: 1000,
                    skipCount: 0,
                    sorting: undefined,
                    filter: undefined,
                })
            )
            .subscribe((result) => this.institutions.set(result.items));

        if (!id) {
            const record = new CreateOrEditEmployeeCertificationDto();
            record.employeeId = employeeId;
            // Legacy AfterConstruction: from today, with no end (31/12/9999).
            record.startDate = DateTime.local().startOf('day');
            record.endDate = DateTime.local(9999, 12, 31);
            record.certificationType = CertificationType.Professional;
            this.record.set(record);
            this.modal().show();
        } else {
            this._service.getEmployeeCertificationForEdit(id).subscribe((result) => {
                this.record.set(result.employeeCertification);
                this.employeeName.set(this.employeeLabel(result.employeeCode, result.employeeFullNameEn));
                this.employees.set(
                    this.withEmployee(
                        this.employees(),
                        new SimpleLookupDto({
                            id: result.employeeCertification.employeeId,
                            code: result.employeeCode,
                            nameEn: result.employeeFullNameEn,
                            nameAr: undefined,
                        })
                    )
                );
                this.modal().show();
            });
        }
    }

    /** Legacy's Employee lookup has no criteria: every employee is offered. */
    private loadEmployees(employeeId: number | undefined): void {
        this._service
            .getEmployeesForLookup(new GetEmployeeCertificationEmployeesInput({ filter: undefined }))
            .subscribe((result) => {
                const current = this.employees().find((e) => e.id === this.record().employeeId);
                this.employees.set(current ? this.withEmployee(result.items, current) : result.items);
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
    private withEmployee(items: SimpleLookupDto[], employee: SimpleLookupDto): SimpleLookupDto[] {
        return items.some((e) => e.id === employee.id) ? items : [employee, ...items];
    }

    private employeeLabel(code: string | undefined, name: string | undefined): string {
        return [code, name].filter((part) => !!part).join(' - ');
    }

    onShown(): void {
        const focusId = this.choosesEmployee() ? 'EmployeeCertification_EmployeeId' : 'EmployeeCertification_Course';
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

    updateField(field: keyof CreateOrEditEmployeeCertificationDto, value: any): void {
        const current = this.record();
        (current as any)[field] = value;
        const next = new CreateOrEditEmployeeCertificationDto();
        Object.assign(next, current);
        this.record.set(next);
    }

    updateDateField(field: 'startDate' | 'endDate', value: string): void {
        this.updateField(field, value ? DateTime.fromISO(value) : (undefined as any));
    }
}
