import { Component, inject, output, signal, viewChild } from '@angular/core';
import { AppComponentBase } from '@shared/common/app-component-base';
import {
    CreateOrEditVacancyDto,
    EmployeeDto,
    EmployeesServiceProxy,
    GetAllEmployeesInput,
    GetAllOnbGroupsInput,
    GetAllPositionsInput,
    GetAllSimpleLookupsInput,
    GetAllWorkLocationsInput,
    JobTitlesServiceProxy,
    OnbGroupDto,
    OnbGroupsServiceProxy,
    OrganizationUnitDto,
    OrganizationUnitServiceProxy,
    PositionDto,
    PositionsServiceProxy,
    QualificationsServiceProxy,
    SimpleLookupDto,
    VacanciesServiceProxy,
    VacancyEmploymentType,
    VacancyStatus,
    WorkLocationDto,
    WorkLocationsServiceProxy,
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
import { AttachmentsComponent } from '@app/shared/common/attachments/attachments.component';
import { EditorModule } from 'primeng/editor';
import { VACANCY_EMPLOYMENT_TYPE_OPTIONS, VACANCY_STATUS_OPTIONS } from './vacancy-enum-keys';

@Component({
    selector: 'createOrEditVacancyModal',
    templateUrl: './create-or-edit-vacancy-modal.component.html',
    imports: [
        AttachmentsComponent,
        EditorModule,
        DateInputDirective,
        AppBsModalDirective,
        FormsModule,
        ValidationMessagesComponent,
        ButtonBusyDirective,
        LocalizePipe,
    ],
})
export class CreateOrEditVacancyModalComponent extends AppComponentBase {
    private _service = inject(VacanciesServiceProxy);
    private _jobTitlesService = inject(JobTitlesServiceProxy);
    private _qualificationsService = inject(QualificationsServiceProxy);
    private _organizationUnitService = inject(OrganizationUnitServiceProxy);
    private _onbGroupsService = inject(OnbGroupsServiceProxy);
    private _positionsService = inject(PositionsServiceProxy);
    private _employeesService = inject(EmployeesServiceProxy);
    private _workLocationsService = inject(WorkLocationsServiceProxy);

    readonly modal = viewChild<ModalDirective>('createOrEditModal');
    readonly modalSave = output<void>();

    readonly active = signal<boolean>(false);
    readonly saving = signal<boolean>(false);
    readonly record = signal<CreateOrEditVacancyDto>(new CreateOrEditVacancyDto());

    readonly jobTitles = signal<SimpleLookupDto[]>([]);
    readonly qualifications = signal<SimpleLookupDto[]>([]);
    readonly organizationUnits = signal<OrganizationUnitDto[]>([]);
    readonly onbGroups = signal<OnbGroupDto[]>([]);
    readonly positions = signal<PositionDto[]>([]);
    readonly employees = signal<EmployeeDto[]>([]);
    readonly workLocations = signal<WorkLocationDto[]>([]);

    /**
     * Legacy computed Vacancy.ActualDaysToFill (publish date to the latest joining date among Joined
     * applicants), worked out by the server and shown read-only. 0 for a vacancy not saved yet.
     */
    readonly actualDaysToFill = signal<number>(0);

    readonly vacancyStatuses = VACANCY_STATUS_OPTIONS;
    readonly employmentTypes = VACANCY_EMPLOYMENT_TYPE_OPTIONS;

    show(id?: number): void {
        this.active.set(true);
        this.loadLookups();

        if (!id) {
            const record = new CreateOrEditVacancyDto();
            record.vacancyStatus = VacancyStatus.Open;
            record.employmentType = VacancyEmploymentType.FullTime;
            this.record.set(record);
            this.actualDaysToFill.set(0);
            this.modal().show();
        } else {
            this._service.getVacancyForEdit(id).subscribe((result) => {
                this.record.set(result.vacancy);
                this.actualDaysToFill.set(result.actualDaysToFill ?? 0);
                this.modal().show();
            });
        }
    }

    private loadLookups(): void {
        this._jobTitlesService
            .getAll(
                new GetAllSimpleLookupsInput({
                    maxResultCount: 1000,
                    skipCount: 0,
                    sorting: undefined,
                    filter: undefined,
                })
            )
            .subscribe((result) => this.jobTitles.set(result.items));

        this._qualificationsService
            .getAll(
                new GetAllSimpleLookupsInput({
                    maxResultCount: 1000,
                    skipCount: 0,
                    sorting: undefined,
                    filter: undefined,
                })
            )
            .subscribe((result) => this.qualifications.set(result.items));

        this._organizationUnitService
            .getOrganizationUnits()
            .subscribe((result) => this.organizationUnits.set(result.items ?? []));

        this._onbGroupsService
            .getAll(
                new GetAllOnbGroupsInput({ maxResultCount: 1000, skipCount: 0, sorting: undefined, filter: undefined })
            )
            .subscribe((result) => this.onbGroups.set(result.items));

        this._positionsService
            .getAll(
                new GetAllPositionsInput({
                    maxResultCount: 1000,
                    skipCount: 0,
                    sorting: undefined,
                    filter: undefined,
                    vacant: undefined,
                })
            )
            .subscribe((result) => this.positions.set(result.items));

        this._employeesService
            .getAll(
                new GetAllEmployeesInput({ maxResultCount: 1000, skipCount: 0, sorting: undefined, filter: undefined })
            )
            .subscribe((result) => this.employees.set(result.items));

        this._workLocationsService
            .getAll(
                new GetAllWorkLocationsInput({
                    maxResultCount: 1000,
                    skipCount: 0,
                    sorting: undefined,
                    filter: undefined,
                })
            )
            .subscribe((result) => this.workLocations.set(result.items));
    }

    positionLabel(position: PositionDto): string {
        return `${position.code} - ${position.nameEn}`;
    }

    employeeLabel(employee: EmployeeDto): string {
        return `${employee.code} - ${employee.fullNameEn}`;
    }

    onShown(): void {
        document.getElementById('Vacancy_VacancyTitle')?.focus();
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

    updateField(field: keyof CreateOrEditVacancyDto, value: any): void {
        const current = this.record();
        (current as any)[field] = value;
        const next = new CreateOrEditVacancyDto();
        Object.assign(next, current);
        this.record.set(next);
    }

    updateDateField(field: 'requestionDate' | 'publishOn' | 'closingDate', value: string): void {
        this.updateField(field, value ? DateTime.fromISO(value) : (undefined as any));
    }
}
