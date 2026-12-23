import { Component, inject, output, signal, viewChild } from '@angular/core';
import { AppComponentBase } from '@shared/common/app-component-base';
import {
    LoanTypesServiceProxy,
    CreateOrEditLoanTypeDto,
    LoanDeductionWageTypeDto,
} from '@shared/service-proxies/service-proxies';
import { ModalDirective } from 'ngx-bootstrap/modal';
import { finalize } from 'rxjs/operators';
import { AppBsModalDirective } from '../../../../shared/common/appBsModal/app-bs-modal.directive';
import { FormsModule, NgForm } from '@angular/forms';
import { ValidationMessagesComponent } from '../../../../shared/utils/validation-messages.component';
import { ButtonBusyDirective } from '../../../../shared/utils/button-busy.directive';
import { LocalizePipe } from '@shared/common/pipes/localize.pipe';
import { LoanTypeDetailListComponent } from '../loan-type-details/loan-type-detail-list.component';
import { NameArFromNameEnDirective } from '@shared/utils/name-ar-from-name-en.directive';

@Component({
    selector: 'createOrEditLoanTypeModal',
    templateUrl: './create-or-edit-loan-type-modal.component.html',
    imports: [
        NameArFromNameEnDirective,
        AppBsModalDirective,
        FormsModule,
        ValidationMessagesComponent,
        ButtonBusyDirective,
        LocalizePipe,
        LoanTypeDetailListComponent,
    ],
})
export class CreateOrEditLoanTypeModalComponent extends AppComponentBase {
    private _loanTypeService = inject(LoanTypesServiceProxy);

    readonly modal = viewChild<ModalDirective>('createOrEditModal');
    readonly loanTypeForm = viewChild<NgForm>('loanTypeForm');
    readonly modalSave = output<void>();

    /** Set once a new loan type was saved from its details tab, so the list behind refreshes even on Cancel. */
    private savedFromDetails = false;

    readonly active = signal<boolean>(false);
    readonly saving = signal<boolean>(false);
    readonly loanType = signal<CreateOrEditLoanTypeDto>(new CreateOrEditLoanTypeDto());
    readonly wageTypes = signal<LoanDeductionWageTypeDto[]>([]);

    show(loanTypeId?: number): void {
        this.active.set(true);
        this.savedFromDetails = false;

        if (!loanTypeId) {
            this.loanType.set(new CreateOrEditLoanTypeDto());
            this.loadWageTypes(undefined);
            this.modal().show();
        } else {
            this._loanTypeService.getLoanTypeForEdit(loanTypeId).subscribe((result) => {
                this.loanType.set(result.loanType);
                this.loadWageTypes(result.loanType.wageTypeId);
                this.modal().show();
            });
        }
    }

    /** The deduction wage types legacy offered; the loan type's current one is always listed. */
    private loadWageTypes(currentWageTypeId: number | undefined): void {
        this._loanTypeService
            .getDeductionWageTypes(currentWageTypeId)
            .subscribe((result) => this.wageTypes.set(result.items));
    }

    onShown(): void {
        document.getElementById('LoanType_NameEn')?.focus();
    }

    save(): void {
        this.saving.set(true);
        this._loanTypeService
            .createOrEdit(this.loanType())
            .pipe(finalize(() => this.saving.set(false)))
            .subscribe(() => {
                this.notify.info(this.l('SavedSuccessfully'));
                this.savedFromDetails = false;
                this.close();
                this.modalSave.emit();
            });
    }

    /**
     * Saves a new loan type so its details tab can add a row under it, and keeps the dialog open on the saved loan
     * type. Undefined when the form is incomplete (it says so) or the save fails (the server's message is shown).
     */
    readonly saveForDetails = (): Promise<number | undefined> => {
        const form = this.loanTypeForm();
        if (form && !form.valid) {
            form.control.markAllAsTouched();
            this.notify.warn(this.l('InvalidFormMessage'));
            return Promise.resolve(undefined);
        }

        this.saving.set(true);
        return new Promise((resolve) => {
            this._loanTypeService
                .createOrEdit(this.loanType())
                .pipe(finalize(() => this.saving.set(false)))
                .subscribe({
                    next: (id) => {
                        this.notify.info(this.l('SavedSuccessfully'));
                        this.updateField('id', id);
                        this.savedFromDetails = true;
                        resolve(id);
                    },
                    error: () => resolve(undefined),
                });
        });
    };

    close(): void {
        this.active.set(false);
        this.modal().hide();

        // A loan type saved from its details tab is already stored even if the dialog is then cancelled.
        if (this.savedFromDetails) {
            this.savedFromDetails = false;
            this.modalSave.emit();
        }
    }

    // Signal-friendly field updaters (keep template bindings immutable).
    updateField(field: keyof CreateOrEditLoanTypeDto, value: any): void {
        const current = this.loanType();
        (current as any)[field] = value;
        const next = new CreateOrEditLoanTypeDto();
        Object.assign(next, current);
        this.loanType.set(next);
    }
}
