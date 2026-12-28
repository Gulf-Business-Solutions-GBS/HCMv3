import { Component, OnInit, inject, viewChild, signal } from '@angular/core';
import { appModuleAnimation } from '@shared/animations/routerTransition';
import { AppComponentBase } from '@shared/common/app-component-base';
import {
    GetAllTravelCancellationRequestsInput,
    RequestStatus,
    TravelCancellationRequestDto,
    TravelCancellationRequestsServiceProxy,
} from '@shared/service-proxies/service-proxies';
import { Table, TableModule } from 'primeng/table';
import { Paginator, PaginatorModule } from 'primeng/paginator';
import { LazyLoadEvent, MenuItem } from 'primeng/api';
import { TieredMenu } from 'primeng/tieredmenu';
import { Tooltip } from 'primeng/tooltip';
import { FormsModule } from '@angular/forms';
import { finalize } from 'rxjs/operators';
import { CreateOrEditTravelCancellationRequestModalComponent } from './create-or-edit-travel-cancellation-request-modal.component';
import { SubHeaderComponent } from '@app/shared/common/sub-header/sub-header.component';
import { BusyIfDirective } from '@shared/utils/busy-if.directive';
import { LocalizePipe } from '@shared/common/pipes/localize.pipe';
import { PermissionPipe } from '@shared/common/pipes/permission.pipe';
import { PermissionAnyPipe } from '@shared/common/pipes/permission-any.pipe';
import { LuxonFormatPipe } from '@shared/utils/luxon-format.pipe';
import { RowActionsComponent } from '@app/shared/common/row-actions/row-actions.component';

/**
 * Travel Cancellation Requests (legacy HRMS Workflow > General > "Travel Desk Cancellation Request").
 * Approving a request removes the trip with its legs and cost lines.
 */
@Component({
    templateUrl: './travel-cancellation-requests.component.html',
    animations: [appModuleAnimation()],
    imports: [
        RowActionsComponent,
        SubHeaderComponent,
        BusyIfDirective,
        FormsModule,
        TableModule,
        PaginatorModule,
        TieredMenu,
        Tooltip,
        CreateOrEditTravelCancellationRequestModalComponent,
        LocalizePipe,
        PermissionPipe,
        PermissionAnyPipe,
        LuxonFormatPipe,
    ],
})
export class TravelCancellationRequestsComponent extends AppComponentBase implements OnInit {
    private _service = inject(TravelCancellationRequestsServiceProxy);

    readonly createOrEditModal = viewChild<CreateOrEditTravelCancellationRequestModalComponent>('createOrEditModal');
    readonly dataTable = viewChild<Table>('dataTable');
    readonly paginator = viewChild<Paginator>('paginator');

    readonly activeMenuItems = signal<MenuItem[]>([]);

    ngOnInit(): void {
        // Intentionally empty: the PrimeNG table's (onLazyLoad) triggers the first load.
    }

    getTravelCancellationRequests(event?: LazyLoadEvent): void {
        if (this.primengTableHelper.shouldResetPaging(event)) {
            this.paginator().changePage(0);
            return;
        }

        this.primengTableHelper.showLoadingIndicator();

        this._service
            .getAll(
                new GetAllTravelCancellationRequestsInput({
                    employeeId: undefined,
                    sorting: this.primengTableHelper.getSorting(this.dataTable()),
                    maxResultCount: this.primengTableHelper.getMaxResultCount(this.paginator(), event),
                    skipCount: this.primengTableHelper.getSkipCount(this.paginator(), event),
                })
            )
            .pipe(finalize(() => this.primengTableHelper.hideLoadingIndicator()))
            .subscribe((result) => {
                this.primengTableHelper.totalRecordsCount.set(result.totalCount);
                this.primengTableHelper.records.set(result.items);
                this.primengTableHelper.hideLoadingIndicator();
            });
    }

    reloadPage(): void {
        const rows = this.paginator().rows || this.primengTableHelper.defaultRecordsCountPerPage;
        this.getTravelCancellationRequests({ first: this.paginator().getPage() * rows, rows } as LazyLoadEvent);
    }

    createTravelCancellationRequest(): void {
        this.createOrEditModal().show();
    }

    /** No status means the request was not routed and is in effect. */
    requestStatusLabel(value: RequestStatus | undefined): string {
        return value === undefined || value === null
            ? this.l('RequestStatusApproved')
            : this.l('RequestStatus' + RequestStatus[value]);
    }

    /** In effect: the trip is gone and the request stays as the record of it. */
    isInEffect(record: TravelCancellationRequestDto): boolean {
        return (
            record.workflowStatus === undefined ||
            record.workflowStatus === null ||
            record.workflowStatus === RequestStatus.Approved ||
            record.workflowStatus === RequestStatus.Closed
        );
    }

    showMenu(event: Event, record: TravelCancellationRequestDto, menu: any): void {
        this.activeMenuItems.set(this.getMenuItems(record));
        menu.toggle(event);
    }

    getMenuItems(record: TravelCancellationRequestDto): MenuItem[] {
        const items: MenuItem[] = [];

        if (this.permission.isGranted('Pages.TravelManagement.TravelCancellationRequests.Edit')) {
            items.push({
                label: this.l('Edit'),
                icon: 'pi pi-pencil',
                command: () => this.createOrEditModal().show(record.id),
            });
        }

        if (
            this.permission.isGranted('Pages.TravelManagement.TravelCancellationRequests.Delete') &&
            !this.isInEffect(record)
        ) {
            items.push({
                label: this.l('Delete'),
                icon: 'pi pi-trash',
                command: () => this.deleteTravelCancellationRequest(record),
            });
        }

        return items;
    }

    deleteTravelCancellationRequest(record: TravelCancellationRequestDto): void {
        this.message.confirm(
            this.l('SimpleLookupDeleteWarningMessage', record.travelCode),
            this.l('AreYouSure'),
            (isConfirmed) => {
                if (isConfirmed) {
                    this._service.delete(record.id).subscribe(() => {
                        this.reloadPage();
                        this.notify.success(this.l('SuccessfullyDeleted'));
                    });
                }
            }
        );
    }
}
