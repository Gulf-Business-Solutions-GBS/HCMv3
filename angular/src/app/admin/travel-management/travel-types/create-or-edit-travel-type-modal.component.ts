import { Component, inject, output, signal, viewChild } from '@angular/core';
import { AppComponentBase } from '@shared/common/app-component-base';
import {
    CreateOrEditTravelTypeDto,
    TravelTypeWageTypeLookupDto,
    TravelTypesServiceProxy,
} from '@shared/service-proxies/service-proxies';
import { ModalDirective } from 'ngx-bootstrap/modal';
import { finalize } from 'rxjs/operators';
import { AppBsModalDirective } from '@shared/common/appBsModal/app-bs-modal.directive';
import { FormsModule } from '@angular/forms';
import { ValidationMessagesComponent } from '@shared/utils/validation-messages.component';
import { ButtonBusyDirective } from '@shared/utils/button-busy.directive';
import { LocalizePipe } from '@shared/common/pipes/localize.pipe';

@Component({
    selector: 'createOrEditTravelTypeModal',
    templateUrl: './create-or-edit-travel-type-modal.component.html',
    imports: [AppBsModalDirective, FormsModule, ValidationMessagesComponent, ButtonBusyDirective, LocalizePipe],
})
export class CreateOrEditTravelTypeModalComponent extends AppComponentBase {
    private _service = inject(TravelTypesServiceProxy);

    readonly modal = viewChild<ModalDirective>('createOrEditModal');
    readonly modalSave = output<void>();

    readonly active = signal<boolean>(false);
    readonly saving = signal<boolean>(false);
    readonly record = signal<CreateOrEditTravelTypeDto>(new CreateOrEditTravelTypeDto());
    readonly wageTypes = signal<TravelTypeWageTypeLookupDto[]>([]);

    show(id?: number): void {
        this.active.set(true);

        // Legacy TravelType.TravelTypeWageType: active earning wage types that are not part of basic,
        // calculated or arrear pay and are not already used by an overtime, absence, ticket or loan type.
        this._service.getWageTypesForLookup(id).subscribe((result) => this.wageTypes.set(result.items));

        if (!id) {
            this.record.set(new CreateOrEditTravelTypeDto());
            this.modal().show();
        } else {
            this._service.getTravelTypeForEdit(id).subscribe((result) => {
                this.record.set(result.travelType);
                this.modal().show();
            });
        }
    }

    /** Legacy TravelType.NameEn setter: leaving Name (En) fills an empty Name (Ar) with the same text. */
    onNameEnLeft(): void {
        const record = this.record();
        if (!record.nameAr && record.nameEn) {
            this.updateField('nameAr', record.nameEn);
        }
    }

    onShown(): void {
        document.getElementById('TravelType_NameEn')?.focus();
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

    updateField(field: keyof CreateOrEditTravelTypeDto, value: any): void {
        const current = this.record();
        (current as any)[field] = value;
        const next = new CreateOrEditTravelTypeDto();
        Object.assign(next, current);
        this.record.set(next);
    }
}
