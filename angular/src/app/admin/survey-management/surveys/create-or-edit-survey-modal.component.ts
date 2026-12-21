import { Component, computed, inject, output, signal, viewChild } from '@angular/core';
import { AppComponentBase } from '@shared/common/app-component-base';
import {
    CreateOrEditSurveyDetailDto,
    CreateOrEditSurveyDto,
    QuestionType,
    SurveysServiceProxy,
} from '@shared/service-proxies/service-proxies';
import { ModalDirective } from 'ngx-bootstrap/modal';
import { finalize } from 'rxjs/operators';
import { AppBsModalDirective } from '../../../../shared/common/appBsModal/app-bs-modal.directive';
import { FormsModule } from '@angular/forms';
import { ValidationMessagesComponent } from '../../../../shared/utils/validation-messages.component';
import { ButtonBusyDirective } from '../../../../shared/utils/button-busy.directive';
import { LocalizePipe } from '@shared/common/pipes/localize.pipe';
import { DateTime } from 'luxon';
import { DateInputDirective } from '@shared/common/dates/date-input.directive';

@Component({
    selector: 'createOrEditSurveyModal',
    templateUrl: './create-or-edit-survey-modal.component.html',
    imports: [
        DateInputDirective,
        AppBsModalDirective,
        FormsModule,
        ValidationMessagesComponent,
        ButtonBusyDirective,
        LocalizePipe,
    ],
})
export class CreateOrEditSurveyModalComponent extends AppComponentBase {
    private _surveysService = inject(SurveysServiceProxy);

    readonly modal = viewChild<ModalDirective>('createOrEditModal');
    readonly modalSave = output<void>();

    readonly active = signal<boolean>(false);
    readonly saving = signal<boolean>(false);
    readonly survey = signal<CreateOrEditSurveyDto>(new CreateOrEditSurveyDto());

    /** The questions of this survey, edited in the grid and saved with it (legacy Survey Detail list). */
    readonly questions = computed(() => this.survey().questions ?? []);

    readonly questionTypes = [
        { value: QuestionType.TextBox, name: 'TextBox' },
        { value: QuestionType.RadioList, name: 'RadioList' },
        { value: QuestionType.CheckboxList, name: 'CheckboxList' },
    ];

    show(surveyId?: number): void {
        this.active.set(true);

        if (!surveyId) {
            // Legacy parity: a new survey starts and ends today.
            const today = DateTime.fromISO(DateTime.now().toISODate());
            const survey = new CreateOrEditSurveyDto();
            survey.startDate = today;
            survey.endDate = today;
            survey.questions = [];
            this.survey.set(survey);
            this.modal().show();
        } else {
            this._surveysService.getSurveyForEdit(surveyId).subscribe((result) => {
                this.survey.set(result.survey);
                this.modal().show();
            });
        }
    }

    onShown(): void {
        document.getElementById('Survey_NameEn')?.focus();
    }

    save(): void {
        this.saving.set(true);
        this._surveysService
            .createOrEdit(this.survey())
            .pipe(finalize(() => this.saving.set(false)))
            .subscribe(() => {
                this.notify.info(this.l('SavedSuccessfully'));
                this.close();
                this.modalSave.emit();
            });
    }

    /** Legacy parity: leaving the English name fills a blank Arabic name with it. */
    defaultNameAr(): void {
        const survey = this.survey();
        if (survey.nameEn && !survey.nameAr) {
            this.updateField('nameAr', survey.nameEn);
        }
    }

    /** Legacy parity: a new question is a Text Box; Order No 0 is numbered on save. */
    addQuestion(): void {
        const row = new CreateOrEditSurveyDetailDto();
        row.surveyId = this.survey().id ?? 0;
        row.orderNo = 0;
        row.questionType = QuestionType.TextBox;
        this.updateField('questions', [...this.questions(), row]);
    }

    removeQuestion(index: number): void {
        this.updateField(
            'questions',
            this.questions().filter((_, i) => i !== index)
        );
    }

    updateQuestion(index: number, field: keyof CreateOrEditSurveyDetailDto, value: any): void {
        const rows = [...this.questions()];
        const row = new CreateOrEditSurveyDetailDto();
        Object.assign(row, rows[index]);
        (row as any)[field] = value;
        rows[index] = row;
        this.updateField('questions', rows);
    }

    /** Legacy parity: Options are mandatory for Radio List and Checkbox List questions. */
    optionsRequired(row: CreateOrEditSurveyDetailDto): boolean {
        return row.questionType === QuestionType.RadioList || row.questionType === QuestionType.CheckboxList;
    }

    close(): void {
        this.active.set(false);
        this.modal().hide();
    }

    updateField(field: keyof CreateOrEditSurveyDto, value: any): void {
        const current = this.survey();
        (current as any)[field] = value;
        const next = new CreateOrEditSurveyDto();
        Object.assign(next, current);
        this.survey.set(next);
    }

    updateDateField(field: keyof CreateOrEditSurveyDto, value: string): void {
        const current = this.survey();
        (current as any)[field] = value ? DateTime.fromISO(value) : (undefined as any);
        const next = new CreateOrEditSurveyDto();
        Object.assign(next, current);
        this.survey.set(next);
    }
}
