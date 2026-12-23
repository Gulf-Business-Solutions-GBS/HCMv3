import { Component, inject, output, signal, viewChild } from '@angular/core';
import { AppComponentBase } from '@shared/common/app-component-base';
import { CreateOrEditEmailTemplateDto, EmailTemplatesServiceProxy } from '@shared/service-proxies/service-proxies';
import { ModalDirective } from 'ngx-bootstrap/modal';
import { finalize } from 'rxjs/operators';
import { AppBsModalDirective } from '@shared/common/appBsModal/app-bs-modal.directive';
import { FormsModule } from '@angular/forms';
import { ValidationMessagesComponent } from '@shared/utils/validation-messages.component';
import { ButtonBusyDirective } from '@shared/utils/button-busy.directive';
import { LocalizePipe } from '@shared/common/pipes/localize.pipe';
import { NameArFromNameEnDirective } from '@shared/utils/name-ar-from-name-en.directive';

@Component({
    selector: 'createOrEditEmailTemplateModal',
    templateUrl: './create-or-edit-email-template-modal.component.html',
    imports: [
        NameArFromNameEnDirective,
        AppBsModalDirective,
        FormsModule,
        ValidationMessagesComponent,
        ButtonBusyDirective,
        LocalizePipe,
    ],
})
export class CreateOrEditEmailTemplateModalComponent extends AppComponentBase {
    private _service = inject(EmailTemplatesServiceProxy);

    readonly modal = viewChild<ModalDirective>('createOrEditModal');
    readonly modalSave = output<void>();

    readonly active = signal<boolean>(false);
    readonly saving = signal<boolean>(false);
    readonly record = signal<CreateOrEditEmailTemplateDto>(new CreateOrEditEmailTemplateDto());

    show(id?: number): void {
        this.active.set(true);

        if (!id) {
            this.record.set(new CreateOrEditEmailTemplateDto());
            this.modal().show();
        } else {
            this._service.getEmailTemplateForEdit(id).subscribe((result) => {
                this.record.set(result.emailTemplate);
                this.modal().show();
            });
        }
    }

    onShown(): void {
        document.getElementById('EmailTemplate_NameEn')?.focus();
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

    updateField(field: keyof CreateOrEditEmailTemplateDto, value: any): void {
        const current = this.record();
        (current as any)[field] = value;
        const next = new CreateOrEditEmailTemplateDto();
        Object.assign(next, current);
        this.record.set(next);
    }
}
