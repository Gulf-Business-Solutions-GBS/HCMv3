import { Component, inject, output, signal, viewChild } from '@angular/core';
import { AppComponentBase } from '@shared/common/app-component-base';
import {
    CreateOrEditHolidayDto,
    GetAllHolidayCalendarsInput,
    GetAllHolidayPeriodsInput,
    GetAllHolidaysInput,
    GetAllOvertimeTypesInput,
    HolidayCalendarDto,
    HolidayCalendarsServiceProxy,
    HolidayPeriodDto,
    HolidayPeriodsServiceProxy,
    HolidaysServiceProxy,
    OvertimeTypeDto,
    OvertimeTypesServiceProxy,
} from '@shared/service-proxies/service-proxies';
import { ModalDirective } from 'ngx-bootstrap/modal';
import { finalize } from 'rxjs/operators';
import { AppBsModalDirective } from '../../../../shared/common/appBsModal/app-bs-modal.directive';
import { FormsModule } from '@angular/forms';
import { ValidationMessagesComponent } from '../../../../shared/utils/validation-messages.component';
import { ButtonBusyDirective } from '../../../../shared/utils/button-busy.directive';
import { BusyIfDirective } from '../../../../shared/utils/busy-if.directive';
import { LocalizePipe } from '@shared/common/pipes/localize.pipe';
import { PermissionPipe } from '@shared/common/pipes/permission.pipe';
import { LuxonFormatPipe } from '../../../../shared/utils/luxon-format.pipe';
import { CreateOrEditHolidayPeriodModalComponent } from '../holiday-periods/create-or-edit-holiday-period-modal.component';

/**
 * The Holiday detail form, as in legacy: the holiday's own fields on top and its dates ("Holiday Date" rows)
 * in a grid below. Dates are saved as they are entered, each through its own dialog.
 */
@Component({
    selector: 'createOrEditHolidayModal',
    templateUrl: './create-or-edit-holiday-modal.component.html',
    imports: [
        AppBsModalDirective,
        FormsModule,
        ValidationMessagesComponent,
        ButtonBusyDirective,
        BusyIfDirective,
        LocalizePipe,
        PermissionPipe,
        LuxonFormatPipe,
        CreateOrEditHolidayPeriodModalComponent,
    ],
})
export class CreateOrEditHolidayModalComponent extends AppComponentBase {
    private _holidaysService = inject(HolidaysServiceProxy);
    private _holidayCalendarsService = inject(HolidayCalendarsServiceProxy);
    private _overtimeTypesService = inject(OvertimeTypesServiceProxy);
    private _holidayPeriodsService = inject(HolidayPeriodsServiceProxy);

    readonly modal = viewChild<ModalDirective>('createOrEditModal');
    readonly holidayPeriodModal = viewChild<CreateOrEditHolidayPeriodModalComponent>('holidayPeriodModal');
    readonly modalSave = output<void>();

    readonly active = signal<boolean>(false);
    readonly saving = signal<boolean>(false);
    readonly holiday = signal<CreateOrEditHolidayDto>(new CreateOrEditHolidayDto());
    readonly holidayCalendars = signal<HolidayCalendarDto[]>([]);
    readonly overtimeTypes = signal<OvertimeTypeDto[]>([]);

    readonly holidayPeriods = signal<HolidayPeriodDto[]>([]);
    readonly holidayPeriodsLoading = signal<boolean>(false);

    /** Opened from the Holiday Calendar form: the calendar is the one being edited and cannot be changed. */
    readonly calendarLocked = signal<boolean>(false);

    show(holidayId?: number, presetHolidayCalendarId?: number): void {
        this.active.set(true);
        this.calendarLocked.set(!!presetHolidayCalendarId);
        this.holidayPeriods.set([]);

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

        if (!holidayId) {
            const holiday = new CreateOrEditHolidayDto();
            holiday.holidayCalendarId = presetHolidayCalendarId;
            this.holiday.set(holiday);
            this.modal().show();
        } else {
            this._holidaysService.getHolidayForEdit(holidayId).subscribe((result) => {
                this.holiday.set(result.holiday);
                this.loadHolidayPeriods();
                this.modal().show();
            });
        }
    }

    onShown(): void {
        document.getElementById('Holiday_NameEn')?.focus();
    }

    save(): void {
        const isNew = !this.holiday().id;
        const nameEn = this.holiday().nameEn;
        const holidayCalendarId = this.holiday().holidayCalendarId;

        this.saving.set(true);
        this._holidaysService
            .createOrEdit(this.holiday())
            .pipe(finalize(() => this.saving.set(false)))
            .subscribe(() => {
                this.notify.info(this.l('SavedSuccessfully'));
                this.modalSave.emit();

                if (isNew) {
                    // Legacy keeps the form open after the first save so the dates can be added straight away.
                    this.reopenSavedHoliday(nameEn, holidayCalendarId);
                } else {
                    this.close();
                }
            });
    }

    close(): void {
        this.active.set(false);
        this.modal().hide();
    }

    /** Legacy: a blank Arabic name takes the English name once the English name is entered. */
    copyNameEnToNameAr(): void {
        const current = this.holiday();
        if (current.nameEn && !current.nameAr) {
            this.updateField('nameAr', current.nameEn);
        }
    }

    updateField(field: keyof CreateOrEditHolidayDto, value: any): void {
        const current = this.holiday();
        (current as any)[field] = value;
        const next = new CreateOrEditHolidayDto();
        Object.assign(next, current);
        this.holiday.set(next);
    }

    // ---- Holiday dates ------------------------------------------------------------------------------------

    loadHolidayPeriods(): void {
        const holidayId = this.holiday().id;
        if (!holidayId) {
            this.holidayPeriods.set([]);
            return;
        }

        this.holidayPeriodsLoading.set(true);
        this._holidayPeriodsService
            .getAll(
                new GetAllHolidayPeriodsInput({
                    holidayId,
                    sorting: 'HolidayDate ASC',
                    maxResultCount: 1000,
                    skipCount: 0,
                })
            )
            .pipe(finalize(() => this.holidayPeriodsLoading.set(false)))
            .subscribe((result) => {
                this.holidayPeriods.set(result.items);
            });
    }

    addHolidayPeriod(): void {
        this.holidayPeriodModal().show(undefined, this.holiday().id);
    }

    editHolidayPeriod(holidayPeriod: HolidayPeriodDto): void {
        this.holidayPeriodModal().show(holidayPeriod.id, this.holiday().id);
    }

    deleteHolidayPeriod(holidayPeriod: HolidayPeriodDto): void {
        this.message.confirm(this.l('HolidayPeriodDeleteWarningMessage'), this.l('AreYouSure'), (isConfirmed) => {
            if (isConfirmed) {
                this._holidayPeriodsService.delete(holidayPeriod.id).subscribe(() => {
                    this.notify.success(this.l('SuccessfullyDeleted'));
                    this.loadHolidayPeriods();
                });
            }
        });
    }

    /**
     * Saving returns nothing, so the new holiday is found again by its English name, which the server keeps
     * unique. If it cannot be found the dialog simply closes, as it did before the dates were nested here.
     */
    private reopenSavedHoliday(nameEn: string, holidayCalendarId: number): void {
        this._holidaysService
            .getAll(
                new GetAllHolidaysInput({
                    filter: nameEn,
                    holidayCalendarId,
                    sorting: undefined,
                    maxResultCount: 1000,
                    skipCount: 0,
                })
            )
            .subscribe((result) => {
                const saved = result.items.find((h) => h.nameEn === nameEn);
                if (!saved) {
                    this.close();
                    return;
                }

                const holiday = new CreateOrEditHolidayDto();
                holiday.id = saved.id;
                holiday.code = saved.code;
                holiday.nameEn = saved.nameEn;
                holiday.nameAr = saved.nameAr;
                holiday.holidayCalendarId = saved.holidayCalendarId;
                holiday.overtimeTypeId = saved.overtimeTypeId;
                this.holiday.set(holiday);
                this.loadHolidayPeriods();
            });
    }
}
