import { Component, DestroyRef, computed, inject, output, signal, viewChild } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { AppComponentBase } from '@shared/common/app-component-base';
import {
    AttendanceTypeDto,
    AttendanceTypesServiceProxy,
    AttendanceUnit,
    CreateOrEditEmployeeAttendanceDto,
    EmployeeAttendanceCalculationDto,
    EmployeeAttendancesServiceProxy,
    GetAllAttendanceTypesInput,
    GetEmployeeAttendanceEmployeesInput,
    SimpleLookupDto,
} from '@shared/service-proxies/service-proxies';
import { ModalDirective } from 'ngx-bootstrap/modal';
import { Subject, of } from 'rxjs';
import { catchError, debounceTime, filter, finalize, switchMap } from 'rxjs/operators';
import { AppBsModalDirective } from '@shared/common/appBsModal/app-bs-modal.directive';
import { FormsModule } from '@angular/forms';
import { ValidationMessagesComponent } from '@shared/utils/validation-messages.component';
import { ButtonBusyDirective } from '@shared/utils/button-busy.directive';
import { LocalizePipe } from '@shared/common/pipes/localize.pipe';
import { DateTime } from 'luxon';
import { DateInputDirective } from '@shared/common/dates/date-input.directive';
import { RecordDirectlyCheckComponent } from '@app/shared/common/record-directly/record-directly-check.component';
import { SelectModule } from 'primeng/select';

/**
 * One attendance entry, laid out as legacy (LHRMS) EmployeeAttendance_DetailView: Employee; Attendance Type, Start
 * Date, End Date; Attendance Unit, Start Time, End Time, Attendance Hours, Total Attend Days; Comments.
 *
 * <p>Opened two ways: from inside an employee's record (employee given, shown read-only) or from the Personnel
 * Administration "Attendance" list (no employee given, chosen here).</p>
 *
 * <p>Fields are enabled per Attendance Unit exactly as legacy EmployeeAttendanceController did:
 * Period - dates and times; Day - Start Date and Total Attend Days; Hours - Start Date and Attendance Hours. The
 * calculated fields (End Date for Day/Hours, Attendance Hours for a timed Period, Total Attend Days for
 * Period/Hours) are worked out by the server as the entry is typed, with the same code that runs on save.</p>
 */
@Component({
    selector: 'createOrEditEmployeeAttendanceModal',
    templateUrl: './create-or-edit-employee-attendance-modal.component.html',
    imports: [
        RecordDirectlyCheckComponent,
        DateInputDirective,
        AppBsModalDirective,
        FormsModule,
        ValidationMessagesComponent,
        ButtonBusyDirective,
        LocalizePipe,
        SelectModule,
    ],
})
export class CreateOrEditEmployeeAttendanceModalComponent extends AppComponentBase {
    private _service = inject(EmployeeAttendancesServiceProxy);
    private _attendanceTypesService = inject(AttendanceTypesServiceProxy);

    readonly modal = viewChild<ModalDirective>('createOrEditModal');
    readonly modalSave = output<void>();

    readonly active = signal<boolean>(false);
    readonly saving = signal<boolean>(false);
    readonly record = signal<CreateOrEditEmployeeAttendanceDto>(new CreateOrEditEmployeeAttendanceDto());

    readonly attendanceTypes = signal<AttendanceTypeDto[]>([]);

    /** True when opened with no employee given, so the employee is chosen in the dialog. */
    readonly choosesEmployee = signal<boolean>(false);
    readonly employees = signal<SimpleLookupDto[]>([]);
    readonly employeeOptions = computed(() =>
        this.employees().map((e) => ({ id: e.id, label: this.employeeLabel(e.code, e.nameEn) }))
    );
    /** The employee's name, shown read-only when the dialog belongs to one person. */
    readonly employeeName = signal<string>('');

    /** Why the entry cannot be calculated or saved as typed (no duty, a week-off, a duplicate, ...). */
    readonly calculationError = signal<string | undefined>(undefined);
    readonly calculating = signal<boolean>(false);

    readonly attendanceUnits = [
        { value: AttendanceUnit.Period, name: 'Period' },
        { value: AttendanceUnit.Day, name: 'Day' },
        { value: AttendanceUnit.Hours, name: 'Hours' },
    ];

    // Legacy EmployeeAttendanceController: which fields are editable for each unit.
    readonly isPeriod = computed(() => this.record().attendanceUnit === AttendanceUnit.Period);
    readonly isDay = computed(() => this.record().attendanceUnit === AttendanceUnit.Day);
    readonly isHours = computed(() => this.record().attendanceUnit === AttendanceUnit.Hours);

    private readonly _recalculate = new Subject<void>();

    constructor() {
        super();

        this._recalculate
            .pipe(
                debounceTime(300),
                // Nothing to work out until the employee, type and Start Date are chosen.
                filter(() => {
                    const r = this.record();
                    return !!r.employeeId && !!r.attendanceTypeId && !!r.startDate;
                }),
                switchMap(() => {
                    this.calculating.set(true);
                    return this._service.calculateEmployeeAttendance(this.record()).pipe(
                        catchError(() => of(undefined as EmployeeAttendanceCalculationDto | undefined)),
                        finalize(() => this.calculating.set(false))
                    );
                }),
                takeUntilDestroyed(inject(DestroyRef))
            )
            .subscribe((result) => {
                if (!result || !this.active()) {
                    return;
                }
                this.applyCalculation(result);
            });
    }

    /**
     * @param employeeId whose record this is, or undefined to choose the employee in the dialog.
     * @param id the entry to edit, or omitted to add one.
     */
    show(employeeId: number | undefined, id?: number): void {
        this.choosesEmployee.set(!employeeId);
        this.employeeName.set('');
        this.calculationError.set(undefined);
        this.active.set(true);

        this._attendanceTypesService
            .getAll(
                new GetAllAttendanceTypesInput({
                    maxResultCount: 1000,
                    skipCount: 0,
                    sorting: undefined,
                    filter: undefined,
                })
            )
            .subscribe((result) => this.attendanceTypes.set(result.items));

        this._service
            .getEmployeesForLookup(new GetEmployeeAttendanceEmployeesInput({ filter: undefined }))
            .subscribe((result) => {
                this.employees.set(result.items);
                if (!this.choosesEmployee() && !this.employeeName()) {
                    const employee = result.items.find((e) => e.id === employeeId);
                    this.employeeName.set(employee ? this.employeeLabel(employee.code, employee.nameEn) : '');
                }
            });

        if (!id) {
            // Legacy AfterConstruction: Start Date and End Date both today; the unit is the enum default, Period.
            const today = DateTime.now().startOf('day');
            const record = new CreateOrEditEmployeeAttendanceDto();
            record.employeeId = employeeId;
            record.attendanceUnit = AttendanceUnit.Period;
            record.startDate = today;
            record.endDate = today;
            record.attendanceHours = 0;
            record.totalAttendDays = 0;
            this.record.set(record);
            this.modal().show();
            this._recalculate.next();
        } else {
            this._service.getEmployeeAttendanceForEdit(id).subscribe((result) => {
                const record = result.employeeAttendance;
                // A time never entered is stored as the year-1 default (or legacy's 1800-01-01): show it blank.
                record.startTime = this.isSetTime(record.startTime) ? record.startTime : undefined;
                record.endTime = this.isSetTime(record.endTime) ? record.endTime : undefined;
                this.record.set(record);
                this.employeeName.set(this.employeeLabel(result.employeeCode, result.employeeFullNameEn));
                this.modal().show();
            });
        }
    }

    onShown(): void {
        document
            .getElementById(
                this.choosesEmployee() ? 'EmployeeAttendance_EmployeeId' : 'EmployeeAttendance_AttendanceTypeId'
            )
            ?.focus();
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

    updateField(field: keyof CreateOrEditEmployeeAttendanceDto, value: any): void {
        const next = new CreateOrEditEmployeeAttendanceDto();
        Object.assign(next, this.record());
        (next as any)[field] = value;

        // Legacy PerformValidation, shown as it happens: Day and Hours sit on the Start Date, with no times.
        if (next.attendanceUnit === AttendanceUnit.Day || next.attendanceUnit === AttendanceUnit.Hours) {
            next.endDate = next.startDate;
            next.startTime = undefined;
            next.endTime = undefined;
        }
        if (next.attendanceUnit === AttendanceUnit.Day) {
            next.attendanceHours = 0;
        }
        // A time keeps the Start Date's day, as legacy's date-time fields did.
        if (field === 'startDate' && next.startDate) {
            next.startTime = this.onDate(next.startTime, next.startDate);
            next.endTime = this.onDate(next.endTime, next.startDate);
        }

        this.record.set(next);

        if (field !== 'comments' && field !== 'recordDirectly') {
            this._recalculate.next();
        }
    }

    updateDateField(field: keyof CreateOrEditEmployeeAttendanceDto, value: string): void {
        this.updateField(field, value ? DateTime.fromISO(value) : (undefined as any));
    }

    updateNumberField(field: keyof CreateOrEditEmployeeAttendanceDto, value: string): void {
        this.updateField(field, value !== null && value !== undefined && value !== '' ? Number(value) : 0);
    }

    getTimeValue(field: 'startTime' | 'endTime'): string | undefined {
        const value = this.record()[field];
        return this.isSetTime(value) ? value.toFormat('HH:mm') : undefined;
    }

    updateTimeField(field: 'startTime' | 'endTime', value: string): void {
        if (!value) {
            this.updateField(field, undefined as any);
            return;
        }
        const [hour, minute] = value.split(':').map((part) => Number(part));
        const base = (this.record().startDate ?? DateTime.now()).startOf('day');
        this.updateField(field, base.set({ hour, minute, second: 0, millisecond: 0 }));
    }

    private applyCalculation(result: EmployeeAttendanceCalculationDto): void {
        this.calculationError.set(result.error || undefined);

        const next = new CreateOrEditEmployeeAttendanceDto();
        Object.assign(next, this.record());

        if (next.attendanceUnit !== AttendanceUnit.Period && result.endDate) {
            next.endDate = result.endDate;
        }
        if (!result.error) {
            // Day keeps the days typed (legacy lines 368-371); Period and Hours take the server's figures.
            if (next.attendanceUnit !== AttendanceUnit.Day) {
                next.totalAttendDays = result.totalAttendDays;
            }
            if (next.attendanceUnit === AttendanceUnit.Period && this.isSetTime(next.startTime) && this.isSetTime(next.endTime)) {
                next.attendanceHours = result.attendanceHours;
            }
        }

        this.record.set(next);
    }

    private onDate(time: DateTime | undefined, date: DateTime): DateTime | undefined {
        return this.isSetTime(time)
            ? date.startOf('day').set({ hour: time.hour, minute: time.minute, second: 0, millisecond: 0 })
            : time;
    }

    private isSetTime(value: DateTime | undefined): value is DateTime {
        return !!value && value.isValid && value.year > 1900;
    }

    private employeeLabel(code: string | undefined, name: string | undefined): string {
        return [code, name].filter((part) => !!part).join(' - ');
    }
}
