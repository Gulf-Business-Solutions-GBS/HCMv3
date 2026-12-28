import { Component, computed, inject, output, signal, viewChild } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { AppComponentBase } from '@shared/common/app-component-base';
import {
    CreateOrEditEmployeeHealthReimburseDto,
    EmployeeHealthReimburseBalanceDto,
    EmployeeHealthReimbursesServiceProxy,
    GetEmployeeHealthReimburseBalanceInput,
    GetEmployeeHealthReimburseEmployeesInput,
    SimpleLookupDto,
} from '@shared/service-proxies/service-proxies';
import { ModalDirective } from 'ngx-bootstrap/modal';
import { Subscription } from 'rxjs';
import { finalize } from 'rxjs/operators';
import { AppBsModalDirective } from '@shared/common/appBsModal/app-bs-modal.directive';
import { FormsModule } from '@angular/forms';
import { ValidationMessagesComponent } from '@shared/utils/validation-messages.component';
import { ButtonBusyDirective } from '@shared/utils/button-busy.directive';
import { LocalizePipe } from '@shared/common/pipes/localize.pipe';
import { LuxonFormatPipe } from '@shared/utils/luxon-format.pipe';
import { DateTime } from 'luxon';
import { AttachmentsComponent } from '@app/shared/common/attachments/attachments.component';
import { SelectModule } from 'primeng/select';
import { BusyIfDirective } from '@shared/utils/busy-if.directive';
import { DateInputDirective } from '@shared/common/dates/date-input.directive';

/**
 * One health reimburse claim, laid out as legacy (LHRMS) EmployeeHealthReimburse: Employee, Payment Date, Amount;
 * Attachment; Comments.
 *
 * <p>Opened two ways: from inside an employee's record (employee given, shown read-only) or from the Benefits
 * Management "Health Reimburse" list (no employee given, chosen here).</p>
 *
 * <p>Legacy worked out the balance on save and showed the figures only in its refusal. Here the same figures
 * (EmployeeHealthReimburse.CheckQuotaBalance) are shown as soon as the employee and payment date are known, and
 * the server applies the identical check on save.</p>
 */
@Component({
    selector: 'createOrEditEmployeeHealthReimburseModal',
    templateUrl: './create-or-edit-employee-health-reimburse-modal.component.html',
    imports: [
        DateInputDirective,
        AppBsModalDirective,
        FormsModule,
        ValidationMessagesComponent,
        ButtonBusyDirective,
        LocalizePipe,
        LuxonFormatPipe,
        DecimalPipe,
        AttachmentsComponent,
        SelectModule,
        BusyIfDirective,
    ],
})
export class CreateOrEditEmployeeHealthReimburseModalComponent extends AppComponentBase {
    private _service = inject(EmployeeHealthReimbursesServiceProxy);

    readonly modal = viewChild<ModalDirective>('createOrEditModal');
    readonly modalSave = output<void>();

    readonly active = signal<boolean>(false);
    readonly saving = signal<boolean>(false);
    readonly record = signal<CreateOrEditEmployeeHealthReimburseDto>(new CreateOrEditEmployeeHealthReimburseDto());

    /** True when opened with no employee given, so the employee is chosen in the dialog. */
    readonly choosesEmployee = signal<boolean>(false);

    readonly employees = signal<SimpleLookupDto[]>([]);

    readonly employeeOptions = computed(() =>
        this.employees().map((e) => ({ id: e.id, label: this.employeeLabel(e.code, e.nameEn) }))
    );

    /** The employee's name, shown read-only when the dialog belongs to one person. */
    readonly employeeName = signal<string>('');

    /** The legacy calculation for the chosen employee and payment date; undefined until both are known. */
    readonly balance = signal<EmployeeHealthReimburseBalanceDto | undefined>(undefined);
    readonly balanceLoading = signal<boolean>(false);

    /** The amount typed is more than can still be claimed. Blocks saving; the server refuses it too. */
    readonly exceedsBalance = computed(() => {
        const b = this.balance();
        const amount = this.record().amount ?? 0;
        return !!b && b.hasEntitlement && amount > b.claimable;
    });

    /** Nothing can be claimed for this employee and date. Blocks saving; the server refuses it too. */
    readonly noEntitlement = computed(() => {
        const b = this.balance();
        return !!b && !b.hasEntitlement;
    });

    private _balanceSubscription?: Subscription;

    /**
     * @param employeeId whose record this is, or undefined to choose the employee in the dialog.
     * @param id the claim to edit, or omitted to add one.
     */
    show(employeeId: number | undefined, id?: number): void {
        this.choosesEmployee.set(!employeeId);
        this.employeeName.set('');
        this.balance.set(undefined);
        this.active.set(true);

        this._service
            .getEmployeesForLookup(new GetEmployeeHealthReimburseEmployeesInput({ filter: undefined }))
            .subscribe((result) => {
                this.employees.set(result.items);

                if (!this.choosesEmployee() && !this.employeeName()) {
                    const employee = result.items.find((e) => e.id === employeeId);
                    this.employeeName.set(employee ? this.employeeLabel(employee.code, employee.nameEn) : '');
                }
            });

        if (!id) {
            // Legacy EmployeeHealthReimburse.AfterConstruction: Payment Date defaults to today.
            const record = new CreateOrEditEmployeeHealthReimburseDto();
            record.employeeId = employeeId;
            record.paymentDate = DateTime.now().startOf('day');
            record.amount = 0;
            this.record.set(record);
            this.loadBalance();
            this.modal().show();
        } else {
            this._service.getEmployeeHealthReimburseForEdit(id).subscribe((result) => {
                this.record.set(result.employeeHealthReimburse);
                this.employeeName.set(this.employeeLabel(result.employeeCode, result.employeeFullNameEn));
                this.loadBalance();
                this.modal().show();
            });
        }
    }

    onShown(): void {
        document
            .getElementById(
                this.choosesEmployee() ? 'EmployeeHealthReimburse_EmployeeId' : 'EmployeeHealthReimburse_PaymentDate'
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
        this._balanceSubscription?.unsubscribe();
        this.active.set(false);
        this.modal().hide();
    }

    updateEmployee(value: number): void {
        this.updateField('employeeId', value);
        this.loadBalance();
    }

    updateField(field: keyof CreateOrEditEmployeeHealthReimburseDto, value: any): void {
        const current = this.record();
        (current as any)[field] = value;
        const next = new CreateOrEditEmployeeHealthReimburseDto();
        Object.assign(next, current);
        this.record.set(next);
    }

    updatePaymentDate(value: string): void {
        const date = value ? DateTime.fromISO(value) : undefined;
        this.updateField('paymentDate', date?.isValid ? date : (undefined as any));
        this.loadBalance();
    }

    updateNumberField(field: keyof CreateOrEditEmployeeHealthReimburseDto, value: string): void {
        this.updateField(field, value !== null && value !== undefined && value !== '' ? Number(value) : 0);
    }

    employeeLabel(code: string, name: string): string {
        return [code, name].filter((part) => !!part).join(' - ');
    }

    /** Re-works the legacy figures for the current employee and payment date. */
    private loadBalance(): void {
        this._balanceSubscription?.unsubscribe();
        const r = this.record();

        if (!r.employeeId || !r.paymentDate) {
            this.balance.set(undefined);
            return;
        }

        this.balanceLoading.set(true);
        this._balanceSubscription = this._service
            .getBalance(
                new GetEmployeeHealthReimburseBalanceInput({
                    employeeId: r.employeeId,
                    paymentDate: r.paymentDate,
                    excludeClaimId: r.id,
                })
            )
            .pipe(finalize(() => this.balanceLoading.set(false)))
            .subscribe((result) => this.balance.set(result));
    }
}
