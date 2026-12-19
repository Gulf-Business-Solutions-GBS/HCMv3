import { Component, computed, inject, output, signal, viewChild } from '@angular/core';
import { AppComponentBase } from '@shared/common/app-component-base';
import {
    ApplicantCVDto,
    ApplicantCVsServiceProxy,
    AppStatus,
    ApplicationStatusesServiceProxy,
    CreateOrEditApplicationStatusDto,
    GetAllApplicantCVsInput,
    GetAllVacanciesInput,
    VacanciesServiceProxy,
    VacancyDto,
} from '@shared/service-proxies/service-proxies';
import { ModalDirective } from 'ngx-bootstrap/modal';
import { finalize } from 'rxjs/operators';
import { AppBsModalDirective } from '@shared/common/appBsModal/app-bs-modal.directive';
import { FormsModule } from '@angular/forms';
import { ValidationMessagesComponent } from '@shared/utils/validation-messages.component';
import { ButtonBusyDirective } from '@shared/utils/button-busy.directive';
import { LocalizePipe } from '@shared/common/pipes/localize.pipe';
import { APP_STATUS_OPTIONS } from './application-status-detail/app-status-names';

@Component({
    selector: 'createOrEditApplicationStatusModal',
    templateUrl: './create-or-edit-application-status-modal.component.html',
    imports: [AppBsModalDirective, FormsModule, ValidationMessagesComponent, ButtonBusyDirective, LocalizePipe],
})
export class CreateOrEditApplicationStatusModalComponent extends AppComponentBase {
    private _service = inject(ApplicationStatusesServiceProxy);
    private _vacanciesService = inject(VacanciesServiceProxy);
    private _applicantCVsService = inject(ApplicantCVsServiceProxy);

    readonly modal = viewChild<ModalDirective>('createOrEditModal');
    readonly modalSave = output<void>();

    readonly active = signal<boolean>(false);
    readonly saving = signal<boolean>(false);
    readonly record = signal<CreateOrEditApplicationStatusDto>(new CreateOrEditApplicationStatusDto());

    readonly vacancies = signal<VacancyDto[]>([]);
    readonly applicantCVs = signal<ApplicantCVDto[]>([]);

    /** All legacy statuses, in legacy (pipeline) order. */
    readonly appStatuses = APP_STATUS_OPTIONS;

    /** Legacy display-only "Applicant FullNameEn": follows the chosen CV. */
    readonly applicantFullName = computed(() => {
        const cvId = this.record().applicantCVId;
        return this.applicantCVs().find((c) => c.id === cvId)?.applicantFullNameEn ?? '';
    });

    show(id?: number): void {
        this.active.set(true);
        this.loadLookups();

        if (!id) {
            const record = new CreateOrEditApplicationStatusDto();
            record.appStatus = AppStatus.Applied;
            this.record.set(record);
            this.modal().show();
        } else {
            this._service.getApplicationStatusForEdit(id).subscribe((result) => {
                this.record.set(result.applicationStatus);
                this.modal().show();
            });
        }
    }

    private loadLookups(): void {
        this._vacanciesService
            .getAll(
                new GetAllVacanciesInput({ maxResultCount: 1000, skipCount: 0, sorting: undefined, filter: undefined })
            )
            .subscribe((result) => this.vacancies.set(result.items));

        this._applicantCVsService
            .getAll(
                new GetAllApplicantCVsInput({
                    maxResultCount: 1000,
                    skipCount: 0,
                    sorting: undefined,
                    applicantId: undefined,
                })
            )
            .subscribe((result) => this.applicantCVs.set(result.items));
    }

    onShown(): void {
        document.getElementById('ApplicationStatus_VacancyId')?.focus();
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

    updateField(field: keyof CreateOrEditApplicationStatusDto, value: any): void {
        const current = this.record();
        (current as any)[field] = value;
        const next = new CreateOrEditApplicationStatusDto();
        Object.assign(next, current);
        this.record.set(next);
    }
}
