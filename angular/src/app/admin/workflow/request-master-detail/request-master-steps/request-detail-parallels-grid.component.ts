import { Component, effect, inject, input, output, signal } from '@angular/core';
import { AppComponentBase } from '@shared/common/app-component-base';
import {
    GetAllRequestDetailParallelsInput,
    RequestDetailParallelDto,
    RequestDetailParallelsServiceProxy,
} from '@shared/service-proxies/service-proxies';
import { finalize } from 'rxjs/operators';
import { BusyIfDirective } from '@shared/utils/busy-if.directive';
import { LocalizePipe } from '@shared/common/pipes/localize.pipe';
import { PermissionPipe } from '@shared/common/pipes/permission.pipe';

/**
 * The parallel approvers of one step, as a list under the step's own fields -- where LHRMS shows them
 * (RequestDetail_DetailView, RequestDetailParallel_Group).
 *
 * <p>A list only. Adding or editing a row opens the parallel approver's own dialog, which the step dialog
 * hosts: this list sits inside the step's form, and a second form inside it would submit both.</p>
 *
 * <p>A parallel approver belongs to a saved step, so the list is only shown for one.</p>
 */
@Component({
    selector: 'request-detail-parallels-grid',
    templateUrl: './request-detail-parallels-grid.component.html',
    imports: [BusyIfDirective, LocalizePipe, PermissionPipe],
})
export class RequestDetailParallelsGridComponent extends AppComponentBase {
    private _service = inject(RequestDetailParallelsServiceProxy);

    readonly requestDetailId = input.required<number>();

    /** Add was pressed: the host opens the parallel approver dialog for this step. */
    readonly addRequested = output<void>();

    /** Edit was pressed on a row: the host opens the dialog for that row's id. */
    readonly editRequested = output<number>();

    readonly records = signal<RequestDetailParallelDto[]>([]);
    readonly loading = signal<boolean>(false);

    constructor() {
        super();

        effect(() => {
            if (this.requestDetailId()) {
                this.load();
            }
        });
    }

    load(): void {
        this.loading.set(true);
        this._service
            .getAll(
                new GetAllRequestDetailParallelsInput({
                    requestDetailId: this.requestDetailId(),
                    sorting: undefined,
                    maxResultCount: 1000,
                    skipCount: 0,
                })
            )
            .pipe(finalize(() => this.loading.set(false)))
            .subscribe((result) => this.records.set(result.items));
    }

    remove(record: RequestDetailParallelDto): void {
        this.message.confirm(this.l('AreYouSure'), this.l('AreYouSure'), (isConfirmed) => {
            if (isConfirmed) {
                this._service.delete(record.id).subscribe(() => {
                    this.notify.success(this.l('SuccessfullyDeleted'));
                    this.load();
                });
            }
        });
    }
}
