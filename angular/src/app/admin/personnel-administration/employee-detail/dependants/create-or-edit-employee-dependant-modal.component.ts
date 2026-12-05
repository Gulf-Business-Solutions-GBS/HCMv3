import { Component, computed, inject, output, signal, viewChild } from '@angular/core';
import { AppComponentBase } from '@shared/common/app-component-base';
import {
    CreateOrEditEmployeeDependantDto,
    DependantTypeDto,
    DependantTypesServiceProxy,
    EmployeeDependantsServiceProxy,
    GetAllDependantTypesInput,
    SimpleLookupDto,
} from '@shared/service-proxies/service-proxies';
import { ModalDirective } from 'ngx-bootstrap/modal';
import { finalize } from 'rxjs/operators';
import { AppBsModalDirective } from '@shared/common/appBsModal/app-bs-modal.directive';
import { FormsModule, NgForm } from '@angular/forms';
import { ValidationMessagesComponent } from '@shared/utils/validation-messages.component';
import { ButtonBusyDirective } from '@shared/utils/button-busy.directive';
import { LocalizePipe } from '@shared/common/pipes/localize.pipe';
import { DateTime } from 'luxon';
import { DateInputDirective } from '@shared/common/dates/date-input.directive';
import { SelectModule } from 'primeng/select';
import { EmployeeDependantExceptionsTabComponent } from './employee-dependant-exceptions-tab.component';

/**
 * One dependant of an employee, laid out as legacy (LHRMS) EmployeeDependant: Employee, names, dependant type and
 * birth date on the left; ticket type, dates and the three flags on the right; the dependant's exceptions in a grid
 * underneath.
 */
@Component({
    selector: 'createOrEditEmployeeDependantModal',
    templateUrl: './create-or-edit-employee-dependant-modal.component.html',
    imports: [
        DateInputDirective,
        AppBsModalDirective,
        FormsModule,
        ValidationMessagesComponent,
        ButtonBusyDirective,
        LocalizePipe,
        SelectModule,
        EmployeeDependantExceptionsTabComponent,
    ],
})
export class CreateOrEditEmployeeDependantModalComponent extends AppComponentBase {
    private _service = inject(EmployeeDependantsServiceProxy);
    private _dependantTypesService = inject(DependantTypesServiceProxy);

    readonly modal = viewChild<ModalDirective>('createOrEditModal');
    readonly recordForm = viewChild<NgForm>('recordForm');
    readonly modalSave = output<void>();

    readonly active = signal<boolean>(false);
    readonly saving = signal<boolean>(false);
    readonly record = signal<CreateOrEditEmployeeDependantDto>(new CreateOrEditEmployeeDependantDto());

    readonly dependantTypes = signal<DependantTypeDto[]>([]);

    /** Ticket types other than the employee's own (code "1"), as legacy's picklist offered. */
    readonly ticketTypes = signal<SimpleLookupDto[]>([]);

    /**
     * True when the dialog was opened with no employee given -- from the Employee Dependants list rather than from
     * inside an employee's record -- so the employee is chosen here.
     */
    readonly choosesEmployee = signal<boolean>(false);

    readonly employees = signal<SimpleLookupDto[]>([]);

    /** The dependant's employee as loaded for edit; always offered in the dropdown. */
    readonly currentEmployee = signal<SimpleLookupDto | undefined>(undefined);

    readonly employeeOptions = computed(() =>
        this.employees().map((e) => ({ id: e.id, label: `${e.code} - ${e.nameEn}` }))
    );

    /** Set when an exception was saved under the dependant, so the list behind refreshes even on Cancel. */
    readonly detailsChanged = signal<boolean>(false);

    show(employeeId: number | undefined, id?: number): void {
        this.detailsChanged.set(false);
        this.choosesEmployee.set(!employeeId);
        this.currentEmployee.set(undefined);
        this.active.set(true);

        if (this.choosesEmployee()) {
            this.loadEmployees();
        }

        this._dependantTypesService
            .getAll(
                new GetAllDependantTypesInput({
                    maxResultCount: 1000,
                    skipCount: 0,
                    sorting: undefined,
                    filter: undefined,
                })
            )
            .subscribe((result) => this.dependantTypes.set(result.items));

        this._service.getTicketTypesForLookup().subscribe((result) => this.ticketTypes.set(result.items));

        if (!id) {
            const record = new CreateOrEditEmployeeDependantDto();
            record.employeeId = employeeId;
            // Legacy EmployeeDependant.AfterConstruction: from today, open-ended.
            record.startDate = DateTime.now().startOf('day');
            record.endDate = DateTime.fromISO('9999-12-31');
            record.specialNeed = false;
            record.includeInSocialSecurity = false;
            record.includeInHealthInsurance = false;
            this.record.set(record);
            this.modal().show();
        } else {
            this._service.getEmployeeDependantForEdit(id).subscribe((result) => {
                this.record.set(result.employeeDependant);
                this.currentEmployee.set(
                    new SimpleLookupDto({
                        id: result.employeeDependant.employeeId,
                        code: result.employeeCode,
                        nameEn: result.employeeFullNameEn,
                        nameAr: undefined,
                    })
                );
                this.employees.set(this.withCurrentEmployee(this.employees()));
                this.modal().show();
            });
        }
    }

    /** The dependant's own employee stays selectable even if the lookup has not come back yet. */
    private withCurrentEmployee(items: SimpleLookupDto[]): SimpleLookupDto[] {
        const current = this.currentEmployee();
        if (!current || items.some((e) => e.id === current.id)) {
            return items;
        }

        return [current, ...items];
    }

    loadEmployees(): void {
        this._service
            .getEmployeesForLookup(undefined)
            .subscribe((result) => this.employees.set(this.withCurrentEmployee(result.items)));
    }

    onShown(): void {
        document
            .getElementById(this.choosesEmployee() ? 'EmployeeDependant_EmployeeId' : 'EmployeeDependant_NameEn')
            ?.focus();
    }

    save(): void {
        this.saving.set(true);
        this._service
            .createOrEdit(this.record())
            .pipe(finalize(() => this.saving.set(false)))
            .subscribe(() => {
                this.notify.info(this.l('SavedSuccessfully'));
                this.detailsChanged.set(false);
                this.close();
                this.modalSave.emit();
            });
    }

    /**
     * Saves a new dependant so an exception can be added under it, and keeps the dialog open on the saved
     * dependant. Undefined when the form is incomplete (it says so) or the save fails (the server's message is
     * already shown).
     */
    readonly saveForDetails = (): Promise<number | undefined> => {
        const form = this.recordForm();
        if (form && !form.valid) {
            form.control.markAllAsTouched();
            this.notify.warn(this.l('SaveDependantToAddExceptions'));
            return Promise.resolve(undefined);
        }

        this.saving.set(true);
        return new Promise((resolve) => {
            this._service
                .createOrEdit(this.record())
                .pipe(finalize(() => this.saving.set(false)))
                .subscribe({
                    next: (id) => {
                        this.notify.info(this.l('SavedSuccessfully'));
                        this.updateField('id', id);
                        this.detailsChanged.set(true);
                        resolve(id);
                    },
                    error: () => resolve(undefined),
                });
        });
    };

    onDetailsChanged(): void {
        this.detailsChanged.set(true);
    }

    close(): void {
        this.active.set(false);
        this.modal().hide();

        // A dependant saved for its exceptions, or an exception saved under it, is already stored even if the
        // dialog is cancelled, so the list behind still needs to refresh.
        if (this.detailsChanged()) {
            this.detailsChanged.set(false);
            this.modalSave.emit();
        }
    }

    /**
     * Legacy NameEn setter: once the English name is entered, Name (Ar) takes it if still empty. Done on leaving
     * the field, as legacy did on commit -- per keystroke it would copy only the first letter.
     */
    copyNameEnToNameAr(): void {
        const record = this.record();
        if (!record.nameAr && record.nameEn) {
            this.updateField('nameAr', record.nameEn);
        }
    }

    updateField(field: keyof CreateOrEditEmployeeDependantDto, value: any): void {
        const current = this.record();
        (current as any)[field] = value;
        const next = new CreateOrEditEmployeeDependantDto();
        Object.assign(next, current);
        this.record.set(next);
    }

    updateDateField(field: keyof CreateOrEditEmployeeDependantDto, value: string): void {
        this.updateField(field, value ? DateTime.fromISO(value) : (undefined as any));
    }
}
