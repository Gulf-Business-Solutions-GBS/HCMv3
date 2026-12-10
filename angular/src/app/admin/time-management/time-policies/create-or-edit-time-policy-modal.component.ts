import { Component, inject, output, signal, viewChild } from '@angular/core';
import { NgTemplateOutlet } from '@angular/common';
import { AppComponentBase } from '@shared/common/app-component-base';
import {
    CopyTimePolicyInput,
    CreateOrEditTimePolicyDto,
    TimePoliciesServiceProxy,
} from '@shared/service-proxies/service-proxies';
import { ModalDirective } from 'ngx-bootstrap/modal';
import { Observable } from 'rxjs';
import { finalize } from 'rxjs/operators';
import { AppBsModalDirective } from '../../../../shared/common/appBsModal/app-bs-modal.directive';
import { FormsModule } from '@angular/forms';
import { ValidationMessagesComponent } from '../../../../shared/utils/validation-messages.component';
import { ButtonBusyDirective } from '../../../../shared/utils/button-busy.directive';
import { LocalizePipe } from '@shared/common/pipes/localize.pipe';

type TimePolicyField = keyof CreateOrEditTimePolicyDto;

@Component({
    selector: 'createOrEditTimePolicyModal',
    templateUrl: './create-or-edit-time-policy-modal.component.html',
    imports: [
        AppBsModalDirective,
        FormsModule,
        NgTemplateOutlet,
        ValidationMessagesComponent,
        ButtonBusyDirective,
        LocalizePipe,
    ],
})
export class CreateOrEditTimePolicyModalComponent extends AppComponentBase {
    private _timePoliciesService = inject(TimePoliciesServiceProxy);

    readonly modal = viewChild<ModalDirective>('createOrEditModal');
    readonly modalSave = output<void>();

    readonly active = signal<boolean>(false);
    readonly saving = signal<boolean>(false);
    readonly timePolicy = signal<CreateOrEditTimePolicyDto>(new CreateOrEditTimePolicyDto());

    /** Set while the modal is the legacy "Copy Time Policy" popup: only the new names are asked for. */
    readonly copySourceId = signal<number | undefined>(undefined);
    readonly copySourceName = signal<string>('');

    // Row layouts of the legacy TimePolicy_DetailView: [tick box, its limit, extra field in the third column].
    readonly dutyPolicyRows: [TimePolicyField, TimePolicyField, TimePolicyField?][] = [
        ['shouldSignIn', 'clockInLimit'],
        ['shouldSignOut', 'clockOutLimit'],
        ['calcLateInAfterTolerance', 'lateInTolerance', 'monthlyLateInTolerance'],
        ['calcEarlyOutAfterTolerance', 'earlyOutTolerance', 'monthlyEarlyOutTolerance'],
    ];

    readonly notificationRows: [TimePolicyField, TimePolicyField][] = [
        ['isMissedPunchInNotiEnabled', 'missedPunchInNotiTimeLimit'],
        ['isLatePunchInNotiEnabled', 'latePunchInNotiTimeLimit'],
        ['isMissedPunchOutNotiEnabled', 'missedPunchOutNotiTimeLimit'],
        ['isEarlyPunchOutNotiEnabled', 'earlyPunchOutNotiTimeLimit'],
    ];

    readonly breakshiftPolicyRows: [TimePolicyField, TimePolicyField][] = [
        ['shouldBreakSignIn', 'breakInLimit'],
        ['shouldBreakSignOut', 'breakOutLimit'],
        ['calcBreakLateInAfterTolerance', 'breakLateInTolerance'],
        ['calcBreakEarlyOutAfterTolerance', 'breakEarlyOutTolerance'],
    ];

    show(timePolicyId?: number): void {
        this.copySourceId.set(undefined);
        this.active.set(true);

        if (!timePolicyId) {
            this.timePolicy.set(new CreateOrEditTimePolicyDto());
            this.modal().show();
        } else {
            this._timePoliciesService.getTimePolicyForEdit(timePolicyId).subscribe((result) => {
                this.timePolicy.set(result.timePolicy);
                this.modal().show();
            });
        }
    }

    showCopy(sourceId: number, sourceName: string): void {
        this.copySourceId.set(sourceId);
        this.copySourceName.set(sourceName);
        this.timePolicy.set(new CreateOrEditTimePolicyDto());
        this.active.set(true);
        this.modal().show();
    }

    onShown(): void {
        document.getElementById('TimePolicy_NameEn')?.focus();
    }

    /** Localization key of a field: its name with the first letter capitalised. */
    label(field: string): string {
        return field.charAt(0).toUpperCase() + field.slice(1);
    }

    /** Legacy NameEn setter: an empty Name Ar takes the Name En. */
    fillNameArFromNameEn(): void {
        const current = this.timePolicy();
        if (current.nameEn && !current.nameAr) {
            this.updateField('nameAr', current.nameEn);
        }
    }

    save(): void {
        const current = this.timePolicy();
        const request: Observable<void> = this.copySourceId()
            ? this._timePoliciesService.copy(
                  new CopyTimePolicyInput({
                      timePolicyId: this.copySourceId(),
                      nameEn: current.nameEn,
                      nameAr: current.nameAr,
                  })
              )
            : this._timePoliciesService.createOrEdit(current);

        this.saving.set(true);
        request.pipe(finalize(() => this.saving.set(false))).subscribe(() => {
            this.notify.info(this.l('SavedSuccessfully'));
            this.close();
            this.modalSave.emit();
        });
    }

    close(): void {
        this.active.set(false);
        this.modal().hide();
    }

    updateField(field: TimePolicyField, value: any): void {
        const current = this.timePolicy();
        (current as any)[field] = value;
        const next = new CreateOrEditTimePolicyDto();
        Object.assign(next, current);
        this.timePolicy.set(next);
    }
}
