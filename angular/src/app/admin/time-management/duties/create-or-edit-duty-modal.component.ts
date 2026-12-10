import { Component, inject, output, signal, viewChild } from '@angular/core';
import { AppComponentBase } from '@shared/common/app-component-base';
import {
    BreakShiftDto,
    BreakShiftsServiceProxy,
    CopyDutyInput,
    CreateOrEditDutyDto,
    DutiesServiceProxy,
    GetAllBreakShiftsInput,
    GetAllOvertimeTypesInput,
    OvertimeTypeDto,
    OvertimeTypesServiceProxy,
} from '@shared/service-proxies/service-proxies';
import { ModalDirective } from 'ngx-bootstrap/modal';
import { Observable } from 'rxjs';
import { finalize } from 'rxjs/operators';
import { AppBsModalDirective } from '../../../../shared/common/appBsModal/app-bs-modal.directive';
import { FormsModule } from '@angular/forms';
import { ValidationMessagesComponent } from '../../../../shared/utils/validation-messages.component';
import { ButtonBusyDirective } from '../../../../shared/utils/button-busy.directive';
import { LocalizePipe } from '@shared/common/pipes/localize.pipe';
import { DateTime } from 'luxon';
import { DateInputDirective } from '@shared/common/dates/date-input.directive';

@Component({
    selector: 'createOrEditDutyModal',
    templateUrl: './create-or-edit-duty-modal.component.html',
    imports: [
        DateInputDirective,
        AppBsModalDirective,
        FormsModule,
        ValidationMessagesComponent,
        ButtonBusyDirective,
        LocalizePipe,
    ],
})
export class CreateOrEditDutyModalComponent extends AppComponentBase {
    private _dutiesService = inject(DutiesServiceProxy);
    private _breakShiftsService = inject(BreakShiftsServiceProxy);
    private _overtimeTypesService = inject(OvertimeTypesServiceProxy);

    readonly modal = viewChild<ModalDirective>('createOrEditModal');
    readonly modalSave = output<void>();

    readonly active = signal<boolean>(false);
    readonly saving = signal<boolean>(false);
    readonly duty = signal<CreateOrEditDutyDto>(new CreateOrEditDutyDto());
    readonly breakShifts = signal<BreakShiftDto[]>([]);
    readonly overtimeTypes = signal<OvertimeTypeDto[]>([]);

    /** Set while the modal is the legacy "Copy Duty" popup: only the new names are asked for. */
    readonly copySourceId = signal<number | undefined>(undefined);
    readonly copySourceName = signal<string>('');

    show(dutyId?: number): void {
        this.copySourceId.set(undefined);
        this.active.set(true);

        this._breakShiftsService
            .getAll(
                new GetAllBreakShiftsInput({
                    maxResultCount: 1000,
                    skipCount: 0,
                    sorting: undefined,
                    filter: undefined,
                })
            )
            .subscribe((result) => {
                this.breakShifts.set(result.items);
            });

        this._overtimeTypesService
            .getAll(
                new GetAllOvertimeTypesInput({
                    maxResultCount: 1000,
                    skipCount: 0,
                    sorting: undefined,
                    filter: undefined,
                })
            )
            .subscribe((result) => {
                this.overtimeTypes.set(result.items);
            });

        if (!dutyId) {
            const duty = new CreateOrEditDutyDto();
            // Legacy AfterConstruction: a new duty is active and starts and ends today.
            duty.isActive = true;
            duty.startDate = DateTime.now().startOf('day');
            duty.endDate = DateTime.now().startOf('day');
            this.duty.set(duty);
            this.modal().show();
        } else {
            this._dutiesService.getDutyForEdit(dutyId).subscribe((result) => {
                this.duty.set(result.duty);
                this.modal().show();
            });
        }
    }

    showCopy(sourceId: number, sourceName: string): void {
        this.copySourceId.set(sourceId);
        this.copySourceName.set(sourceName);
        this.duty.set(new CreateOrEditDutyDto());
        this.active.set(true);
        this.modal().show();
    }

    onShown(): void {
        document.getElementById('Duty_NameEn')?.focus();
    }

    /** Legacy NameEn setter: an empty Name Ar takes the Name En. */
    fillNameArFromNameEn(): void {
        const current = this.duty();
        if (current.nameEn && !current.nameAr) {
            this.updateField('nameAr', current.nameEn);
        }
    }

    save(): void {
        const current = this.duty();
        const request: Observable<void> = this.copySourceId()
            ? this._dutiesService.copy(
                  new CopyDutyInput({
                      dutyId: this.copySourceId(),
                      nameEn: current.nameEn,
                      nameAr: current.nameAr,
                  })
              )
            : this._dutiesService.createOrEdit(current);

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

    updateField(field: keyof CreateOrEditDutyDto, value: any): void {
        const current = this.duty();
        (current as any)[field] = value;
        const next = new CreateOrEditDutyDto();
        Object.assign(next, current);
        this.duty.set(next);
    }

    updateDateField(field: keyof CreateOrEditDutyDto, value: string): void {
        const current = this.duty();
        (current as any)[field] = value ? DateTime.fromISO(value) : (undefined as any);
        const next = new CreateOrEditDutyDto();
        Object.assign(next, current);
        this.duty.set(next);
    }
}
