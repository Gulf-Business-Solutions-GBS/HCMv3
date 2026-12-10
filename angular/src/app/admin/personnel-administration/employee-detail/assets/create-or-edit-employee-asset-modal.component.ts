import { Component, computed, inject, output, signal, viewChild } from '@angular/core';
import { AppComponentBase } from '@shared/common/app-component-base';
import {
    AssetDeductionMode,
    AssetDto,
    AssetsServiceProxy,
    CreateOrEditEmployeeAssetDto,
    EmployeeAssetsServiceProxy,
    EmployeesServiceProxy,
    GetAllAssetsInput,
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
import { RecordDirectlyCheckComponent } from '@app/shared/common/record-directly/record-directly-check.component';
import { AttachmentsComponent } from '@app/shared/common/attachments/attachments.component';

interface EmployeeOption {
    id: number;
    label: string;
}

@Component({
    selector: 'createOrEditEmployeeAssetModal',
    templateUrl: './create-or-edit-employee-asset-modal.component.html',
    imports: [
        RecordDirectlyCheckComponent,
        DateInputDirective,
        AppBsModalDirective,
        FormsModule,
        SelectModule,
        ValidationMessagesComponent,
        ButtonBusyDirective,
        LocalizePipe,
        AttachmentsComponent,
    ],
})
export class CreateOrEditEmployeeAssetModalComponent extends AppComponentBase {
    private _service = inject(EmployeeAssetsServiceProxy);
    private _assetsService = inject(AssetsServiceProxy);
    private _employeesService = inject(EmployeesServiceProxy);

    readonly modal = viewChild<ModalDirective>('createOrEditModal');
    readonly modalSave = output<void>();

    readonly active = signal<boolean>(false);
    readonly saving = signal<boolean>(false);
    readonly record = signal<CreateOrEditEmployeeAssetDto>(new CreateOrEditEmployeeAssetDto());

    readonly assets = signal<AssetDto[]>([]);

    readonly assetDeductionModes = [
        { value: AssetDeductionMode.None, name: 'None' },
        { value: AssetDeductionMode.Full, name: 'Full' },
        { value: AssetDeductionMode.AboveAllowance, name: 'AboveAllowance' },
    ];

    /** Opened from the all-employees Asset list rather than an employee's record: the employee is chosen here. */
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
     * @param employeeId fixed employee (employee's Assets tab); undefined to choose one (all-employees list).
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

        this._assetsService
            .getAll(
                new GetAllAssetsInput({ maxResultCount: 1000, skipCount: 0, sorting: undefined, filter: undefined })
            )
            .subscribe((result) => this.assets.set(result.items));

        if (!id) {
            // Legacy (LHRMS) starts a new record with both dates on today.
            const today = DateTime.now().startOf('day');
            const record = new CreateOrEditEmployeeAssetDto();
            record.employeeId = employeeId;
            record.startDate = today;
            record.endDate = today;
            record.assetDeductionMode = AssetDeductionMode.None;
            this.record.set(record);
            this.modal().show();
        } else {
            this._service.getEmployeeAssetForEdit(id).subscribe((result) => {
                this.record.set(result.employeeAsset);
                if (employeeLabel) {
                    this.currentEmployee.set({ id: result.employeeAsset.employeeId, label: employeeLabel });
                }
                this.modal().show();
            });
        }
    }

    onShown(): void {
        document.getElementById('EmployeeAsset_AssetId')?.focus();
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

    updateField(field: keyof CreateOrEditEmployeeAssetDto, value: any): void {
        const current = this.record();
        (current as any)[field] = value;
        const next = new CreateOrEditEmployeeAssetDto();
        Object.assign(next, current);
        this.record.set(next);
    }

    updateDateField(field: keyof CreateOrEditEmployeeAssetDto, value: string): void {
        this.updateField(field, value ? DateTime.fromISO(value) : (undefined as any));
    }
}
