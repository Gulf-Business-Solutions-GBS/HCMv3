import { Component, computed, inject, output, signal, viewChild } from '@angular/core';
import { AppComponentBase } from '@shared/common/app-component-base';
import {
    CopyEmployeeWageAccountsInput,
    EmployeeWageAccountCopyType,
    EmployeeWageAccountsServiceProxy,
    GetEmployeeWageAccountEmployeesInput,
    SimpleLookupDto,
} from '@shared/service-proxies/service-proxies';
import { ModalDirective } from 'ngx-bootstrap/modal';
import { finalize } from 'rxjs/operators';
import { AppBsModalDirective } from '@shared/common/appBsModal/app-bs-modal.directive';
import { FormsModule } from '@angular/forms';
import { ValidationMessagesComponent } from '@shared/utils/validation-messages.component';
import { ButtonBusyDirective } from '@shared/utils/button-busy.directive';
import { LocalizePipe } from '@shared/common/pipes/localize.pipe';
import { SelectModule } from 'primeng/select';
import { DateTime } from 'luxon';
import { DateInputDirective } from '@shared/common/dates/date-input.directive';

/**
 * Legacy "Copy WageAccount Assignment" popup (EmployeeWageAccountCopy_DetailView). Copy Type picks the fields:
 * by Employee -- From Employee, To Employee, To Effective Date; by Wage Type -- From Wage Type, To Wage Type.
 */
@Component({
    selector: 'copyEmployeeWageAccountsModal',
    templateUrl: './copy-employee-wage-accounts-modal.component.html',
    imports: [DateInputDirective, AppBsModalDirective, FormsModule, ValidationMessagesComponent, ButtonBusyDirective, LocalizePipe, SelectModule],
})
export class CopyEmployeeWageAccountsModalComponent extends AppComponentBase {
    private _service = inject(EmployeeWageAccountsServiceProxy);

    readonly modal = viewChild<ModalDirective>('copyModal');
    readonly modalSave = output<void>();

    readonly CopyType = EmployeeWageAccountCopyType;

    readonly active = signal<boolean>(false);
    readonly saving = signal<boolean>(false);
    readonly input = signal<CopyEmployeeWageAccountsInput>(new CopyEmployeeWageAccountsInput());

    readonly employees = signal<SimpleLookupDto[]>([]);
    readonly employeeOptions = computed(() =>
        this.employees().map((e) => ({ id: e.id, label: [e.code, e.nameEn].filter((p) => !!p).join(' - ') }))
    );
    readonly fromWageTypes = signal<SimpleLookupDto[]>([]);
    readonly toWageTypes = signal<SimpleLookupDto[]>([]);

    show(): void {
        const input = new CopyEmployeeWageAccountsInput();
        input.copyType = EmployeeWageAccountCopyType.Employee;
        this.input.set(input);
        this.active.set(true);

        this._service
            .getEmployeesForLookup(new GetEmployeeWageAccountEmployeesInput({ filter: undefined }))
            .subscribe((result) => this.employees.set(result.items));
        this._service.getCopyLookups().subscribe((result) => {
            this.fromWageTypes.set(result.fromWageTypes);
            this.toWageTypes.set(result.toWageTypes);
        });

        this.modal().show();
    }

    save(): void {
        this.saving.set(true);
        this._service
            .copy(this.input())
            .pipe(finalize(() => this.saving.set(false)))
            .subscribe((result) => {
                this.notify.info(this.l('WageAccountAssignmentsCopied', result.createdCount));
                this.close();
                this.modalSave.emit();
            });
    }

    close(): void {
        this.active.set(false);
        this.modal().hide();
    }

    updateField(field: keyof CopyEmployeeWageAccountsInput, value: any): void {
        const current = this.input();
        (current as any)[field] = value;
        const next = new CopyEmployeeWageAccountsInput();
        Object.assign(next, current);
        this.input.set(next);
    }

    updateToEffectiveDate(value: string): void {
        this.updateField('toEffectiveDate', value ? DateTime.fromISO(value) : undefined);
    }
}
