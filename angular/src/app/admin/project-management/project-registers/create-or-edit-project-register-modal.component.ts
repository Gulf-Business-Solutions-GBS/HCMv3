import { Component, computed, inject, output, signal, viewChild } from '@angular/core';
import { AppComponentBase } from '@shared/common/app-component-base';
import {
    CreateOrEditProjectRegisterDto,
    EmployeeDto,
    EmployeesServiceProxy,
    GetAllEmployeesInput,
    GetAllProjectsInput,
    GetAllWageTypesInput,
    ProjectDto,
    ProjectRegisterLineDto,
    ProjectRegistersServiceProxy,
    ProjectsServiceProxy,
    WageTypeDto,
    WageTypesServiceProxy,
} from '@shared/service-proxies/service-proxies';
import { ModalDirective } from 'ngx-bootstrap/modal';
import { forkJoin, of } from 'rxjs';
import { finalize, map } from 'rxjs/operators';
import { AppBsModalDirective } from '@shared/common/appBsModal/app-bs-modal.directive';
import { FormsModule } from '@angular/forms';
import { ValidationMessagesComponent } from '@shared/utils/validation-messages.component';
import { ButtonBusyDirective } from '@shared/utils/button-busy.directive';
import { LocalizePipe } from '@shared/common/pipes/localize.pipe';
import { DateTime } from 'luxon';
import { DateInputDirective } from '@shared/common/dates/date-input.directive';

/** A Project Register Detail line being edited; the key identifies it on screen, as a new line has no id yet. */
interface ProjectRegisterLineRow {
    key: number;
    id?: number;
    projectId?: number;
    wageTypeId?: number;
    number?: number;
    amount?: number;
}

/**
 * One project register with its Project Register Detail lines, added or edited together and saved in one go,
 * as in the legacy HRMS.
 */
@Component({
    selector: 'createOrEditProjectRegisterModal',
    templateUrl: './create-or-edit-project-register-modal.component.html',
    imports: [DateInputDirective, AppBsModalDirective, FormsModule, ValidationMessagesComponent, ButtonBusyDirective, LocalizePipe],
})
export class CreateOrEditProjectRegisterModalComponent extends AppComponentBase {
    private _service = inject(ProjectRegistersServiceProxy);
    private _employeesService = inject(EmployeesServiceProxy);
    private _projectsService = inject(ProjectsServiceProxy);
    private _wageTypesService = inject(WageTypesServiceProxy);

    readonly modal = viewChild<ModalDirective>('createOrEditModal');
    readonly modalSave = output<void>();

    readonly active = signal<boolean>(false);
    readonly loading = signal<boolean>(false);
    readonly saving = signal<boolean>(false);
    readonly isNew = signal<boolean>(false);
    readonly record = signal<CreateOrEditProjectRegisterDto>(new CreateOrEditProjectRegisterDto());
    readonly employees = signal<EmployeeDto[]>([]);
    readonly projects = signal<ProjectDto[]>([]);
    readonly wageTypes = signal<WageTypeDto[]>([]);
    readonly lines = signal<ProjectRegisterLineRow[]>([]);

    readonly canSeeLines = this.permission.isGranted('Pages.ProjectManagement.ProjectRegisterDetails');
    readonly canAddLines = this.permission.isGranted('Pages.ProjectManagement.ProjectRegisterDetails.Create');
    readonly canEditLines = this.permission.isGranted('Pages.ProjectManagement.ProjectRegisterDetails.Edit');
    readonly canDeleteLines = this.permission.isGranted('Pages.ProjectManagement.ProjectRegisterDetails.Delete');

    /** On an existing register, only when the server sent its lines: saving an empty list would delete them. */
    readonly showLines = computed(() => this.canSeeLines && (this.isNew() || !!this.record().details));

    private _nextKey = 1;

    /** Opens only once the record and its dropdown lists have all arrived, so no field shows blank meanwhile. */
    show(id?: number): void {
        if (this.loading()) {
            return;
        }

        this.loading.set(true);
        forkJoin({
            record: id
                ? this._service.getProjectRegisterForEdit(id).pipe(map((result) => result.projectRegister))
                : of(new CreateOrEditProjectRegisterDto()),
            employees: this._employeesService
                .getAll(
                    new GetAllEmployeesInput({
                        maxResultCount: 1000,
                        skipCount: 0,
                        sorting: undefined,
                        filter: undefined,
                    })
                )
                .pipe(map((result) => result.items)),
            projects: this.canSeeLines
                ? this._projectsService
                      .getAll(
                          new GetAllProjectsInput({
                              maxResultCount: 1000,
                              skipCount: 0,
                              sorting: undefined,
                              filter: undefined,
                          })
                      )
                      .pipe(map((result) => result.items))
                : of([] as ProjectDto[]),
            wageTypes: this.canSeeLines
                ? this._wageTypesService
                      .getAll(
                          new GetAllWageTypesInput({
                              maxResultCount: 1000,
                              skipCount: 0,
                              sorting: undefined,
                              filter: undefined,
                          })
                      )
                      .pipe(map((result) => result.items))
                : of([] as WageTypeDto[]),
        })
            .pipe(finalize(() => this.loading.set(false)))
            .subscribe(({ record, employees, projects, wageTypes }) => {
                this.isNew.set(!id);
                this.record.set(record);
                this.employees.set(employees);
                this.projects.set(projects);
                this.wageTypes.set(wageTypes);
                this.lines.set(
                    (record.details ?? []).map((line) => ({
                        key: this._nextKey++,
                        id: line.id,
                        projectId: line.projectId,
                        wageTypeId: line.wageTypeId,
                        number: line.number,
                        amount: line.amount,
                    }))
                );

                this.active.set(true);
                this.modal().show();
            });
    }

    onShown(): void {
        document.getElementById('ProjectRegister_EmployeeId')?.focus();
    }

    employeeLabel(employee: EmployeeDto): string {
        return `${employee.code} - ${employee.fullNameEn}`;
    }

    canEditLine(line: ProjectRegisterLineRow): boolean {
        return !line.id || this.canEditLines;
    }

    /** A line not saved yet can always be taken out again. */
    canRemoveLine(line: ProjectRegisterLineRow): boolean {
        return !line.id || this.canDeleteLines;
    }

    addLine(): void {
        this.lines.update((lines) => [...lines, { key: this._nextKey++, number: 0, amount: 0 }]);
    }

    updateLine(key: number, changes: Partial<ProjectRegisterLineRow>): void {
        this.lines.update((lines) => lines.map((line) => (line.key === key ? { ...line, ...changes } : line)));
    }

    removeLine(key: number): void {
        this.lines.update((lines) => lines.filter((line) => line.key !== key));
    }

    save(): void {
        if (this.saving()) {
            return;
        }

        const input = new CreateOrEditProjectRegisterDto(this.record());
        // Left out, not empty, for a user who may not see the lines, so the server leaves them as they are.
        input.details = this.showLines()
            ? this.lines().map(
                  (line) =>
                      new ProjectRegisterLineDto({
                          id: line.id,
                          projectId: line.projectId,
                          projectName: undefined,
                          wageTypeId: line.wageTypeId,
                          wageTypeName: undefined,
                          number: line.number || 0,
                          amount: line.amount || 0,
                      })
              )
            : undefined;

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

    updateField(field: keyof CreateOrEditProjectRegisterDto, value: any): void {
        const next = new CreateOrEditProjectRegisterDto(this.record());
        (next as any)[field] = value;
        this.record.set(next);
    }

    updateDateField(field: keyof CreateOrEditProjectRegisterDto, value: string): void {
        this.updateField(field, value ? DateTime.fromISO(value) : undefined);
    }
}
