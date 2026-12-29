import { DateInputDirective } from '@shared/common/dates/date-input.directive';
import { Component, computed, inject, output, signal, viewChild } from '@angular/core';
import { AppComponentBase } from '@shared/common/app-component-base';
import {
    CitiesServiceProxy,
    CountriesServiceProxy,
    CreateOrEditEmployeeDto,
    EmployeeStatus,
    EmploymentType,
    Gender,
    GetAllCitiesInput,
    GetAllSimpleLookupsInput,
    GovernoratesServiceProxy,
    MaritalStatusesServiceProxy,
    NationalitiesServiceProxy,
    GetAllNationalitiesInput,
    QualificationsServiceProxy,
    RecruitmentTypesServiceProxy,
    ReligionsServiceProxy,
    SimpleLookupDto,
    TitlesServiceProxy,
    EmployeesServiceProxy,
} from '@shared/service-proxies/service-proxies';
import { ModalDirective } from 'ngx-bootstrap/modal';
import { finalize } from 'rxjs/operators';
import { AppBsModalDirective } from '@shared/common/appBsModal/app-bs-modal.directive';
import { FormsModule, NgForm } from '@angular/forms';
import { ValidationMessagesComponent } from '@shared/utils/validation-messages.component';
import { ButtonBusyDirective } from '@shared/utils/button-busy.directive';
import { LocalizePipe } from '@shared/common/pipes/localize.pipe';
import { DateTime } from 'luxon';
import { SimpleLookupModalComponent } from '@app/admin/general-master-info/shared/simple-lookup-modal.component';
import { CreateOrEditNationalityModalComponent } from '@app/admin/general-master-info/nationalities/create-or-edit-nationality-modal.component';

interface LookupOption {
    id: number;
    nameEn: string | undefined;
}

import { toBase64Payload, toImageSrc } from '@shared/utils/image-data-url';

import { NameArFromNameEnDirective } from '@shared/utils/name-ar-from-name-en.directive';

@Component({
    selector: 'createOrEditEmployeeModal',
    templateUrl: './create-or-edit-employee-modal.component.html',
    styleUrl: './create-or-edit-employee-modal.component.css',
    imports: [
        NameArFromNameEnDirective,
        DateInputDirective,
        AppBsModalDirective,
        FormsModule,
        ValidationMessagesComponent,
        ButtonBusyDirective,
        LocalizePipe,
        SimpleLookupModalComponent,
        CreateOrEditNationalityModalComponent,
    ],
})
export class CreateOrEditEmployeeModalComponent extends AppComponentBase {
    readonly toImageSrc = toImageSrc;

    private _employeesService = inject(EmployeesServiceProxy);
    private _nationalitiesService = inject(NationalitiesServiceProxy);
    private _religionsService = inject(ReligionsServiceProxy);
    private _maritalStatusesService = inject(MaritalStatusesServiceProxy);
    /** Not private: the template hands it to the quick-add Title popup. */
    readonly titlesService = inject(TitlesServiceProxy);
    private _governoratesService = inject(GovernoratesServiceProxy);
    private _countriesService = inject(CountriesServiceProxy);
    private _qualificationsService = inject(QualificationsServiceProxy);
    private _citiesService = inject(CitiesServiceProxy);
    private _recruitmentTypesService = inject(RecruitmentTypesServiceProxy);

    readonly modal = viewChild<ModalDirective>('createOrEditModal');
    readonly titleModal = viewChild<SimpleLookupModalComponent>('titleModal');
    readonly nationalityModal = viewChild<CreateOrEditNationalityModalComponent>('nationalityModal');
    readonly modalSave = output<void>();

    readonly active = signal<boolean>(false);
    readonly saving = signal<boolean>(false);
    readonly employee = signal<CreateOrEditEmployeeDto>(new CreateOrEditEmployeeDto());

    /**
     * Read-only. The stored end date when editing; otherwise (new employee, or joining date / probation days
     * just changed) a calendar-days preview, which is what the server stores on save.
     */
    readonly probationEndDate = computed<DateTime | undefined>(() => {
        const e = this.employee();
        if (e.probationEndDate) {
            return e.probationEndDate;
        }
        return e.joiningDate ? e.joiningDate.plus({ days: Number(e.probationDays) || 0 }) : undefined;
    });

    /**
     * The form's five groups, with the controls in each: the legacy form's groups, in its order.
     *
     * The groups already existed as `<h6>` headings; all this adds is the ability to collapse them, so
     * 121 fields stop arriving as one scroll. The control lists exist for one reason: a collapsed
     * section can hide the empty required field that is keeping Save disabled, and a Save button that
     * is disabled for an invisible reason is worse than a long form.
     */
    private static readonly FormSections: { id: string; labelKey: string; controls: string[] }[] = [
        {
            id: 'personal',
            labelKey: 'PersonalInfo',
            controls: [
                'Code',
                'Status',
                'TitleId',
                'CivilID',
                'FirstNameEn',
                'SecondNameEn',
                'ThirdNameEn',
                'LastNameEn',
                'FirstNameAr',
                'SecondNameAr',
                'ThirdNameAr',
                'LastNameAr',
                'Gender',
                'BirthDate',
                'BirthPlaceId',
                'MaritalStatusId',
                'ReligionId',
                'NationalityId',
                'BloodGroup',
                'EmploymentType',
            ],
        },
        {
            id: 'company',
            labelKey: 'CompanyRelatedInformation',
            controls: [
                'QualificationId',
                'JoiningDate',
                'ProbationDays',
                'RecruitmentTypeId',
                'LoginID',
                'AccessID',
                'ReferenceCode',
                'BusinessLandline',
                'BusinessExtension',
                'PreviousEmpCode',
            ],
        },
        {
            id: 'contact',
            labelKey: 'ContactInformation',
            controls: [
                'CountryId',
                'City',
                'GovernorateId',
                'LaneNumber',
                'BlockNum',
                'StreetNum',
                'BuildingNum',
                'FloorNum',
                'FlatNumn',
                'PaciNumber',
                'ZipCode',
                'Telephone',
                'Mobile',
                'Email',
                'AlternateEmail',
                'CurrentAddress',
                'PermanentAddress',
                'PermanentTelephone',
            ],
        },
        {
            id: 'other',
            labelKey: 'OtherInformation',
            controls: [
                'CriticalIllness',
                'FatherNameEn',
                'FatherNameAr',
                'MotherNameEn',
                'MotherNameAr',
            ],
        },
        {
            id: 'emergency',
            labelKey: 'EmergencyContactInformation',
            controls: [
                'EmergencyContact',
                'EmergencyNumber',
                'EmergencyRelation',
                'EmergencyContactAddress',
            ],
        },
    ];

    /**
     * Which sections are expanded. Personal and Company open by default -- between them they hold every
     * required field, so the common path stays a straight run down the form rather than a hunt through
     * five collapsed panels.
     */
    readonly openSections = signal<Set<string>>(new Set(['personal', 'company']));

    readonly nationalities = signal<LookupOption[]>([]);
    readonly religions = signal<SimpleLookupDto[]>([]);
    readonly maritalStatuses = signal<SimpleLookupDto[]>([]);
    readonly titles = signal<SimpleLookupDto[]>([]);
    readonly governorates = signal<SimpleLookupDto[]>([]);
    readonly countries = signal<SimpleLookupDto[]>([]);
    readonly qualifications = signal<SimpleLookupDto[]>([]);
    readonly cities = signal<LookupOption[]>([]);
    readonly recruitmentTypes = signal<SimpleLookupDto[]>([]);

    readonly genders = [
        { value: Gender.Male, name: 'Male' },
        { value: Gender.Female, name: 'Female' },
        { value: Gender.NotSpecified, name: 'GenderNotSpecified' },
    ];

    readonly statuses = [
        { value: EmployeeStatus.Active, name: 'Active' },
        { value: EmployeeStatus.Inactive, name: 'Inactive' },
    ];

    readonly employmentTypes = [
        { value: EmploymentType.Permanent, name: 'Permanent' },
        { value: EmploymentType.Temporary, name: 'Temporary' },
    ];

    isSectionOpen(id: string): boolean {
        return this.openSections().has(id);
    }

    toggleSection(id: string): void {
        const next = new Set(this.openSections());
        next.has(id) ? next.delete(id) : next.add(id);
        this.openSections.set(next);
    }

    /**
     * How many controls in a section are invalid. Returns 0 rather than null so the template's
     * `@if (...; as missing)` treats "nothing wrong" as falsy and shows no badge.
     *
     * Counts invalid regardless of touched state: on a new employee the required fields are untouched
     * AND invalid, and they are precisely the ones keeping Save disabled. Waiting for the user to touch
     * a field before admitting it is required would tell them nothing at the moment they are stuck.
     */
    sectionInvalidCount(form: NgForm, id: string): number {
        const section = CreateOrEditEmployeeModalComponent.FormSections.find((s) => s.id === id);
        if (!section || !form?.form) {
            return 0;
        }

        return section.controls.filter((name) => form.form.get(name)?.invalid).length;
    }

    /** Sections with something missing, for the hint that explains a disabled Save. */
    incompleteSections(form: NgForm): { id: string; labelKey: string }[] {
        return CreateOrEditEmployeeModalComponent.FormSections.filter(
            (s) => this.sectionInvalidCount(form, s.id) > 0
        ).map((s) => ({ id: s.id, labelKey: s.labelKey }));
    }

    /** Opens every section holding an invalid control, so the blocking field is on screen. */
    revealIncompleteSections(form: NgForm): void {
        const next = new Set(this.openSections());
        for (const section of this.incompleteSections(form)) {
            next.add(section.id);
        }
        this.openSections.set(next);
    }

    show(employeeId?: number): void {
        this.active.set(true);
        this.loadLookups();

        // Reset the panels each time the modal opens: carrying the last record's expansion over would
        // have somebody editing a different employee through whatever shape they left behind.
        this.openSections.set(new Set(['personal', 'company']));

        if (!employeeId) {
            const employee = new CreateOrEditEmployeeDto();
            employee.status = EmployeeStatus.Active;
            employee.gender = Gender.Male;
            employee.employmentType = EmploymentType.Permanent;
            this.employee.set(employee);
            this.modal().show();
        } else {
            this._employeesService.getEmployeeForEdit(employeeId).subscribe((result) => {
                this.employee.set(result.employee);
                this.modal().show();
            });
        }
    }

    private loadLookups(): void {
        this.loadNationalities();

        this._religionsService
            .getAll(
                new GetAllSimpleLookupsInput({
                    maxResultCount: 1000,
                    skipCount: 0,
                    sorting: undefined,
                    filter: undefined,
                })
            )
            .subscribe((result) => this.religions.set(result.items));

        this._maritalStatusesService
            .getAll(
                new GetAllSimpleLookupsInput({
                    maxResultCount: 1000,
                    skipCount: 0,
                    sorting: undefined,
                    filter: undefined,
                })
            )
            .subscribe((result) => this.maritalStatuses.set(result.items));

        this.loadTitles();

        this._governoratesService
            .getAll(
                new GetAllSimpleLookupsInput({
                    maxResultCount: 1000,
                    skipCount: 0,
                    sorting: undefined,
                    filter: undefined,
                })
            )
            .subscribe((result) => this.governorates.set(result.items));

        this._countriesService
            .getAll(
                new GetAllSimpleLookupsInput({
                    maxResultCount: 1000,
                    skipCount: 0,
                    sorting: undefined,
                    filter: undefined,
                })
            )
            .subscribe((result) => this.countries.set(result.items));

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

        this._citiesService
            .getAll(
                new GetAllCitiesInput({ maxResultCount: 1000, skipCount: 0, sorting: undefined, filter: undefined })
            )
            .subscribe((result) => this.cities.set(result.items));

        this._recruitmentTypesService
            .getAll(
                new GetAllSimpleLookupsInput({
                    maxResultCount: 1000,
                    skipCount: 0,
                    sorting: undefined,
                    filter: undefined,
                })
            )
            .subscribe((result) => this.recruitmentTypes.set(result.items));
    }

    private loadTitles(onLoaded?: (items: SimpleLookupDto[]) => void): void {
        this.titlesService
            .getAll(
                new GetAllSimpleLookupsInput({
                    maxResultCount: 1000,
                    skipCount: 0,
                    sorting: undefined,
                    filter: undefined,
                })
            )
            .subscribe((result) => {
                this.titles.set(result.items);
                onLoaded?.(result.items);
            });
    }

    private loadNationalities(onLoaded?: (items: LookupOption[]) => void): void {
        this._nationalitiesService
            .getAll(
                new GetAllNationalitiesInput({
                    maxResultCount: 1000,
                    skipCount: 0,
                    sorting: undefined,
                    filter: undefined,
                })
            )
            .subscribe((result) => {
                this.nationalities.set(result.items);
                onLoaded?.(result.items);
            });
    }

    /** "+" beside Title: add a title missing from the list without leaving the employee form. */
    addTitle(): void {
        this.titleModal().show();
    }

    /** "+" beside Nationality: the same, for nationalities. */
    addNationality(): void {
        this.nationalityModal().show();
    }

    onTitleCreated(): void {
        const before = new Set(this.titles().map((t) => t.id));
        this.loadTitles((items) => this.selectNewItem('titleId', before, items));
    }

    onNationalityCreated(): void {
        const before = new Set(this.nationalities().map((n) => n.id));
        this.loadNationalities((items) => this.selectNewItem('nationalityId', before, items));
    }

    /**
     * Selects the record the popup just saved. The save call returns no id, so the new record is the one that
     * was not in the list before -- matching by name would pick the wrong one when two share a name.
     */
    private selectNewItem(field: 'titleId' | 'nationalityId', before: Set<number>, items: { id: number }[]): void {
        const added = items.find((i) => !before.has(i.id));
        if (added) {
            this.updateField(field, added.id);
        }
    }

    onShown(): void {
        document.getElementById('Employee_FirstNameEn')?.focus();
    }

    save(): void {
        this.saving.set(true);
        this._employeesService
            .createOrEdit(this.employee())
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

    updateField(field: keyof CreateOrEditEmployeeDto, value: any): void {
        const current = this.employee();
        (current as any)[field] = value;
        if (field === 'joiningDate' || field === 'probationDays') {
            // The stored date no longer applies; fall back to the preview below until the server recomputes it.
            current.probationEndDate = undefined;
        }
        const next = new CreateOrEditEmployeeDto();
        Object.assign(next, current);
        this.employee.set(next);
    }

    updateDateField(field: 'birthDate' | 'joiningDate', value: string): void {
        this.updateField(field, value ? DateTime.fromISO(value) : (undefined as any));
    }

    onPhotoSelected(event: Event): void {
        const input = event.target as HTMLInputElement;
        this.readPhoto(input.files?.[0]);
        // So that choosing the same file again after clearing the photo still raises a change.
        input.value = '';
    }

    onPhotoDropped(event: DragEvent): void {
        // Always, or the browser leaves the form to open the dropped file.
        event.preventDefault();
        this.readPhoto(event.dataTransfer?.files?.[0]);
    }

    private readPhoto(file: File | undefined): void {
        if (!file || !file.type.startsWith('image/')) {
            return;
        }

        const reader = new FileReader();
        reader.onload = () => {
            this.updateField('photo', toBase64Payload(reader.result as string));
        };
        reader.readAsDataURL(file);
    }
}
