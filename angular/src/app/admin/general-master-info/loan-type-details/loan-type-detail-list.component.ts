import { Component, effect, inject, input, signal, viewChild } from '@angular/core';
import { AppComponentBase } from '@shared/common/app-component-base';
import {
    GetAllLoanTypeDetailsInput,
    LoanTypeDetailDto,
    LoanTypeDetailsServiceProxy,
} from '@shared/service-proxies/service-proxies';
import { TableModule } from 'primeng/table';
import { finalize } from 'rxjs/operators';
import { BusyIfDirective } from '@shared/utils/busy-if.directive';
import { LocalizePipe } from '@shared/common/pipes/localize.pipe';
import { PermissionPipe } from '@shared/common/pipes/permission.pipe';
import { CreateOrEditLoanTypeDetailModalComponent } from './create-or-edit-loan-type-detail-modal.component';

/**
 * A loan type's details (the wage types a Variable loan's percentage is taken of), listed under the loan type on its
 * own form -- legacy (LHRMS) showed its aggregated Loan Type Detail collection there, not as a menu screen.
 *
 * Must not be placed inside another form: the dialog it opens carries a form of its own.
 */
@Component({
    selector: 'loanTypeDetailList',
    templateUrl: './loan-type-detail-list.component.html',
    imports: [BusyIfDirective, TableModule, LocalizePipe, PermissionPipe, CreateOrEditLoanTypeDetailModalComponent],
})
export class LoanTypeDetailListComponent extends AppComponentBase {
    private _service = inject(LoanTypeDetailsServiceProxy);

    readonly loanTypeId = input<number>();

    /**
     * For a loan type not saved yet: saves it and gives its id, or undefined if it could not be saved. Called when
     * "Create new" is pressed on a new loan type, as legacy let detail rows be added before the loan type was saved.
     */
    readonly ensureLoanType = input<() => Promise<number | undefined>>();

    readonly detailModal = viewChild<CreateOrEditLoanTypeDetailModalComponent>('detailModal');

    readonly details = signal<LoanTypeDetailDto[]>([]);
    readonly loading = signal<boolean>(false);

    constructor() {
        super();
        effect(() => {
            if (this.loanTypeId()) {
                this.load();
            } else {
                this.details.set([]);
            }
        });
    }

    load(): void {
        const loanTypeId = this.loanTypeId();
        if (!loanTypeId) {
            return;
        }

        this.loading.set(true);
        this._service
            .getAll(
                new GetAllLoanTypeDetailsInput({
                    loanTypeId,
                    sorting: undefined,
                    maxResultCount: 1000,
                    skipCount: 0,
                })
            )
            .pipe(finalize(() => this.loading.set(false)))
            .subscribe((result) => this.details.set(result.items));
    }

    async create(): Promise<void> {
        const loanTypeId = this.loanTypeId() ?? (await this.ensureLoanType()?.());
        if (loanTypeId) {
            this.detailModal()?.show(undefined, loanTypeId);
        }
    }

    edit(record: LoanTypeDetailDto): void {
        this.detailModal()?.show(record.id, this.loanTypeId());
    }

    delete(record: LoanTypeDetailDto): void {
        this.message.confirm(this.l('LoanTypeDetailDeleteWarningMessage'), this.l('AreYouSure'), (isConfirmed) => {
            if (isConfirmed) {
                this._service.delete(record.id).subscribe(() => {
                    this.notify.success(this.l('SuccessfullyDeleted'));
                    this.load();
                });
            }
        });
    }
}
