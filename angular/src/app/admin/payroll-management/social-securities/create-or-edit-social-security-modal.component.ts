import { Component, inject, output, signal, viewChild } from '@angular/core';
import { AppComponentBase } from '@shared/common/app-component-base';
import {
    CreateOrEditSocialSecurityDto,
    GetAllNationalitiesInput,
    NationalityDto,
    NationalitiesServiceProxy,
    SocialSecuritiesServiceProxy,
} from '@shared/service-proxies/service-proxies';
import { ModalDirective } from 'ngx-bootstrap/modal';
import { finalize } from 'rxjs/operators';
import { AppBsModalDirective } from '../../../../shared/common/appBsModal/app-bs-modal.directive';
import { FormsModule, NgForm } from '@angular/forms';
import { ValidationMessagesComponent } from '../../../../shared/utils/validation-messages.component';
import { ButtonBusyDirective } from '../../../../shared/utils/button-busy.directive';
import { LocalizePipe } from '@shared/common/pipes/localize.pipe';
import { DateTime } from 'luxon';
import { attachEffectiveDatedPrefill } from '@app/shared/common/effective-dated/attach-effective-dated-prefill';
import { DateInputDirective } from '@shared/common/dates/date-input.directive';
import { SocialSecurityTabsComponent } from './social-security-tabs.component';
import { resolveTenantDateFormat } from '@shared/utils/tenant-date-format';

@Component({
    selector: 'createOrEditSocialSecurityModal',
    templateUrl: './create-or-edit-social-security-modal.component.html',
    imports: [
        DateInputDirective,
        AppBsModalDirective,
        FormsModule,
        ValidationMessagesComponent,
        ButtonBusyDirective,
        LocalizePipe,
        SocialSecurityTabsComponent,
    ],
})
export class CreateOrEditSocialSecurityModalComponent extends AppComponentBase {
    private _socialSecuritiesService = inject(SocialSecuritiesServiceProxy);
    private _nationalitiesService = inject(NationalitiesServiceProxy);

    readonly modal = viewChild<ModalDirective>('createOrEditModal');
    readonly socialSecurityForm = viewChild<NgForm>('socialSecurityForm');
    readonly modalSave = output<void>();

    /** Set once a new record was saved from one of its tabs, so the list behind refreshes even on Cancel. */
    private savedFromTabs = false;

    readonly active = signal<boolean>(false);
    readonly saving = signal<boolean>(false);
    readonly socialSecurity = signal<CreateOrEditSocialSecurityDto>(new CreateOrEditSocialSecurityDto());

    /** Adding, not editing: only a new record is filled in from the one in force on the date typed. */
    readonly isNew = signal<boolean>(false);

    constructor() {
        super();

        attachEffectiveDatedPrefill({
            recordType: 'SocialSecurity',
            record: this.socialSecurity,
            isNew: this.isNew,
            keys: () => ({ NationalityId: this.socialSecurity().nationalityId }),
            onPrefilled: (sourceDate) => this.notify.info(this.l('PrefilledFrom', sourceDate.toFormat(resolveTenantDateFormat('date')))),
        });
    }
    readonly nationalities = signal<NationalityDto[]>([]);

    show(socialSecurityId?: number): void {
        this.isNew.set(!socialSecurityId);
        this.active.set(true);
        this.savedFromTabs = false;

        this._nationalitiesService
            .getAll(
                new GetAllNationalitiesInput({
                    maxResultCount: 1000,
                    skipCount: 0,
                    sorting: undefined,
                    filter: undefined,
                })
            )
            .subscribe((result) => this.nationalities.set(result.items));

        if (!socialSecurityId) {
            this.socialSecurity.set(new CreateOrEditSocialSecurityDto());
            this.modal().show();
        } else {
            this._socialSecuritiesService.getSocialSecurityForEdit(socialSecurityId).subscribe((result) => {
                this.socialSecurity.set(result.socialSecurity);
                this.modal().show();
            });
        }
    }

    onShown(): void {
        document.getElementById('SocialSecurity_NationalityId')?.focus();
    }

    save(): void {
        this.saving.set(true);
        this._socialSecuritiesService
            .createOrEdit(this.socialSecurity())
            .pipe(finalize(() => this.saving.set(false)))
            .subscribe(() => {
                this.notify.info(this.l('SavedSuccessfully'));
                this.savedFromTabs = false;
                this.close();
                this.modalSave.emit();
            });
    }

    /**
     * Saves a new record so one of its tabs can add a row under it, and keeps the dialog open on the saved record.
     * Undefined when the form is incomplete (it says so) or the save fails (the server's message is shown).
     */
    readonly saveForTabs = (): Promise<number | undefined> => {
        const form = this.socialSecurityForm();
        if (form && !form.valid) {
            form.control.markAllAsTouched();
            this.notify.warn(this.l('InvalidFormMessage'));
            return Promise.resolve(undefined);
        }

        this.saving.set(true);
        return new Promise((resolve) => {
            this._socialSecuritiesService
                .createOrEdit(this.socialSecurity())
                .pipe(finalize(() => this.saving.set(false)))
                .subscribe({
                    next: (id) => {
                        this.notify.info(this.l('SavedSuccessfully'));
                        // No longer a new record: typing a date must not refill it from the one in force.
                        this.isNew.set(false);
                        this.updateField('id', id);
                        this.savedFromTabs = true;
                        resolve(id);
                    },
                    error: () => resolve(undefined),
                });
        });
    };

    close(): void {
        this.active.set(false);
        this.modal().hide();

        // A record saved from one of its tabs is already stored even if the dialog is then cancelled.
        if (this.savedFromTabs) {
            this.savedFromTabs = false;
            this.modalSave.emit();
        }
    }

    updateField(field: keyof CreateOrEditSocialSecurityDto, value: any): void {
        const current = this.socialSecurity();
        (current as any)[field] = value;
        const next = new CreateOrEditSocialSecurityDto();
        Object.assign(next, current);
        this.socialSecurity.set(next);
    }

    updateDateField(field: keyof CreateOrEditSocialSecurityDto, value: string): void {
        this.updateField(field, value ? DateTime.fromISO(value) : (undefined as any));
    }
}
