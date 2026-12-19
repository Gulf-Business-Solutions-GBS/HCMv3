import { Component, computed, inject, output, signal, viewChild } from '@angular/core';
import { AppComponentBase } from '@shared/common/app-component-base';
import {
    BuildingsServiceProxy,
    CreateOrEditBuildingContractDto,
    CreateOrEditBuildingDto,
    GetAllLocationsInput,
    LocationDto,
    LocationsServiceProxy,
} from '@shared/service-proxies/service-proxies';
import { ModalDirective } from 'ngx-bootstrap/modal';
import { finalize } from 'rxjs/operators';
import { AppBsModalDirective } from '@shared/common/appBsModal/app-bs-modal.directive';
import { FormsModule } from '@angular/forms';
import { ValidationMessagesComponent } from '@shared/utils/validation-messages.component';
import { ButtonBusyDirective } from '@shared/utils/button-busy.directive';
import { LocalizePipe } from '@shared/common/pipes/localize.pipe';
import { DateTime } from 'luxon';
import { DateInputDirective } from '@shared/common/dates/date-input.directive';

@Component({
    selector: 'createOrEditBuildingModal',
    templateUrl: './create-or-edit-building-modal.component.html',
    imports: [
        DateInputDirective,
        AppBsModalDirective,
        FormsModule,
        ValidationMessagesComponent,
        ButtonBusyDirective,
        LocalizePipe,
    ],
})
export class CreateOrEditBuildingModalComponent extends AppComponentBase {
    private _service = inject(BuildingsServiceProxy);
    private _locationsService = inject(LocationsServiceProxy);

    readonly modal = viewChild<ModalDirective>('createOrEditModal');
    readonly modalSave = output<void>();

    readonly active = signal<boolean>(false);
    readonly saving = signal<boolean>(false);
    readonly record = signal<CreateOrEditBuildingDto>(new CreateOrEditBuildingDto());
    readonly locations = signal<LocationDto[]>([]);

    /** The contracts of this building, edited in the grid and saved with it (legacy Contract list). */
    readonly contracts = computed(() => this.record().contracts ?? []);

    show(id?: number): void {
        this.active.set(true);

        this._locationsService
            .getAll(
                new GetAllLocationsInput({ maxResultCount: 1000, skipCount: 0, sorting: undefined, filter: undefined })
            )
            .subscribe((result) => this.locations.set(result.items));

        if (!id) {
            const record = new CreateOrEditBuildingDto();
            record.contracts = [];
            this.record.set(record);
            this.modal().show();
        } else {
            this._service.getBuildingForEdit(id).subscribe((result) => {
                this.record.set(result.building);
                this.modal().show();
            });
        }
    }

    /** Legacy parity: a new contract row starts and ends today. */
    addContract(): void {
        const today = DateTime.fromISO(DateTime.now().toISODate());
        const row = new CreateOrEditBuildingContractDto();
        row.buildingId = this.record().id ?? 0;
        row.startDate = today;
        row.endDate = today;
        this.updateField('contracts', [...this.contracts(), row]);
    }

    removeContract(index: number): void {
        this.updateField(
            'contracts',
            this.contracts().filter((_, i) => i !== index)
        );
    }

    updateContract(index: number, field: keyof CreateOrEditBuildingContractDto, value: any): void {
        const rows = [...this.contracts()];
        const row = new CreateOrEditBuildingContractDto();
        Object.assign(row, rows[index]);
        (row as any)[field] = value;
        rows[index] = row;
        this.updateField('contracts', rows);
    }

    updateContractDate(index: number, field: 'startDate' | 'endDate', value: string): void {
        this.updateContract(index, field, value ? DateTime.fromISO(value) : undefined);
    }

    onShown(): void {
        document.getElementById('Building_NameEn')?.focus();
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

    /** Legacy parity: leaving the English name fills a blank Arabic name with it. */
    defaultNameAr(): void {
        const record = this.record();
        if (record.nameEn && !record.nameAr) {
            this.updateField('nameAr', record.nameEn);
        }
    }

    updateField(field: keyof CreateOrEditBuildingDto, value: any): void {
        const current = this.record();
        (current as any)[field] = value;
        const next = new CreateOrEditBuildingDto();
        Object.assign(next, current);
        this.record.set(next);
    }
}
