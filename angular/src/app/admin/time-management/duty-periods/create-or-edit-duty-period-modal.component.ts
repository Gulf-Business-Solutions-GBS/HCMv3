import { Component, inject, input, output, signal, viewChild } from '@angular/core';
import { AppComponentBase } from '@shared/common/app-component-base';
import {
    CopyDutyPeriodInput,
    CreateOrEditDutyPeriodDto,
    DutiesServiceProxy,
    DutyDto,
    DutyPeriodsServiceProxy,
    GetAllDutiesInput,
    GetAllDutyPeriodsInput,
    GetAllHolidayCalendarsInput,
    HolidayCalendarDto,
    HolidayCalendarsServiceProxy,
} from '@shared/service-proxies/service-proxies';
import { ModalDirective } from 'ngx-bootstrap/modal';
import { Observable } from 'rxjs';
import { finalize, switchMap } from 'rxjs/operators';
import { AppBsModalDirective } from '../../../../shared/common/appBsModal/app-bs-modal.directive';
import { FormsModule, NgForm } from '@angular/forms';
import { ValidationMessagesComponent } from '../../../../shared/utils/validation-messages.component';
import { ButtonBusyDirective } from '../../../../shared/utils/button-busy.directive';
import { LocalizePipe } from '@shared/common/pipes/localize.pipe';
import { DateTime } from 'luxon';
import { DateInputDirective } from '@shared/common/dates/date-input.directive';
import { DutyPeriodDetailsGridComponent } from './duty-period-details-grid.component';

@Component({
    selector: 'createOrEditDutyPeriodModal',
    templateUrl: './create-or-edit-duty-period-modal.component.html',
    imports: [
        DateInputDirective,
        AppBsModalDirective,
        FormsModule,
        ValidationMessagesComponent,
        ButtonBusyDirective,
        LocalizePipe,
        DutyPeriodDetailsGridComponent,
    ],
})
export class CreateOrEditDutyPeriodModalComponent extends AppComponentBase {
    private _dutyPeriodsService = inject(DutyPeriodsServiceProxy);
    private _holidayCalendarsService = inject(HolidayCalendarsServiceProxy);
    private _dutiesService = inject(DutiesServiceProxy);

    /** ManageTimeSettings.EnableRosterDuty: on, the week rows are used; off, the seven weekday duties. */
    readonly enableRosterDuty = input<boolean>(false);

    readonly modal = viewChild<ModalDirective>('createOrEditModal');
    readonly dutyPeriodForm = viewChild<NgForm>('dutyPeriodForm');
    readonly modalSave = output<void>();

    /** Set once a new duty period was saved from its week grid, so the list behind refreshes even on Cancel. */
    private savedFromDetails = false;

    /** Set while the modal is the legacy "Copy Duty Period" popup: only the new names are asked for. */
    readonly copySourceId = signal<number | undefined>(undefined);
    readonly copySourceName = signal<string>('');

    readonly active = signal<boolean>(false);
    readonly saving = signal<boolean>(false);
    readonly dutyPeriod = signal<CreateOrEditDutyPeriodDto>(new CreateOrEditDutyPeriodDto());
    readonly holidayCalendars = signal<HolidayCalendarDto[]>([]);
    readonly duties = signal<DutyDto[]>([]);

    show(dutyPeriodId?: number): void {
        this.copySourceId.set(undefined);
        this.savedFromDetails = false;
        this.active.set(true);

        this._holidayCalendarsService
            .getAll(
                new GetAllHolidayCalendarsInput({
                    maxResultCount: 1000,
                    skipCount: 0,
                    sorting: undefined,
                    filter: undefined,
                })
            )
            .subscribe((result) => {
                this.holidayCalendars.set(result.items);
            });

        if (!dutyPeriodId) {
            this.dutyPeriod.set(new CreateOrEditDutyPeriodDto());
            this.loadDuties([]);
            this.modal().show();
        } else {
            this._dutyPeriodsService.getDutyPeriodForEdit(dutyPeriodId).subscribe((result) => {
                const period = result.dutyPeriod;
                this.dutyPeriod.set(period);
                this.loadDuties([
                    period.sundayDutyId,
                    period.mondayDutyId,
                    period.tuesdayDutyId,
                    period.wednesdayDutyId,
                    period.thursdayDutyId,
                    period.fridayDutyId,
                    period.saturdayDutyId,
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

    showCopy(sourceId: number, sourceName: string): void {
        this.copySourceId.set(sourceId);
        this.copySourceName.set(sourceName);
        this.savedFromDetails = false;
        this.dutyPeriod.set(new CreateOrEditDutyPeriodDto());
        this.active.set(true);
        this.modal().show();
    }

    onShown(): void {
        document.getElementById('DutyPeriod_NameEn')?.focus();
    }

    /** Legacy NameEn setter: an empty Name Ar takes the Name En. */
    fillNameArFromNameEn(): void {
        const current = this.dutyPeriod();
        if (current.nameEn && !current.nameAr) {
            this.updateField('nameAr', current.nameEn);
        }
    }

    save(): void {
        const form = this.dutyPeriodForm();
        if (form && !form.valid) {
            return;
        }

        const current = this.dutyPeriod();
        const request: Observable<void> = this.copySourceId()
            ? this._dutyPeriodsService.copy(
                  new CopyDutyPeriodInput({
                      dutyPeriodId: this.copySourceId(),
                      nameEn: current.nameEn,
                      nameAr: current.nameAr,
                  })
              )
            : this._dutyPeriodsService.createOrEdit(current);

        this.saving.set(true);
        request.pipe(finalize(() => this.saving.set(false))).subscribe(() => {
            this.notify.info(this.l('SavedSuccessfully'));
            this.savedFromDetails = false;
            this.close();
            this.modalSave.emit();
        });
    }

    /**
     * Saves a new duty period so a week row can be added under it, and keeps the dialog open on the saved record.
     * Undefined when the form is incomplete (it says so) or the save fails (the server's message is shown).
     *
     * CreateOrEdit gives no id back, so the saved record is read back by its name, which the server keeps unique.
     */
    readonly saveForDetails = (): Promise<number | undefined> => {
        const form = this.dutyPeriodForm();
        if (form && !form.valid) {
            form.control.markAllAsTouched();
            this.notify.warn(this.l('InvalidFormMessage'));
            return Promise.resolve(undefined);
        }

        const nameEn = (this.dutyPeriod().nameEn ?? '').trim();

        this.saving.set(true);
        return new Promise((resolve) => {
            this._dutyPeriodsService
                .createOrEdit(this.dutyPeriod())
                .pipe(
                    switchMap(() =>
                        this._dutyPeriodsService.getAll(
                            new GetAllDutyPeriodsInput({
                                filter: nameEn,
                                sorting: 'id DESC',
                                maxResultCount: 1000,
                                skipCount: 0,
                            })
                        )
                    ),
                    finalize(() => this.saving.set(false))
                )
                .subscribe({
                    next: (result) => {
                        this.notify.info(this.l('SavedSuccessfully'));
                        const saved = result.items.find(
                            (item) => (item.nameEn ?? '').trim().toLowerCase() === nameEn.toLowerCase()
                        );
                        if (!saved) {
                            // Saved, but not found again: close on the refreshed list rather than save it twice.
                            this.close();
                            this.modalSave.emit();
                            resolve(undefined);
                            return;
                        }

                        this.updateField('code', saved.code);
                        this.updateField('id', saved.id);
                        this.savedFromDetails = true;
                        resolve(saved.id);
                    },
                    error: () => resolve(undefined),
                });
        });
    };

    close(): void {
        this.active.set(false);
        this.modal().hide();

        // A duty period saved from its week grid is already stored even if the dialog is then cancelled.
        if (this.savedFromDetails) {
            this.savedFromDetails = false;
            this.modalSave.emit();
        }
    }

    updateField(field: keyof CreateOrEditDutyPeriodDto, value: any): void {
        const current = this.dutyPeriod();
        (current as any)[field] = value;
        const next = new CreateOrEditDutyPeriodDto();
        Object.assign(next, current);
        this.dutyPeriod.set(next);
    }

    updateDateField(field: keyof CreateOrEditDutyPeriodDto, value: string): void {
        const current = this.dutyPeriod();
        (current as any)[field] = value ? DateTime.fromISO(value) : (undefined as any);
        const next = new CreateOrEditDutyPeriodDto();
        Object.assign(next, current);
        this.dutyPeriod.set(next);
    }
}
