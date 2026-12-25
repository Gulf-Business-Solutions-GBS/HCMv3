import { Component, inject, output, signal, viewChild } from '@angular/core';
import { AppComponentBase } from '@shared/common/app-component-base';
import {
    ManageSecuritySettingsEditDto,
    ManageSecuritySettingsServiceProxy,
} from '@shared/service-proxies/service-proxies';
import { ModalDirective } from 'ngx-bootstrap/modal';
import { finalize } from 'rxjs/operators';
import { AppBsModalDirective } from '@shared/common/appBsModal/app-bs-modal.directive';
import { FormsModule } from '@angular/forms';
import { ButtonBusyDirective } from '@shared/utils/button-busy.directive';
import { LocalizePipe } from '@shared/common/pipes/localize.pipe';

/** A switch on the screen: its localization key (the legacy property name) and the DTO field behind it. */
interface SwitchField {
    key: string;
    field: keyof ManageSecuritySettingsEditDto;
}

@Component({
    selector: 'createOrEditManageSecuritySettingsModal',
    templateUrl: './create-or-edit-manage-security-settings-modal.component.html',
    imports: [AppBsModalDirective, FormsModule, ButtonBusyDirective, LocalizePipe],
})
export class CreateOrEditManageSecuritySettingsModalComponent extends AppComponentBase {
    private _service = inject(ManageSecuritySettingsServiceProxy);

    readonly modal = viewChild<ModalDirective>('createOrEditModal');
    readonly modalSave = output<void>();

    readonly active = signal<boolean>(false);
    readonly saving = signal<boolean>(false);
    readonly record = signal<ManageSecuritySettingsEditDto>(new ManageSecuritySettingsEditDto());

    /** The nine switches of the legacy detail view, in its order. */
    readonly switches: SwitchField[] = [
        { key: 'EnableRowLevelSecurity', field: 'enableRowLevelSecurity' },
        { key: 'EnableAuditLogInTimeEngine', field: 'enableAuditLogInTimeEngine' },
        { key: 'EnableAuditLogInPayrollEngine', field: 'enableAuditLogInPayrollEngine' },
        { key: 'EnableAuditLogInProjectCostEngine', field: 'enableAuditLogInProjectCostEngine' },
        { key: 'EnableAuditLogInCostEngine', field: 'enableAuditLogInCostEngine' },
        { key: 'EnableAuditLogInGridReport', field: 'enableAuditLogInGridReport' },
        { key: 'EnableAuditLogInPrintReport', field: 'enableAuditLogInPrintReport' },
        { key: 'EnableReportExportPwd', field: 'enableReportExportPwd' },
        { key: 'EnableLicenseCheck', field: 'enableLicenseCheck' },
    ];

    /** Edit only: legacy keeps one settings record per tenant, created on the first read. */
    show(id: number): void {
        this.active.set(true);

        this._service.getSecuritySettingsForEdit(id).subscribe((result) => {
            this.record.set(result);
            this.modal().show();
        });
    }

    onShown(): void {
        document.getElementById('SecuritySettings_EnableRowLevelSecurity')?.focus();
    }

    save(): void {
        this.saving.set(true);
        this._service
            .createOrEditSecuritySettings(this.record())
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

    updateField(field: keyof ManageSecuritySettingsEditDto, value: any): void {
        const current = this.record();
        (current as any)[field] = value;
        const next = new ManageSecuritySettingsEditDto();
        Object.assign(next, current);
        this.record.set(next);
    }
}
