import { Component, inject, output, signal, viewChild } from '@angular/core';
import { AppComponentBase } from '@shared/common/app-component-base';
import {
    CreateOrEditHolidayCalendarDto,
    GetAllHolidayCalendarsInput,
    GetAllHolidaysInput,
    HolidayCalendarsServiceProxy,
    HolidayDto,
    HolidaysServiceProxy,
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
import { CreateOrEditHolidayModalComponent } from '../holidays/create-or-edit-holiday-modal.component';

/**
 * The Holiday Calendar form, laid out as legacy's single nested screen: the calendar on top, its holidays in a
 * grid below. Each holiday opens in its own detail form, which holds that holiday's dates, exactly as legacy's
 * nested list views opened a detail view per row.
 */
@Component({
    selector: 'createOrEditHolidayCalendarModal',
    templateUrl: './create-or-edit-holiday-calendar-modal.component.html',
    imports: [
        AppBsModalDirective,
        FormsModule,
        ValidationMessagesComponent,
        ButtonBusyDirective,
        BusyIfDirective,
        LocalizePipe,
        PermissionPipe,
        CreateOrEditHolidayModalComponent,
    ],
})
export class CreateOrEditHolidayCalendarModalComponent extends AppComponentBase {
    private _holidayCalendarsService = inject(HolidayCalendarsServiceProxy);
    private _holidaysService = inject(HolidaysServiceProxy);

    readonly modal = viewChild<ModalDirective>('createOrEditModal');
    readonly holidayModal = viewChild<CreateOrEditHolidayModalComponent>('holidayModal');
    readonly modalSave = output<void>();

    readonly active = signal<boolean>(false);
    readonly saving = signal<boolean>(false);
    readonly holidayCalendar = signal<CreateOrEditHolidayCalendarDto>(new CreateOrEditHolidayCalendarDto());

    readonly holidays = signal<HolidayDto[]>([]);
    readonly holidaysLoading = signal<boolean>(false);

    /** Something below the calendar was changed, so the list behind the dialog needs reloading on close. */
    private changed = false;

    show(holidayCalendarId?: number): void {
        this.active.set(true);
        this.changed = false;
        this.holidays.set([]);

        if (!holidayCalendarId) {
            this.holidayCalendar.set(new CreateOrEditHolidayCalendarDto());
            this.modal().show();
        } else {
            this._holidayCalendarsService.getHolidayCalendarForEdit(holidayCalendarId).subscribe((result) => {
                this.holidayCalendar.set(result.holidayCalendar);
                this.loadHolidays();
                this.modal().show();
            });
        }
    }

    onShown(): void {
        document.getElementById('HolidayCalendar_NameEn')?.focus();
    }

    save(): void {
        const isNew = !this.holidayCalendar().id;
        const nameEn = this.holidayCalendar().nameEn;

        this.saving.set(true);
        this._holidayCalendarsService
            .createOrEdit(this.holidayCalendar())
            .pipe(finalize(() => this.saving.set(false)))
            .subscribe(() => {
                this.notify.info(this.l('SavedSuccessfully'));
                this.changed = true;

                if (isNew) {
                    // Legacy keeps the form open after the first save so holidays can be added straight away.
                    this.reopenSavedCalendar(nameEn);
                } else {
                    this.close();
                }
            });
    }

    close(): void {
        this.active.set(false);
        this.modal().hide();

        if (this.changed) {
            this.modalSave.emit();
        }
    }

    /** Legacy: a blank Arabic name takes the English name once the English name is entered. */
    copyNameEnToNameAr(): void {
        const current = this.holidayCalendar();
        if (current.nameEn && !current.nameAr) {
            this.updateField('nameAr', current.nameEn);
        }
    }

    updateField(field: keyof CreateOrEditHolidayCalendarDto, value: any): void {
        const current = this.holidayCalendar();
        (current as any)[field] = value;
        const next = new CreateOrEditHolidayCalendarDto();
        Object.assign(next, current);
        this.holidayCalendar.set(next);
    }

    // ---- Holidays -----------------------------------------------------------------------------------------

    loadHolidays(): void {
        const holidayCalendarId = this.holidayCalendar().id;
        if (!holidayCalendarId) {
            return;
        }

        this.holidaysLoading.set(true);
        this._holidaysService
            .getAll(
                new GetAllHolidaysInput({
                    filter: undefined,
                    holidayCalendarId,
                    sorting: 'NameEn ASC',
                    maxResultCount: 1000,
                    skipCount: 0,
                })
            )
            .pipe(finalize(() => this.holidaysLoading.set(false)))
            .subscribe((result) => {
                this.holidays.set(result.items);
            });
    }

    addHoliday(): void {
        this.holidayModal().show(undefined, this.holidayCalendar().id);
    }

    editHoliday(holiday: HolidayDto): void {
        this.holidayModal().show(holiday.id, this.holidayCalendar().id);
    }

    deleteHoliday(holiday: HolidayDto): void {
        this.message.confirm(
            this.l('SimpleLookupDeleteWarningMessage', holiday.nameEn),
            this.l('AreYouSure'),
            (isConfirmed) => {
                if (isConfirmed) {
                    this._holidaysService.delete(holiday.id).subscribe(() => {
                        this.notify.success(this.l('SuccessfullyDeleted'));
                        this.onHolidaySaved();
                    });
                }
            }
        );
    }

    onHolidaySaved(): void {
        this.changed = true;
        this.loadHolidays();
    }

    /**
     * Saving returns nothing, so the new calendar is found again by its English name, which the server keeps
     * unique. If it cannot be found the dialog simply closes, as it did before this form was nested.
     */
    private reopenSavedCalendar(nameEn: string): void {
        this._holidayCalendarsService
            .getAll(
                new GetAllHolidayCalendarsInput({
                    filter: nameEn,
                    sorting: undefined,
                    maxResultCount: 1000,
                    skipCount: 0,
                })
            )
            .subscribe((result) => {
                const saved = result.items.find((c) => c.nameEn === nameEn);
                if (!saved) {
                    this.close();
                    return;
                }

                const calendar = new CreateOrEditHolidayCalendarDto();
                calendar.id = saved.id;
                calendar.code = saved.code;
                calendar.nameEn = saved.nameEn;
                calendar.nameAr = saved.nameAr;
                this.holidayCalendar.set(calendar);
                this.loadHolidays();
            });
    }
}
