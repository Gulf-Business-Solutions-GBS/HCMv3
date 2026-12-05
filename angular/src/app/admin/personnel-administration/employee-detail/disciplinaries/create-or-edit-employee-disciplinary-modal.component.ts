import { Component, computed, inject, output, signal, viewChild } from '@angular/core';
import { SelectModule } from 'primeng/select';
import { AppComponentBase } from '@shared/common/app-component-base';
import {
    CreateOrEditEmployeeDisciplinaryDto,
    DisciplinaryTypeDto,
    DisciplinaryTypesServiceProxy,
    EmployeeDisciplinariesServiceProxy,
    EmployeeDto,
    EmployeesServiceProxy,
    GetAllDisciplinaryTypesInput,
    GetAllEmployeesInput,
    GetAllWorkLocationsInput,
    GetDisciplinaryEscalationInput,
    GetEmployeeDisciplinaryEmployeesInput,
    OrganizationUnitDto,
    SimpleLookupDto,
    OrganizationUnitServiceProxy,
    Severity,
    WorkLocationDto,
    WorkLocationsServiceProxy,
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
import { AttachmentsComponent } from '@app/shared/common/attachments/attachments.component';

@Component({
    selector: 'createOrEditEmployeeDisciplinaryModal',
    templateUrl: './create-or-edit-employee-disciplinary-modal.component.html',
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
export class CreateOrEditEmployeeDisciplinaryModalComponent extends AppComponentBase {
    private _service = inject(EmployeeDisciplinariesServiceProxy);
    private _organizationUnitService = inject(OrganizationUnitServiceProxy);
    private _workLocationsService = inject(WorkLocationsServiceProxy);
    private _disciplinaryTypesService = inject(DisciplinaryTypesServiceProxy);
    private _employeesService = inject(EmployeesServiceProxy);

    readonly modal = viewChild<ModalDirective>('createOrEditModal');
    readonly modalSave = output<void>();

    readonly active = signal<boolean>(false);
    readonly saving = signal<boolean>(false);
    readonly record = signal<CreateOrEditEmployeeDisciplinaryDto>(new CreateOrEditEmployeeDisciplinaryDto());

    readonly organizationUnits = signal<OrganizationUnitDto[]>([]);
    readonly workLocations = signal<WorkLocationDto[]>([]);
    readonly disciplinaryTypes = signal<DisciplinaryTypeDto[]>([]);
    readonly employees = signal<EmployeeDto[]>([]);

    /** The four LHRMS severities. */
    readonly severities = [
        { value: Severity.Minor, name: 'Minor' },
        { value: Severity.Moderate, name: 'Moderate' },
        { value: Severity.Serious, name: 'Serious' },
        { value: Severity.Critical, name: 'Critical' },
    ];

    /**
     * Violation Deduction Type, view only. It is not saved: as in LHRMS it is worked out from the violation
     * type's escalation steps and the employee's earlier violations of that type.
     */
    readonly deductionTypeName = signal<string>('');

    /**
     * True when opened from the Employee Violation list (no employee given): the employee is chosen here. False
     * inside an employee's record, where the employee is fixed.
     */
    readonly choosesEmployee = signal<boolean>(false);

    /** Employees for the picker, from this screen's own lookup so the list does not need Employees access. */
    readonly lookupEmployees = signal<SimpleLookupDto[]>([]);

    /** The record's employee as loaded for edit; always offered in the picker. */
    readonly currentEmployee = signal<SimpleLookupDto | undefined>(undefined);

    /** The picker's entries, "code - name". */
    readonly employeeOptions = computed(() =>
        this.withCurrentEmployee(this.lookupEmployees()).map((e) => ({ id: e.id, label: `${e.code} - ${e.nameEn}` }))
    );

    show(employeeId: number | undefined, id?: number): void {
        this.choosesEmployee.set(!employeeId);
        this.currentEmployee.set(undefined);
        this.active.set(true);

        this.loadLookups();

        if (this.choosesEmployee()) {
            this._service
                .getEmployeesForLookup(new GetEmployeeDisciplinaryEmployeesInput({ filter: undefined }))
                .subscribe((result) => this.lookupEmployees.set(result.items ?? []));
        }

        if (!id) {
            const record = new CreateOrEditEmployeeDisciplinaryDto();
            record.employeeId = employeeId;
            record.severity = Severity.Minor;
            record.wlSendToEmp = false;
            record.wlRecvFromEmp = false;
            this.record.set(record);
            this.deductionTypeName.set('');
            this.modal().show();
        } else {
            this._service.getEmployeeDisciplinaryForEdit(id).subscribe((result) => {
                this.record.set(result.employeeDisciplinary);
                this.deductionTypeName.set(result.escalation?.disciplinaryDeductionTypeNameEn ?? '');
                this.currentEmployee.set(
                    new SimpleLookupDto({
                        id: result.employeeDisciplinary.employeeId,
                        code: result.employeeCode,
                        nameEn: result.employeeFullNameEn,
                        nameAr: undefined,
                    })
                );
                this.modal().show();
            });
        }
    }

    /** The record's own employee stays selectable even if the lookup has not come back yet. */
    private withCurrentEmployee(items: SimpleLookupDto[]): SimpleLookupDto[] {
        const current = this.currentEmployee();
        if (!current || items.some((e) => e.id === current.id)) {
            return items;
        }
        return [current, ...items];
    }

    private loadLookups(): void {
        this._organizationUnitService
            .getOrganizationUnits()
            .subscribe((result) => this.organizationUnits.set(result.items ?? []));

        this._workLocationsService
            .getAll(
                new GetAllWorkLocationsInput({
                    maxResultCount: 1000,
                    skipCount: 0,
                    sorting: undefined,
                    filter: undefined,
                })
            )
            .subscribe((result) => this.workLocations.set(result.items));

        this._disciplinaryTypesService
            .getAll(
                new GetAllDisciplinaryTypesInput({
                    maxResultCount: 1000,
                    skipCount: 0,
                    sorting: undefined,
                    filter: undefined,
                })
            )
            .subscribe((result) => this.disciplinaryTypes.set(result.items));

        this._employeesService
            .getAll(
                new GetAllEmployeesInput({ maxResultCount: 1000, skipCount: 0, sorting: undefined, filter: undefined })
            )
            .subscribe((result) => this.employees.set(result.items));
    }

    onShown(): void {
        if (!this.choosesEmployee()) {
            document.getElementById('EmployeeDisciplinary_DisciplinaryTypeId')?.focus();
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

    updateField(field: keyof CreateOrEditEmployeeDisciplinaryDto, value: any): void {
        const current = this.record();
        (current as any)[field] = value;
        const next = new CreateOrEditEmployeeDisciplinaryDto();
        Object.assign(next, current);
        this.record.set(next);

        if (field === 'employeeId' || field === 'disciplinaryTypeId' || field === 'disciplinaryDate') {
            this.refreshDeductionType();
        }
    }

    /** Works the penalty out again once employee, violation type and date are all chosen. */
    private refreshDeductionType(): void {
        const record = this.record();
        if (!record.employeeId || !record.disciplinaryTypeId || !record.disciplinaryDate) {
            this.deductionTypeName.set('');
            return;
        }

        this._service
            .getDisciplinaryEscalation(
                new GetDisciplinaryEscalationInput({
                    employeeId: record.employeeId,
                    disciplinaryTypeId: record.disciplinaryTypeId,
                    disciplinaryDate: record.disciplinaryDate,
                    excludeDisciplinaryId: record.id,
                })
            )
            .subscribe((result) => this.deductionTypeName.set(result.disciplinaryDeductionTypeNameEn ?? ''));
    }

    updateDateField(field: keyof CreateOrEditEmployeeDisciplinaryDto, value: string): void {
        this.updateField(field, value ? DateTime.fromISO(value) : (undefined as any));
    }

    getTimeValue(field: keyof CreateOrEditEmployeeDisciplinaryDto): string | undefined {
        const value = (this.record() as any)[field] as DateTime | undefined;
        return value?.toFormat('HH:mm:ss') ?? undefined;
    }

    updateTimeField(field: keyof CreateOrEditEmployeeDisciplinaryDto, value: string): void {
        if (!value) {
            this.updateField(field, undefined as any);
            return;
        }
        const [hour, minute, second] = value.split(':').map((part) => Number(part));
        const current = (this.record() as any)[field] as DateTime | undefined;
        const base = current ?? DateTime.now();
        this.updateField(field, base.set({ hour, minute, second: second || 0, millisecond: 0 }));
    }
}
