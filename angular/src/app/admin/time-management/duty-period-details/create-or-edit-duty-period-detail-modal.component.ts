import { Component, inject, output, signal, viewChild } from '@angular/core';
import { AppComponentBase } from '@shared/common/app-component-base';
import {
    CreateOrEditDutyPeriodDetailDto,
    DutiesServiceProxy,
    DutyDto,
    DutyPeriodDetailsServiceProxy,
    DutyPeriodDto,
    DutyPeriodsServiceProxy,
    GetAllDutiesInput,
    GetAllDutyPeriodsInput,
} from '@shared/service-proxies/service-proxies';
import { ModalDirective } from 'ngx-bootstrap/modal';
import { finalize } from 'rxjs/operators';
import { AppBsModalDirective } from '../../../../shared/common/appBsModal/app-bs-modal.directive';
import { FormsModule } from '@angular/forms';
import { ValidationMessagesComponent } from '../../../../shared/utils/validation-messages.component';
import { ButtonBusyDirective } from '../../../../shared/utils/button-busy.directive';
import { LocalizePipe } from '@shared/common/pipes/localize.pipe';

@Component({
    selector: 'createOrEditDutyPeriodDetailModal',
    templateUrl: './create-or-edit-duty-period-detail-modal.component.html',
    imports: [AppBsModalDirective, FormsModule, ValidationMessagesComponent, ButtonBusyDirective, LocalizePipe],
})
export class CreateOrEditDutyPeriodDetailModalComponent extends AppComponentBase {
    private _dutyPeriodDetailsService = inject(DutyPeriodDetailsServiceProxy);
    private _dutyPeriodsService = inject(DutyPeriodsServiceProxy);
    private _dutiesService = inject(DutiesServiceProxy);

    readonly modal = viewChild<ModalDirective>('createOrEditModal');
    readonly modalSave = output<void>();

    readonly active = signal<boolean>(false);
    readonly saving = signal<boolean>(false);
    readonly dutyPeriodDetail = signal<CreateOrEditDutyPeriodDetailDto>(new CreateOrEditDutyPeriodDetailDto());
    readonly dutyPeriods = signal<DutyPeriodDto[]>([]);
    readonly duties = signal<DutyDto[]>([]);

    /** Opened from a duty period's own form: the duty period is that one and is not asked for. */
    readonly fixedDutyPeriod = signal<boolean>(false);

    /**
     * @param dutyPeriodId fixed duty period (the week grid on the Duty Period form); undefined to choose one.
     * @param defaultWeek Week of a new row.
     */
    show(dutyPeriodDetailId?: number, dutyPeriodId?: number, defaultWeek?: number): void {
        this.fixedDutyPeriod.set(!!dutyPeriodId);
        this.active.set(true);

        if (!dutyPeriodId) {
            this._dutyPeriodsService
                .getAll(
                    new GetAllDutyPeriodsInput({
                        maxResultCount: 1000,
                        skipCount: 0,
                        sorting: undefined,
                        filter: undefined,
                    })
                )
                .subscribe((result) => {
                    this.dutyPeriods.set(result.items);
                });
        }

        if (!dutyPeriodDetailId) {
            const detail = new CreateOrEditDutyPeriodDetailDto();
            detail.dutyPeriodId = dutyPeriodId;
            detail.week = defaultWeek;
            this.dutyPeriodDetail.set(detail);
            this.loadDuties([]);
            this.modal().show();
        } else {
            this._dutyPeriodDetailsService.getDutyPeriodDetailForEdit(dutyPeriodDetailId).subscribe((result) => {
                const detail = result.dutyPeriodDetail;
                this.dutyPeriodDetail.set(detail);
                this.loadDuties([
                    detail.day1DutyId,
                    detail.day2DutyId,
                    detail.day3DutyId,
                    detail.day4DutyId,
                    detail.day5DutyId,
                    detail.day6DutyId,
                    detail.day7DutyId,
                ]);
                this.modal().show();
            });
        }
    }

    // Only active duties are offered; the ones already on the record stay listed even if made inactive since.
    private loadDuties(currentDutyIds: (number | undefined)[]): void {
        this._dutiesService
            .getAll(
                new GetAllDutiesInput({
                    maxResultCount: 1000,
                    skipCount: 0,
                    sorting: undefined,
                    filter: undefined,
                    isActive: true,
                    includeIds: currentDutyIds.filter((dutyId): dutyId is number => !!dutyId),
                })
            )
            .subscribe((result) => {
                this.duties.set(result.items);
            });
    }

    onShown(): void {
        document
            .getElementById(this.fixedDutyPeriod() ? 'DutyPeriodDetail_Week' : 'DutyPeriodDetail_DutyPeriodId')
            ?.focus();
    }

    save(): void {
        this.saving.set(true);
        this._dutyPeriodDetailsService
            .createOrEdit(this.dutyPeriodDetail())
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

    updateField(field: keyof CreateOrEditDutyPeriodDetailDto, value: any): void {
        const current = this.dutyPeriodDetail();
        (current as any)[field] = value;
        const next = new CreateOrEditDutyPeriodDetailDto();
        Object.assign(next, current);
        this.dutyPeriodDetail.set(next);
    }
}
