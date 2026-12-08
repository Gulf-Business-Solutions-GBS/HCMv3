import { Component, inject, output, signal, viewChild } from '@angular/core';
import { AppComponentBase } from '@shared/common/app-component-base';
import {
    CopyEmployeeSubGroupInput,
    EmployeeGroupDto,
    EmployeeGroupsServiceProxy,
    EmployeeSubGroupDto,
    EmployeeSubGroupsServiceProxy,
    GetAllEmployeeGroupsInput,
    GetAllEmployeeSubGroupsInput,
} from '@shared/service-proxies/service-proxies';
import { ModalDirective } from 'ngx-bootstrap/modal';
import { finalize } from 'rxjs/operators';
import { AppBsModalDirective } from '@shared/common/appBsModal/app-bs-modal.directive';
import { FormsModule } from '@angular/forms';
import { ValidationMessagesComponent } from '@shared/utils/validation-messages.component';
import { ButtonBusyDirective } from '@shared/utils/button-busy.directive';
import { LocalizePipe } from '@shared/common/pipes/localize.pipe';

type CopyFlag =
    | 'copyLeave'
    | 'copyIndemnity'
    | 'copyAirTicket'
    | 'copyPayment'
    | 'copyFund'
    | 'copyBenefit'
    | 'copyHealthReimburse'
    | 'copyAssetAllowance'
    | 'copyCommission'
    | 'copyLeaveTypes'
    | 'copyBonus'
    | 'copyWageType';

/**
 * Legacy "Copy Grade": pick a Salary Profile and one of its grades, name the new grade, and choose which of
 * the grade's tabs come with it (all by default). The new grade is created in the profile the dialog was
 * opened from.
 */
@Component({
    selector: 'copyEmployeeSubGroupModal',
    templateUrl: './copy-employee-sub-group-modal.component.html',
    imports: [AppBsModalDirective, FormsModule, ValidationMessagesComponent, ButtonBusyDirective, LocalizePipe],
})
export class CopyEmployeeSubGroupModalComponent extends AppComponentBase {
    private _service = inject(EmployeeSubGroupsServiceProxy);
    private _employeeGroupsService = inject(EmployeeGroupsServiceProxy);

    readonly modal = viewChild<ModalDirective>('copyModal');
    /** Emits the new grade's id. */
    readonly modalSave = output<number>();

    readonly active = signal<boolean>(false);
    readonly saving = signal<boolean>(false);
    readonly employeeGroups = signal<EmployeeGroupDto[]>([]);
    readonly sourceGrades = signal<EmployeeSubGroupDto[]>([]);
    readonly sourceEmployeeGroupId = signal<number | undefined>(undefined);
    readonly record = signal<CopyEmployeeSubGroupInput>(new CopyEmployeeSubGroupInput());

    /** In the legacy Grade tab order. */
    readonly flags: { field: CopyFlag; labelKey: string }[] = [
        { field: 'copyLeave', labelKey: 'Leave' },
        { field: 'copyIndemnity', labelKey: 'Indemnity' },
        { field: 'copyAirTicket', labelKey: 'Ticket' },
        { field: 'copyPayment', labelKey: 'Payment' },
        { field: 'copyFund', labelKey: 'Fund' },
        { field: 'copyBenefit', labelKey: 'Benefit' },
        { field: 'copyHealthReimburse', labelKey: 'HealthReimburse' },
        { field: 'copyAssetAllowance', labelKey: 'AssetAllowance' },
        { field: 'copyCommission', labelKey: 'Commission' },
        { field: 'copyLeaveTypes', labelKey: 'LeaveType' },
        { field: 'copyBonus', labelKey: 'Bonus' },
        { field: 'copyWageType', labelKey: 'WageType' },
    ];

    show(targetEmployeeGroupId: number, sourceEmployeeGroupId?: number, sourceEmployeeSubGroupId?: number): void {
        const record = new CopyEmployeeSubGroupInput();
        record.targetEmployeeGroupId = targetEmployeeGroupId;
        record.sourceEmployeeSubGroupId = sourceEmployeeSubGroupId;
        for (const flag of this.flags) {
            record[flag.field] = true;
        }
        this.record.set(record);

        this._employeeGroupsService
            .getAll(new GetAllEmployeeGroupsInput({ maxResultCount: 1000, skipCount: 0, sorting: undefined, filter: undefined }))
            .subscribe((result) => this.employeeGroups.set(result.items));

        this.selectSourceGroup(sourceEmployeeGroupId ?? targetEmployeeGroupId, sourceEmployeeSubGroupId);

        this.active.set(true);
        this.modal().show();
    }

    onShown(): void {
        document.getElementById('CopyGrade_NameEn')?.focus();
    }

    /** Legacy: choosing the profile narrows the grade list and clears the chosen grade. */
    selectSourceGroup(employeeGroupId: number | undefined, keepGradeId?: number): void {
        this.sourceEmployeeGroupId.set(employeeGroupId);
        this.updateField('sourceEmployeeSubGroupId', keepGradeId);
        this.sourceGrades.set([]);

        if (!employeeGroupId) {
            return;
        }

        this._service
            .getAll(
                new GetAllEmployeeSubGroupsInput({
                    employeeGroupId,
                    maxResultCount: 1000,
                    skipCount: 0,
                    sorting: undefined,
                    filter: undefined,
                })
            )
            .subscribe((result) => this.sourceGrades.set(result.items));
    }

    /** Legacy NameEn setter: a blank Arabic name takes the English name once it is typed. */
    mirrorNameAr(): void {
        const current = this.record();
        if (current.nameEn && !current.nameAr) {
            this.updateField('nameAr', current.nameEn);
        }
    }

    setAllFlags(value: boolean): void {
        for (const flag of this.flags) {
            this.updateField(flag.field, value);
        }
    }

    save(): void {
        this.saving.set(true);
        this._service
            .copyGrade(this.record())
            .pipe(finalize(() => this.saving.set(false)))
            .subscribe((result) => {
                this.notify.info(this.l('SavedSuccessfully'));
                this.close();
                this.modalSave.emit(result.id);
            });
    }

    close(): void {
        this.active.set(false);
        this.modal().hide();
    }

    updateField(field: keyof CopyEmployeeSubGroupInput, value: any): void {
        const next = new CopyEmployeeSubGroupInput();
        Object.assign(next, this.record());
        (next as any)[field] = value;
        this.record.set(next);
    }
}
