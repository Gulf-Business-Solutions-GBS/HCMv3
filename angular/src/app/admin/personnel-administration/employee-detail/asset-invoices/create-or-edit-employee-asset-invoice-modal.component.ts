import { Component, inject, output, signal, viewChild } from '@angular/core';
import { AppComponentBase } from '@shared/common/app-component-base';
import {
    AssetDto,
    AssetsServiceProxy,
    CalculateEmployeeAssetInvoiceAmountsInput,
    CreateOrEditEmployeeAssetInvoiceDto,
    EmployeeAssetInvoicesServiceProxy,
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
import { AttachmentsComponent } from '@app/shared/common/attachments/attachments.component';

interface EmployeeOption {
    id: number;
    label: string;
}

@Component({
    selector: 'createOrEditEmployeeAssetInvoiceModal',
    templateUrl: './create-or-edit-employee-asset-invoice-modal.component.html',
    imports: [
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
export class CreateOrEditEmployeeAssetInvoiceModalComponent extends AppComponentBase {
    private _service = inject(EmployeeAssetInvoicesServiceProxy);
    private _assetsService = inject(AssetsServiceProxy);
    private _employeesService = inject(EmployeesServiceProxy);

    readonly modal = viewChild<ModalDirective>('createOrEditModal');
    readonly modalSave = output<void>();

    readonly active = signal<boolean>(false);
    readonly saving = signal<boolean>(false);
    readonly record = signal<CreateOrEditEmployeeAssetInvoiceDto>(new CreateOrEditEmployeeAssetInvoiceDto());

    readonly assets = signal<AssetDto[]>([]);

    /** Opened from the all-employees Asset Invoices list: the employee is shown, and chosen here for a new invoice. */
    readonly showsEmployee = signal<boolean>(false);
    readonly choosesEmployee = signal<boolean>(false);
    readonly employees = signal<EmployeeOption[]>([]);
    /** "code name" of the invoice's employee when it is fixed (edit, or the list is filtered to one employee). */
    readonly employeeLabel = signal<string>('');

    private employeeSearchTimer: ReturnType<typeof setTimeout> | undefined;

    /**
     * @param employeeId fixed employee (employee's Asset Invoices tab); undefined to choose one (all-employees list).
     * @param employeeLabel "code name" of the employee, passed by the all-employees list so the form shows it.
     */
    show(employeeId: number | undefined, id?: number, employeeLabel?: string): void {
        this.active.set(true);
        this.showsEmployee.set(!employeeId || !!employeeLabel);
        this.choosesEmployee.set(!employeeId && !id);
        this.employeeLabel.set(employeeLabel ?? '');
        this.employees.set([]);
        if (this.choosesEmployee()) {
            this.searchEmployees('');
        }

        this._assetsService
            .getAll(
                new GetAllAssetsInput({ maxResultCount: 1000, skipCount: 0, sorting: undefined, filter: undefined })
            )
            .subscribe((result) => this.assets.set(result.items));

        if (!id) {
            const record = new CreateOrEditEmployeeAssetInvoiceDto();
            record.employeeId = employeeId;
            record.invoiceDate = DateTime.now().startOf('day');
            record.invoiceAmount = 0;
            record.employeePlanAmount = 0;
            record.deductionAmount = 0;
            record.deductFromEmployee = false;
            this.record.set(record);
            this.modal().show();
        } else {
            this._service.getEmployeeAssetInvoiceForEdit(id).subscribe((result) => {
                this.record.set(result.employeeAssetInvoice);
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
            .subscribe((result) => {
                const found = result.items.map((e) => ({ id: e.id, label: `${e.code} ${e.fullNameEn ?? ''}`.trim() }));
                // Keep the chosen employee in the options, or the select would show it as blank.
                const selected = this.employees().find((e) => e.id === this.record().employeeId);
                this.employees.set(selected && !found.some((e) => e.id === selected.id) ? [selected, ...found] : found);
            });
    }

    onShown(): void {
        document.getElementById(this.choosesEmployee() ? 'EmployeeAssetInvoice_EmployeeId' : 'EmployeeAssetInvoice_AssetId')?.focus();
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

    updateField(field: keyof CreateOrEditEmployeeAssetInvoiceDto, value: any): void {
        const current = this.record();
        (current as any)[field] = value;
        const next = new CreateOrEditEmployeeAssetInvoiceDto();
        Object.assign(next, current);
        this.record.set(next);

        if (field === 'employeeId' || field === 'assetId' || field === 'invoiceDate' || field === 'invoiceAmount') {
            this.scheduleRecalculate();
        }
    }

    /**
     * Employee Plan Amount and Deduction Amount are read-only and worked out by the server, as in legacy (LHRMS),
     * whenever the asset, invoice date or invoice amount changes. The server works them out again on save, so
     * what is shown here is only ever a preview.
     */
    private scheduleRecalculate(): void {
        clearTimeout(this.recalculateTimer);
        this.recalculateTimer = setTimeout(() => this.recalculate(), 300);
    }

    private recalculate(): void {
        const r = this.record();
        if (!r.employeeId || !r.assetId || !r.invoiceDate?.isValid) {
            this.setAmounts(0, 0);
            return;
        }

        const request = ++this.recalculateRequest;
        this._service
            .calculateAmounts(
                new CalculateEmployeeAssetInvoiceAmountsInput({
                    employeeId: r.employeeId,
                    assetId: r.assetId,
                    invoiceDate: r.invoiceDate,
                    invoiceAmount: r.invoiceAmount ?? 0,
                })
            )
            .subscribe((amounts) => {
                // A slower, older answer must not overwrite a newer one.
                if (request === this.recalculateRequest) {
                    this.setAmounts(amounts.employeePlanAmount, amounts.deductionAmount);
                }
            });
    }

    private setAmounts(employeePlanAmount: number, deductionAmount: number): void {
        const next = new CreateOrEditEmployeeAssetInvoiceDto();
        Object.assign(next, this.record());
        next.employeePlanAmount = employeePlanAmount;
        next.deductionAmount = deductionAmount;
        this.record.set(next);
    }

    private recalculateTimer: ReturnType<typeof setTimeout> | undefined;
    private recalculateRequest = 0;

    updateDateField(field: keyof CreateOrEditEmployeeAssetInvoiceDto, value: string): void {
        this.updateField(field, value ? DateTime.fromISO(value) : (undefined as any));
    }

    updateNumberField(field: keyof CreateOrEditEmployeeAssetInvoiceDto, value: string): void {
        this.updateField(field, value !== null && value !== undefined && value !== '' ? Number(value) : 0);
    }
}
