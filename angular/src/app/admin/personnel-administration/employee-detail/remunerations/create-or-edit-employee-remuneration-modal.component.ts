import { Component, computed, inject, output, signal, viewChild } from '@angular/core';
import { AppComponentBase } from '@shared/common/app-component-base';
import {
    CreateOrEditEmployeeRemunerationDto,
    EmployeeRemunerationsServiceProxy,
    GetEmployeeRemunerationEmployeesInput,
    PaymentUnit,
    SimpleLookupDto,
} from '@shared/service-proxies/service-proxies';
import { SelectModule } from 'primeng/select';
import { ModalDirective } from 'ngx-bootstrap/modal';
import { finalize } from 'rxjs/operators';
import { AppBsModalDirective } from '@shared/common/appBsModal/app-bs-modal.directive';
import { FormsModule } from '@angular/forms';
import { ValidationMessagesComponent } from '@shared/utils/validation-messages.component';
import { ButtonBusyDirective } from '@shared/utils/button-busy.directive';
import { LocalizePipe } from '@shared/common/pipes/localize.pipe';
import { DateTime } from 'luxon';
import { DateInputDirective } from '@shared/common/dates/date-input.directive';

@Component({
    selector: 'createOrEditEmployeeRemunerationModal',
    templateUrl: './create-or-edit-employee-remuneration-modal.component.html',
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
export class CreateOrEditEmployeeRemunerationModalComponent extends AppComponentBase {
    private _service = inject(EmployeeRemunerationsServiceProxy);

    readonly modal = viewChild<ModalDirective>('createOrEditModal');
    readonly modalSave = output<void>();

    readonly active = signal<boolean>(false);
    readonly saving = signal<boolean>(false);
    readonly record = signal<CreateOrEditEmployeeRemunerationDto>(new CreateOrEditEmployeeRemunerationDto());

    readonly paymentUnits = [
        { value: PaymentUnit.Days, name: 'Days' },
        { value: PaymentUnit.Hours, name: 'Hours' },
    ];

    /**
     * True when opened from the Remuneration list (no employee given): the employee is chosen here, as on
     * legacy's own Remuneration screen. False inside an employee's record, where the employee is fixed.
     */
    readonly choosesEmployee = signal<boolean>(false);

    readonly employees = signal<SimpleLookupDto[]>([]);

    /** The dropdown's entries, "code - name" (legacy CodeWithFullNameEn). */
    readonly employeeOptions = computed(() =>
        this.employees().map((e) => ({ id: e.id, label: `${e.code} - ${e.nameEn}` }))
    );

    /** The record's employee as loaded for edit; always offered in the dropdown. */
    readonly currentEmployee = signal<SimpleLookupDto | undefined>(undefined);

    show(employeeId: number | undefined, id?: number): void {
        this.choosesEmployee.set(!employeeId);
        this.currentEmployee.set(undefined);
        this.active.set(true);

        if (this.choosesEmployee()) {
            this._service
                .getEmployeesForLookup(new GetEmployeeRemunerationEmployeesInput({ filter: undefined }))
                .subscribe((result) => this.employees.set(this.withCurrentEmployee(result.items)));
        }

        if (!id) {
            const record = new CreateOrEditEmployeeRemunerationDto();
            record.employeeId = employeeId;
            // LHRMS AfterConstruction: PaymentDate = today.
            record.paymentDate = DateTime.now().startOf('day');
            record.paymentNumber = 0;
            record.paymentUnit = PaymentUnit.Days;
            this.record.set(record);
            this.modal().show();
        } else {
            this._service.getEmployeeRemunerationForEdit(id).subscribe((result) => {
                this.record.set(result.employeeRemuneration);
                this.currentEmployee.set(
                    new SimpleLookupDto({
                        id: result.employeeRemuneration.employeeId,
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

    /** The record's own employee stays selectable even if the lookup has not come back yet. */
    private withCurrentEmployee(items: SimpleLookupDto[]): SimpleLookupDto[] {
        const current = this.currentEmployee();
        if (!current || items.some((e) => e.id === current.id)) {
            return items;
        }
        return [current, ...items];
    }

    onShown(): void {
        document
            .getElementById(
                this.choosesEmployee() ? 'EmployeeRemuneration_EmployeeId' : 'EmployeeRemuneration_PaymentDate'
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

    updateField(field: keyof CreateOrEditEmployeeRemunerationDto, value: any): void {
        const current = this.record();
        (current as any)[field] = value;
        const next = new CreateOrEditEmployeeRemunerationDto();
        Object.assign(next, current);
        this.record.set(next);
    }

    updateDateField(field: keyof CreateOrEditEmployeeRemunerationDto, value: string): void {
        this.updateField(field, value ? DateTime.fromISO(value) : (undefined as any));
    }

    updateNumberField(field: keyof CreateOrEditEmployeeRemunerationDto, value: string): void {
        this.updateField(field, value !== null && value !== undefined && value !== '' ? Number(value) : 0);
    }
}
