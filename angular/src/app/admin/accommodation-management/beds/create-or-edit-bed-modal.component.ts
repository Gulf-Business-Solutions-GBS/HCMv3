import { Component, inject, output, signal, viewChild } from '@angular/core';
import { AppComponentBase } from '@shared/common/app-component-base';
import {
    BedsServiceProxy,
    CreateOrEditBedDto,
    GetAllRoomsInput,
    RoomDto,
    RoomsServiceProxy,
} from '@shared/service-proxies/service-proxies';
import { ModalDirective } from 'ngx-bootstrap/modal';
import { finalize } from 'rxjs/operators';
import { AppBsModalDirective } from '@shared/common/appBsModal/app-bs-modal.directive';
import { FormsModule } from '@angular/forms';
import { ValidationMessagesComponent } from '@shared/utils/validation-messages.component';
import { ButtonBusyDirective } from '@shared/utils/button-busy.directive';
import { LocalizePipe } from '@shared/common/pipes/localize.pipe';

@Component({
    selector: 'createOrEditBedModal',
    templateUrl: './create-or-edit-bed-modal.component.html',
    imports: [AppBsModalDirective, FormsModule, ValidationMessagesComponent, ButtonBusyDirective, LocalizePipe],
})
export class CreateOrEditBedModalComponent extends AppComponentBase {
    private _service = inject(BedsServiceProxy);
    private _roomsService = inject(RoomsServiceProxy);

    readonly modal = viewChild<ModalDirective>('createOrEditModal');
    readonly modalSave = output<void>();

    readonly active = signal<boolean>(false);
    readonly saving = signal<boolean>(false);
    readonly record = signal<CreateOrEditBedDto>(new CreateOrEditBedDto());
    readonly rooms = signal<RoomDto[]>([]);

    show(id?: number): void {
        this.active.set(true);

        this._roomsService
            .getAll(
                new GetAllRoomsInput({
                    maxResultCount: 1000,
                    skipCount: 0,
                    sorting: undefined,
                    filter: undefined,
                    flatId: undefined,
                })
            )
            .subscribe((result) => this.rooms.set(result.items));

        if (!id) {
            this.record.set(new CreateOrEditBedDto());
            this.modal().show();
        } else {
            this._service.getBedForEdit(id).subscribe((result) => {
                this.record.set(result.bed);
                this.modal().show();
            });
        }
    }

    onShown(): void {
        document.getElementById('Bed_NameEn')?.focus();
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

    updateField(field: keyof CreateOrEditBedDto, value: any): void {
        const current = this.record();
        (current as any)[field] = value;
        const next = new CreateOrEditBedDto();
        Object.assign(next, current);
        this.record.set(next);
    }
}
