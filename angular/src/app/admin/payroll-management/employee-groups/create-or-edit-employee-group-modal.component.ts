import { Component, inject, output, signal, viewChild } from '@angular/core';
import { AppComponentBase } from '@shared/common/app-component-base';
import {
    CreateOrEditEmployeeGroupDto,
    EmployeeGroupsServiceProxy,
    Unit,
} from '@shared/service-proxies/service-proxies';
import { ModalDirective } from 'ngx-bootstrap/modal';
import { finalize } from 'rxjs/operators';
import { AppBsModalDirective } from '@shared/common/appBsModal/app-bs-modal.directive';
import { FormsModule } from '@angular/forms';
import { ValidationMessagesComponent } from '@shared/utils/validation-messages.component';
import { ButtonBusyDirective } from '@shared/utils/button-busy.directive';
import { LocalizePipe } from '@shared/common/pipes/localize.pipe';

@Component({
    selector: 'createOrEditEmployeeGroupModal',
    templateUrl: './create-or-edit-employee-group-modal.component.html',
    imports: [AppBsModalDirective, FormsModule, ValidationMessagesComponent, ButtonBusyDirective, LocalizePipe],
})
export class CreateOrEditEmployeeGroupModalComponent extends AppComponentBase {
    private _service = inject(EmployeeGroupsServiceProxy);

    readonly modal = viewChild<ModalDirective>('createOrEditModal');
    readonly modalSave = output<void>();

    readonly active = signal<boolean>(false);
    readonly saving = signal<boolean>(false);
    readonly record = signal<CreateOrEditEmployeeGroupDto>(new CreateOrEditEmployeeGroupDto());

    readonly units = [
        { value: Unit.Day, name: 'Day' },
        { value: Unit.Month, name: 'Month' },
    ];

    show(id?: number): void {
        this.active.set(true);

        if (!id) {
            this.record.set(new CreateOrEditEmployeeGroupDto());
            this.modal().show();
        } else {
            this._service.getEmployeeGroupForEdit(id).subscribe((result) => {
                this.record.set(result.employeeGroup);
                this.modal().show();
            });
        }
    }

    onShown(): void {
        document.getElementById('EmployeeGroup_NameEn')?.focus();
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

    /** Legacy NameEn setter: a blank Arabic name takes the English name once it is typed. */
    mirrorNameAr(): void {
        const current = this.record();
        if (current.nameEn && !current.nameAr) {
            this.updateField('nameAr', current.nameEn);
        }
    }

    updateField(field: keyof CreateOrEditEmployeeGroupDto, value: any): void {
        const current = this.record();
        (current as any)[field] = value;
        const next = new CreateOrEditEmployeeGroupDto();
        Object.assign(next, current);
        this.record.set(next);
    }
}
