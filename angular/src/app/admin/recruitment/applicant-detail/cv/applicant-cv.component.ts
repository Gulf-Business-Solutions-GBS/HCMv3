import { Component, effect, inject, input, signal } from '@angular/core';
import { AppComponentBase } from '@shared/common/app-component-base';
import {
    ApplicantCVDto,
    ApplicantCVsServiceProxy,
    CreateOrEditApplicantCVDto,
    GetAllApplicantCVsInput,
    GetAllSimpleLookupsInput,
    JobTitlesServiceProxy,
    SimpleLookupDto,
} from '@shared/service-proxies/service-proxies';
import { finalize } from 'rxjs/operators';
import { FormsModule } from '@angular/forms';
import { ButtonBusyDirective } from '@shared/utils/button-busy.directive';
import { BusyIfDirective } from '@shared/utils/busy-if.directive';
import { LocalizePipe } from '@shared/common/pipes/localize.pipe';
import { LuxonFormatPipe } from '@shared/utils/luxon-format.pipe';
import { PermissionPipe } from '@shared/common/pipes/permission.pipe';
import { DateTime } from 'luxon';
import { TabsetComponent, TabDirective } from 'ngx-bootstrap/tabs';
import { CvQualificationsComponent } from './qualifications/cv-qualifications.component';
import { CvWorkExpsComponent } from './work-exps/cv-work-exps.component';
import { CvSkillsComponent } from './skills/cv-skills.component';
import { CvLanguagesComponent } from './languages/cv-languages.component';
import { DateInputDirective } from '@shared/common/dates/date-input.directive';
import { AttachmentsComponent } from '@app/shared/common/attachments/attachments.component';

/**
 * The CVs of one applicant (legacy Applicant.CVInfo grid): a grid of CVs (CV name, job title, upload date),
 * and below it the CV picked from the grid -- its own fields, its files and its four child tabs.
 */
@Component({
    selector: 'applicant-cv',
    templateUrl: './applicant-cv.component.html',
    imports: [
        DateInputDirective,
        FormsModule,
        ButtonBusyDirective,
        BusyIfDirective,
        LocalizePipe,
        LuxonFormatPipe,
        PermissionPipe,
        TabsetComponent,
        TabDirective,
        CvQualificationsComponent,
        CvWorkExpsComponent,
        CvSkillsComponent,
        CvLanguagesComponent,
        AttachmentsComponent,
    ],
})
export class ApplicantCvComponent extends AppComponentBase {
    private _service = inject(ApplicantCVsServiceProxy);
    private _jobTitlesService = inject(JobTitlesServiceProxy);

    readonly applicantId = input<number>();

    readonly loading = signal<boolean>(false);
    readonly saving = signal<boolean>(false);
    readonly cvs = signal<ApplicantCVDto[]>([]);
    /** The CV open below the grid: one picked from it, or a new one not saved yet. */
    readonly record = signal<CreateOrEditApplicantCVDto | undefined>(undefined);

    readonly jobTitles = signal<SimpleLookupDto[]>([]);

    constructor() {
        super();
        effect(() => {
            if (this.applicantId()) {
                this.record.set(undefined);
                this.loadCvs();
            }
        });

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
    }

    /**
     * Loads the grid. With `openNewest`, the CV with the highest id is opened afterwards -- the one just
     * created (saving returns nothing, so its id is only known from the list). Otherwise the first CV is
     * opened when none is open yet, so an applicant with one CV shows it straight away.
     */
    private loadCvs(openNewest = false): void {
        this.loading.set(true);
        this._service
            .getAll(
                new GetAllApplicantCVsInput({
                    applicantId: this.applicantId(),
                    maxResultCount: 1000,
                    skipCount: 0,
                    sorting: undefined,
                })
            )
            .pipe(finalize(() => this.loading.set(false)))
            .subscribe((result) => {
                const items = result.items ?? [];
                this.cvs.set(items);
                if (!items.length) {
                    return;
                }
                if (openNewest) {
                    this.openCv(items.reduce((newest, cv) => (cv.id > newest.id ? cv : newest)).id);
                } else if (!this.record()) {
                    this.openCv(items[0].id);
                }
            });
    }

    openCv(id: number): void {
        this._service.getApplicantCVForEdit(id).subscribe((edit) => this.record.set(edit.applicantCV));
    }

    createCv(): void {
        const record = new CreateOrEditApplicantCVDto();
        record.applicantId = this.applicantId();
        record.uploadDate = DateTime.now().startOf('day');
        this.record.set(record);
    }

    deleteCv(cv: ApplicantCVDto): void {
        this.message.confirm(this.l('AreYouSure'), this.l('AreYouSure'), (isConfirmed) => {
            if (isConfirmed) {
                this._service.delete(cv.id).subscribe(() => {
                    if (this.record()?.id === cv.id) {
                        this.record.set(undefined);
                    }
                    this.loadCvs();
                    this.notify.success(this.l('SuccessfullyDeleted'));
                });
            }
        });
    }

    /** Whether the open CV may be saved: creating needs Create, changing needs Edit. */
    canSave(): boolean {
        return this.permission.isGranted(
            this.record()?.id ? 'Pages.Recruitment.ApplicantCVs.Edit' : 'Pages.Recruitment.ApplicantCVs.Create'
        );
    }

    save(): void {
        const isNew = !this.record().id;
        this.saving.set(true);
        this._service
            .createOrEdit(this.record())
            .pipe(finalize(() => this.saving.set(false)))
            .subscribe(() => {
                this.notify.info(this.l('SavedSuccessfully'));
                this.loadCvs(isNew);
            });
    }

    updateField(field: keyof CreateOrEditApplicantCVDto, value: any): void {
        const current = this.record();
        (current as any)[field] = value;
        const next = new CreateOrEditApplicantCVDto();
        Object.assign(next, current);
        this.record.set(next);
    }

    updateDateField(field: 'uploadDate', value: string): void {
        this.updateField(field, value ? DateTime.fromISO(value) : (undefined as any));
    }
}
