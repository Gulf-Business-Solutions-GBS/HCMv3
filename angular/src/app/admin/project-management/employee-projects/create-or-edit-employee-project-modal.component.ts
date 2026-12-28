import { Component, computed, inject, OnDestroy, output, signal, viewChild } from '@angular/core';
import { AppComponentBase } from '@shared/common/app-component-base';
import {
    CalculateEmployeeProjectDaysInput,
    CreateOrEditEmployeeProjectDto,
    EmployeeDto,
    EmployeeProjectDayRangeDto,
    EmployeeProjectDetailLineDto,
    EmployeeProjectsServiceProxy,
    EmployeesServiceProxy,
    GetAllEmployeesInput,
    GetAllProjectsInput,
    ProjectCostingMethod,
    ProjectDto,
    ProjectsServiceProxy,
} from '@shared/service-proxies/service-proxies';
import { ModalDirective } from 'ngx-bootstrap/modal';
import { finalize } from 'rxjs/operators';
import { Subscription } from 'rxjs';
import { AppBsModalDirective } from '@shared/common/appBsModal/app-bs-modal.directive';
import { FormsModule } from '@angular/forms';
import { ValidationMessagesComponent } from '@shared/utils/validation-messages.component';
import { ButtonBusyDirective } from '@shared/utils/button-busy.directive';
import { LocalizePipe } from '@shared/common/pipes/localize.pipe';
import { DateTime } from 'luxon';
import { attachEffectiveDatedPrefill } from '@app/shared/common/effective-dated/attach-effective-dated-prefill';
import { DateInputDirective } from '@shared/common/dates/date-input.directive';
import { resolveTenantDateFormat } from '@shared/utils/tenant-date-format';

/** A Project Detail row being edited; the key identifies it on screen, as a new row has no id yet. */
interface ProjectDetailRow {
    key: number;
    id?: number;
    projectId?: number;
    startDate?: DateTime;
    endDate?: DateTime;
    percentage: number;
    /** Legacy CalendarDays: End - Start + 1, worked out here as dates change. */
    calendarDays: number;
    /** Legacy WorkDays from the time register, fetched from the server as dates or employee change. */
    workDays?: number;
}

/**
 * Employee Project with its Project Detail grid, edited and saved together as in the LHRMS detail view
 * (Employee / Costing Method on the left, Start / End Date on the right, the Project Detail grid below).
 */
@Component({
    selector: 'createOrEditEmployeeProjectModal',
    templateUrl: './create-or-edit-employee-project-modal.component.html',
    imports: [
        DateInputDirective,
        AppBsModalDirective,
        FormsModule,
        ValidationMessagesComponent,
        ButtonBusyDirective,
        LocalizePipe,
    ],
})
export class CreateOrEditEmployeeProjectModalComponent extends AppComponentBase implements OnDestroy {
    private _service = inject(EmployeeProjectsServiceProxy);
    private _employeesService = inject(EmployeesServiceProxy);
    private _projectsService = inject(ProjectsServiceProxy);

    readonly modal = viewChild<ModalDirective>('createOrEditModal');
    readonly modalSave = output<void>();

    readonly active = signal<boolean>(false);
    readonly saving = signal<boolean>(false);
    readonly record = signal<CreateOrEditEmployeeProjectDto>(new CreateOrEditEmployeeProjectDto());
    readonly lines = signal<ProjectDetailRow[]>([]);
    readonly calculatingDays = signal<boolean>(false);

    /** Adding, not editing: only a new record is filled in from the one in force on the date typed. */
    readonly isNew = signal<boolean>(false);

    readonly employees = signal<EmployeeDto[]>([]);
    readonly projects = signal<ProjectDto[]>([]);

    readonly costingMethods = [
        { value: ProjectCostingMethod.ActualHours, name: 'ActualHours' },
        { value: ProjectCostingMethod.ActualDays, name: 'ActualDays' },
        { value: ProjectCostingMethod.Percentage, name: 'Percentage' },
    ];

    readonly isPercentage = computed(() => this.record().costingMethod === ProjectCostingMethod.Percentage);
    readonly totalPercentage = computed(
        () => Math.round(this.lines().reduce((sum, line) => sum + (Number(line.percentage) || 0), 0) * 1000) / 1000
    );
    readonly totalCalendarDays = computed(() => this.lines().reduce((sum, line) => sum + line.calendarDays, 0));
    readonly totalWorkDays = computed(() => this.lines().reduce((sum, line) => sum + (line.workDays ?? 0), 0));

    private _nextKey = 1;
    private _daysTimer?: ReturnType<typeof setTimeout>;
    private _daysSubscription?: Subscription;

    constructor() {
        super();

        attachEffectiveDatedPrefill({
            recordType: 'EmployeeProject',
            record: this.record,
            isNew: this.isNew,
            keys: () => ({ EmployeeId: this.record().employeeId }),
            onPrefilled: (sourceDate) => this.notify.info(this.l('PrefilledFrom', sourceDate.toFormat(resolveTenantDateFormat('date')))),
        });
    }

    ngOnDestroy(): void {
        clearTimeout(this._daysTimer);
        this._daysSubscription?.unsubscribe();
    }

    show(id?: number): void {
        this.isNew.set(!id);
        this.active.set(true);
        this.lines.set([]);

        this._employeesService
            .getAll(
                new GetAllEmployeesInput({ maxResultCount: 1000, skipCount: 0, sorting: undefined, filter: undefined })
            )
            .subscribe((result) => this.employees.set(result.items));

        this._projectsService
            .getAll(new GetAllProjectsInput({ maxResultCount: 1000, skipCount: 0, sorting: 'NameEn', filter: undefined }))
            .subscribe((result) => this.projects.set(result.items));

        if (!id) {
            // Legacy defaulted to today; the period must be a whole month, so start with the current one.
            const today = DateTime.local();
            this.record.set(
                new CreateOrEditEmployeeProjectDto({
                    id: undefined,
                    employeeId: undefined,
                    startDate: today.startOf('month').startOf('day'),
                    endDate: today.endOf('month').startOf('day'),
                    costingMethod: ProjectCostingMethod.ActualHours,
                    details: [],
                })
            );
            this.modal().show();
        } else {
            this._service.getEmployeeProjectForEdit(id).subscribe((result) => {
                const record = result.employeeProject;
                this.lines.set(
                    (record.details ?? []).map((detail) => ({
                        key: this._nextKey++,
                        id: detail.id,
                        projectId: detail.projectId,
                        startDate: detail.startDate,
                        endDate: detail.endDate,
                        percentage: detail.percentage,
                        calendarDays: detail.calendarDays,
                        workDays: detail.workDays,
                    }))
                );
                this.record.set(record);
                this.modal().show();
            });
        }
    }

    onShown(): void {
        document.getElementById('EmployeeProject_EmployeeId')?.focus();
    }

    employeeLabel(employee: EmployeeDto): string {
        return `${employee.code} - ${employee.fullNameEn}`;
    }

    projectLabel(project: ProjectDto): string {
        return project.code ? `${project.code} - ${project.nameEn}` : project.nameEn;
    }

    updateField(field: keyof CreateOrEditEmployeeProjectDto, value: any): void {
        const next = new CreateOrEditEmployeeProjectDto();
        Object.assign(next, this.record());
        (next as any)[field] = value;
        this.record.set(next);

        if (field === 'employeeId') {
            this.scheduleDaysRecalculation();
        }
    }

    updateDateField(field: 'startDate' | 'endDate', value: string): void {
        const date = value ? DateTime.fromISO(value) : undefined;
        const next = new CreateOrEditEmployeeProjectDto();
        Object.assign(next, this.record());
        (next as any)[field] = date;

        // The period is always one whole month: moving the start moves the end to that month's last day.
        if (field === 'startDate' && date?.isValid) {
            next.endDate = date.endOf('month').startOf('day');
        }

        this.record.set(next);
    }

    addLine(): void {
        const record = this.record();
        this.lines.update((lines) => [
            ...lines,
            {
                key: this._nextKey++,
                startDate: record.startDate,
                endDate: record.endDate,
                percentage: 0,
                calendarDays: this.calendarDays(record.startDate, record.endDate),
            },
        ]);
        this.scheduleDaysRecalculation();
    }

    updateLine(key: number, changes: Partial<ProjectDetailRow>): void {
        this.lines.update((lines) => lines.map((line) => (line.key === key ? { ...line, ...changes } : line)));
    }

    updateLineDate(key: number, field: 'startDate' | 'endDate', value: string): void {
        const date = value ? DateTime.fromISO(value) : undefined;
        this.lines.update((lines) =>
            lines.map((line) => {
                if (line.key !== key) {
                    return line;
                }
                const next = { ...line, [field]: date };
                next.calendarDays = this.calendarDays(next.startDate, next.endDate);
                next.workDays = undefined;
                return next;
            })
        );
        this.scheduleDaysRecalculation();
    }

    removeLine(key: number): void {
        this.lines.update((lines) => lines.filter((line) => line.key !== key));
    }

    save(): void {
        if (this.saving()) {
            return;
        }

        if (this.lines().length === 0) {
            this.message.warn(this.l('EmployeeProjectMustHaveAtLeastOneDetail'));
            return;
        }

        const input = new CreateOrEditEmployeeProjectDto();
        Object.assign(input, this.record());
        input.details = this.lines().map(
            (line) =>
                new EmployeeProjectDetailLineDto({
                    id: line.id,
                    projectId: line.projectId,
                    projectCode: undefined,
                    projectNameEn: undefined,
                    startDate: line.startDate,
                    endDate: line.endDate,
                    percentage: Number(line.percentage) || 0,
                    calendarDays: 0,
                    workDays: 0,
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
        clearTimeout(this._daysTimer);
        this._daysSubscription?.unsubscribe();
        this.active.set(false);
        this.modal().hide();
    }

    private calendarDays(start?: DateTime, end?: DateTime): number {
        if (!start?.isValid || !end?.isValid) {
            return 0;
        }
        return Math.round(end.startOf('day').diff(start.startOf('day'), 'days').days) + 1;
    }

    /** Work Days come from the time register, so ask the server once typing settles. */
    private scheduleDaysRecalculation(): void {
        clearTimeout(this._daysTimer);
        this._daysTimer = setTimeout(() => this.recalculateDays(), 400);
    }

    private recalculateDays(): void {
        const employeeId = this.record().employeeId;
        const lines = this.lines();
        if (!employeeId || lines.length === 0) {
            this.lines.update((rows) => rows.map((row) => ({ ...row, workDays: employeeId ? row.workDays : undefined })));
            return;
        }

        const keys = lines.map((line) => line.key);
        this._daysSubscription?.unsubscribe();
        this.calculatingDays.set(true);
        this._daysSubscription = this._service
            .calculateDetailDays(
                new CalculateEmployeeProjectDaysInput({
                    employeeId,
                    lines: lines.map(
                        (line) => new EmployeeProjectDayRangeDto({ startDate: line.startDate, endDate: line.endDate })
                    ),
                })
            )
            .pipe(finalize(() => this.calculatingDays.set(false)))
            .subscribe((result) => {
                this.lines.update((rows) =>
                    rows.map((row) => {
                        const index = keys.indexOf(row.key);
                        if (index < 0 || !result.items[index]) {
                            return row;
                        }
                        return {
                            ...row,
                            calendarDays: result.items[index].calendarDays,
                            workDays: result.items[index].workDays,
                        };
                    })
                );
            });
    }
}
