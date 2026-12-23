import { Component, inject, output, signal, viewChild } from '@angular/core';
import { AppComponentBase } from '@shared/common/app-component-base';
import {
    CreateOrEditTrainingScheduleDto,
    EmployeeDto,
    EmployeesServiceProxy,
    GetAllEmployeesInput,
    GetAllTrainingCoursesInput,
    TrainingAttendanceStatus,
    TrainingCourseDto,
    TrainingCoursesServiceProxy,
    TrainingDurationUnit,
    TrainingScheduleAttendanceLineDto,
    TrainingSchedulesServiceProxy,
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
import { NameArFromNameEnDirective } from '@shared/utils/name-ar-from-name-en.directive';

/** An attendance row being edited; the key identifies it on screen, as a new row has no id yet. */
interface AttendanceRow {
    key: number;
    id?: number;
    employeeId?: number;
    dayDate?: DateTime;
    attendance: TrainingAttendanceStatus;
}

/**
 * Legacy TrainingSchedule detail view: Code, Name, Course, Start/End Date, Unit, Number, plus the aggregated
 * Training Attendance grid (Emp Code, Employee, Day Date, Attendance) saved together with the schedule.
 */
@Component({
    selector: 'createOrEditTrainingScheduleModal',
    templateUrl: './create-or-edit-training-schedule-modal.component.html',
    imports: [
        NameArFromNameEnDirective,
        DateInputDirective,
        AppBsModalDirective,
        FormsModule,
        ValidationMessagesComponent,
        ButtonBusyDirective,
        LocalizePipe,
    ],
})
export class CreateOrEditTrainingScheduleModalComponent extends AppComponentBase {
    private _service = inject(TrainingSchedulesServiceProxy);
    private _trainingCoursesService = inject(TrainingCoursesServiceProxy);
    private _employeesService = inject(EmployeesServiceProxy);

    readonly modal = viewChild<ModalDirective>('createOrEditModal');
    readonly modalSave = output<void>();

    readonly active = signal<boolean>(false);
    readonly saving = signal<boolean>(false);
    readonly record = signal<CreateOrEditTrainingScheduleDto>(new CreateOrEditTrainingScheduleDto());
    readonly lines = signal<AttendanceRow[]>([]);

    readonly trainingCourses = signal<TrainingCourseDto[]>([]);
    readonly employees = signal<EmployeeDto[]>([]);

    readonly units = [
        { value: TrainingDurationUnit.Year, name: 'Year' },
        { value: TrainingDurationUnit.Month, name: 'Month' },
        { value: TrainingDurationUnit.Day, name: 'Day' },
        { value: TrainingDurationUnit.Hours, name: 'Hours' },
        { value: TrainingDurationUnit.Minute, name: 'Minute' },
    ];

    readonly attendanceOptions = [
        { value: TrainingAttendanceStatus.Present, name: 'Present' },
        { value: TrainingAttendanceStatus.Absent, name: 'Absent' },
    ];

    private _nextKey = 1;

    show(id?: number): void {
        this.active.set(true);
        this.lines.set([]);

        this._trainingCoursesService
            .getAll(
                new GetAllTrainingCoursesInput({
                    maxResultCount: 1000,
                    skipCount: 0,
                    sorting: undefined,
                    filter: undefined,
                })
            )
            .subscribe((result) => this.trainingCourses.set(result.items));

        this._employeesService
            .getAll(new GetAllEmployeesInput({ maxResultCount: 1000, skipCount: 0, sorting: undefined, filter: undefined }))
            .subscribe((result) => this.employees.set(result.items));

        if (!id) {
            // Legacy AfterConstruction: Start/End Date today, Unit Hours.
            const record = new CreateOrEditTrainingScheduleDto();
            const today = DateTime.local().startOf('day');
            record.startDate = today;
            record.endDate = today;
            record.unit = TrainingDurationUnit.Hours;
            record.number = 0;
            this.record.set(record);
            this.modal().show();
        } else {
            this._service.getTrainingScheduleForEdit(id).subscribe((result) => {
                this.record.set(result.trainingSchedule);
                this.lines.set(
                    (result.trainingSchedule.trainingAttendances ?? []).map((line) => ({
                        key: this._nextKey++,
                        id: line.id,
                        employeeId: line.employeeId,
                        dayDate: line.dayDate,
                        attendance: line.attendance,
                    }))
                );
                this.modal().show();
            });
        }
    }

    onShown(): void {
        document.getElementById('TrainingSchedule_Code')?.focus();
    }

    employeeLabel(employee: EmployeeDto): string {
        return `${employee.code} - ${employee.fullNameEn}`;
    }

    employeeCode(employeeId: number | undefined): string {
        return this.employees().find((e) => e.id === employeeId)?.code ?? '';
    }

    addLine(): void {
        this.lines.update((lines) => [
            ...lines,
            {
                key: this._nextKey++,
                dayDate: this.record().startDate,
                attendance: TrainingAttendanceStatus.Present,
            },
        ]);
    }

    updateLine(key: number, changes: Partial<AttendanceRow>): void {
        this.lines.update((lines) => lines.map((line) => (line.key === key ? { ...line, ...changes } : line)));
    }

    updateLineDate(key: number, value: string): void {
        this.updateLine(key, { dayDate: value ? DateTime.fromISO(value) : undefined });
    }

    removeLine(key: number): void {
        this.lines.update((lines) => lines.filter((line) => line.key !== key));
    }

    save(): void {
        const input = new CreateOrEditTrainingScheduleDto();
        Object.assign(input, this.record());
        input.trainingAttendances = this.lines().map(
            (line) =>
                new TrainingScheduleAttendanceLineDto({
                    id: line.id,
                    employeeId: line.employeeId,
                    employeeCode: undefined,
                    employeeFullNameEn: undefined,
                    dayDate: line.dayDate,
                    attendance: line.attendance,
                })
        );

        this.saving.set(true);
        this._service
            .createOrEdit(input)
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

    updateField(field: keyof CreateOrEditTrainingScheduleDto, value: any): void {
        const current = this.record();
        (current as any)[field] = value;
        const next = new CreateOrEditTrainingScheduleDto();
        Object.assign(next, current);
        this.record.set(next);
    }

    updateDateField(field: keyof CreateOrEditTrainingScheduleDto, value: string): void {
        const current = this.record();
        const next = new CreateOrEditTrainingScheduleDto();
        Object.assign(next, current);
        (next as any)[field] = value ? DateTime.fromISO(value) : (undefined as any);
        this.record.set(next);
    }
}
