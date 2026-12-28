import { Component, inject, output, signal, viewChild } from '@angular/core';
import { AppComponentBase } from '@shared/common/app-component-base';
import {
    BuildingContractsServiceProxy,
    BuildingDto,
    BuildingsServiceProxy,
    CreateOrEditBuildingContractDto,
    GetAllBuildingsInput,
} from '@shared/service-proxies/service-proxies';
import { ModalDirective } from 'ngx-bootstrap/modal';
import { finalize } from 'rxjs/operators';
import { AppBsModalDirective } from '@shared/common/appBsModal/app-bs-modal.directive';
import { FormsModule } from '@angular/forms';
import { ValidationMessagesComponent } from '@shared/utils/validation-messages.component';
import { ButtonBusyDirective } from '@shared/utils/button-busy.directive';
import { LocalizePipe } from '@shared/common/pipes/localize.pipe';
import { DateTime } from 'luxon';
import { attachEffectiveDatedPrefill } from '@app/shared/common/effective-dated/attach-effective-dated-prefill';
import { DateInputDirective } from '@shared/common/dates/date-input.directive';
import { resolveTenantDateFormat } from '@shared/utils/tenant-date-format';

@Component({
    selector: 'createOrEditBuildingContractModal',
    templateUrl: './create-or-edit-building-contract-modal.component.html',
    imports: [
        DateInputDirective,
        AppBsModalDirective,
        FormsModule,
        ValidationMessagesComponent,
        ButtonBusyDirective,
        LocalizePipe,
    ],
})
export class CreateOrEditBuildingContractModalComponent extends AppComponentBase {
    private _service = inject(BuildingContractsServiceProxy);
    private _buildingsService = inject(BuildingsServiceProxy);

    readonly modal = viewChild<ModalDirective>('createOrEditModal');
    readonly modalSave = output<void>();

    readonly active = signal<boolean>(false);
    readonly saving = signal<boolean>(false);
    readonly record = signal<CreateOrEditBuildingContractDto>(new CreateOrEditBuildingContractDto());

    /** Adding, not editing: only a new record is filled in from the one in force on the date typed. */
    readonly isNew = signal<boolean>(false);

    constructor() {
        super();

        attachEffectiveDatedPrefill({
            recordType: 'BuildingContract',
            record: this.record,
            isNew: this.isNew,
            keys: () => ({ BuildingId: this.record().buildingId }),
            onPrefilled: (sourceDate) => this.notify.info(this.l('PrefilledFrom', sourceDate.toFormat(resolveTenantDateFormat('date')))),
        });
    }
    readonly buildings = signal<BuildingDto[]>([]);

    show(id?: number): void {
        this.isNew.set(!id);
        this.active.set(true);

        this._buildingsService
            .getAll(
                new GetAllBuildingsInput({
                    maxResultCount: 1000,
                    skipCount: 0,
                    sorting: undefined,
                    filter: undefined,
                    locationId: undefined,
                })
            )
            .subscribe((result) => this.buildings.set(result.items));

        if (!id) {
            // Legacy parity: a new contract starts and ends today.
            const record = new CreateOrEditBuildingContractDto();
            record.startDate = DateTime.fromISO(DateTime.now().toISODate());
            record.endDate = record.startDate;
            this.record.set(record);
            this.modal().show();
        } else {
            this._service.getBuildingContractForEdit(id).subscribe((result) => {
                this.record.set(result.buildingContract);
                this.modal().show();
            });
        }
    }

    onShown(): void {
        document.getElementById('BuildingContract_BuildingId')?.focus();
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

    updateField(field: keyof CreateOrEditBuildingContractDto, value: any): void {
        const current = this.record();
        (current as any)[field] = value;
        const next = new CreateOrEditBuildingContractDto();
        Object.assign(next, current);
        this.record.set(next);
    }

    updateDateField(field: keyof CreateOrEditBuildingContractDto, value: string): void {
        const current = this.record();
        (current as any)[field] = value ? DateTime.fromISO(value) : (undefined as any);
        const next = new CreateOrEditBuildingContractDto();
        Object.assign(next, current);
        this.record.set(next);
    }
}
