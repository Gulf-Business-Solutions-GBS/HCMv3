import { Component, effect, inject, input, signal, viewChild } from '@angular/core';
import { AppComponentBase } from '@shared/common/app-component-base';
import {
    DutyPeriodDetailDto,
    DutyPeriodDetailsServiceProxy,
    GetAllDutyPeriodDetailsInput,
} from '@shared/service-proxies/service-proxies';
import { TableModule } from 'primeng/table';
import { finalize } from 'rxjs/operators';
import { BusyIfDirective } from '@shared/utils/busy-if.directive';
import { LocalizePipe } from '@shared/common/pipes/localize.pipe';
import { PermissionPipe } from '@shared/common/pipes/permission.pipe';
import { PermissionAnyPipe } from '@shared/common/pipes/permission-any.pipe';
import { CreateOrEditDutyPeriodDetailModalComponent } from '../duty-period-details/create-or-edit-duty-period-detail-modal.component';

/**
 * The "Duty Period Details" week rows under a Duty Period, as on the legacy (LHRMS) Duty Period form when roster
 * duty is enabled: Week, Day 1 Duty .. Day 7 Duty. Legacy showed this aggregated collection on the duty period's
 * own form, not as a menu screen.
 *
 * Must not be placed inside another form: the dialog it opens carries a form of its own.
 */
@Component({
    selector: 'dutyPeriodDetailsGrid',
    templateUrl: './duty-period-details-grid.component.html',
    imports: [
        BusyIfDirective,
        TableModule,
        LocalizePipe,
        PermissionPipe,
        PermissionAnyPipe,
        CreateOrEditDutyPeriodDetailModalComponent,
    ],
})
export class DutyPeriodDetailsGridComponent extends AppComponentBase {
    private _detailsService = inject(DutyPeriodDetailsServiceProxy);

    readonly dutyPeriodId = input<number>();

    /**
     * For a duty period not saved yet: saves it and gives its id, or undefined if it could not be saved. Called when
     * "Create new" is pressed on a new duty period, as legacy let week rows be added before the record was saved.
     */
    readonly ensureDutyPeriod = input<() => Promise<number | undefined>>();

    readonly detailModal = viewChild<CreateOrEditDutyPeriodDetailModalComponent>('detailModal');

    readonly loading = signal<boolean>(false);
    readonly details = signal<DutyPeriodDetailDto[]>([]);

    constructor() {
        super();

        effect(() => {
            if (this.dutyPeriodId()) {
                this.loadDetails();
            } else {
                this.details.set([]);
            }
        });
    }

    loadDetails(): void {
        const dutyPeriodId = this.dutyPeriodId();
        if (!dutyPeriodId) {
            return;
        }

        this.loading.set(true);
        this._detailsService
            .getAll(
                new GetAllDutyPeriodDetailsInput({
                    dutyPeriodId,
                    sorting: 'week ASC',
                    maxResultCount: 1000,
                    skipCount: 0,
                })
            )
            .pipe(finalize(() => this.loading.set(false)))
            .subscribe((result) => this.details.set(result.items));
    }

    /** Adds a week row, saving a new duty period first so the row has a record to sit under. */
    async create(): Promise<void> {
        const dutyPeriodId = this.dutyPeriodId() ?? (await this.ensureDutyPeriod()?.());
        if (!dutyPeriodId) {
            return;
        }

        // The next week number is offered: the server wants the weeks numbered 1..N without a gap.
        this.detailModal()?.show(undefined, dutyPeriodId, this.details().length + 1);
    }

    edit(record: DutyPeriodDetailDto): void {
        this.detailModal()?.show(record.id, this.dutyPeriodId());
    }

    delete(record: DutyPeriodDetailDto): void {
        this.message.confirm(
            this.l('SimpleLookupDeleteWarningMessage', `${this.l('Week')} ${record.week}`),
            this.l('AreYouSure'),
            (isConfirmed) => {
                if (isConfirmed) {
                    this._detailsService.delete(record.id).subscribe(() => {
                        this.notify.success(this.l('SuccessfullyDeleted'));
                        this.loadDetails();
                    });
                }
            }
        );
    }
}
