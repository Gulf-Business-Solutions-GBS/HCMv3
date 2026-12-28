import { Component, inject, input, signal, viewChild } from '@angular/core';
import { AppComponentBase } from '@shared/common/app-component-base';
import {
    GetAllOvertimeTypeDetailsInput,
    OvertimeRateType,
    OvertimeTypeDetailDto,
    OvertimeTypeDetailsServiceProxy,
} from '@shared/service-proxies/service-proxies';
import { LazyLoadEvent, MenuItem } from 'primeng/api';
import { Paginator, PaginatorModule } from 'primeng/paginator';
import { Table, TableModule } from 'primeng/table';
import { TieredMenu } from 'primeng/tieredmenu';
import { finalize } from 'rxjs/operators';
import { BusyIfDirective } from '@shared/utils/busy-if.directive';
import { LocalizePipe } from '@shared/common/pipes/localize.pipe';
import { PermissionPipe } from '@shared/common/pipes/permission.pipe';
import { PermissionAnyPipe } from '@shared/common/pipes/permission-any.pipe';
import { LuxonFormatPipe } from '@shared/utils/luxon-format.pipe';
import { CreateOrEditOvertimeTypeDetailModalComponent } from '../overtime-type-details/create-or-edit-overtime-type-detail-modal.component';
import { RowActionsComponent } from '@app/shared/common/row-actions/row-actions.component';

/**
 * Detail tab of the Overtime Type page: its dated rate rows (Start Date, End Date, Rate Type, Rate), as LHRMS
 * showed OvertimeTypeDetail inside its OvertimeType rather than as a menu of its own.
 */
@Component({
    selector: 'overtimeTypeDetailsTab',
    templateUrl: './overtime-type-details-tab.component.html',
    imports: [
        RowActionsComponent,
        BusyIfDirective,
        TableModule,
        PaginatorModule,
        TieredMenu,
        CreateOrEditOvertimeTypeDetailModalComponent,
        LocalizePipe,
        PermissionPipe,
        PermissionAnyPipe,
        LuxonFormatPipe,
    ],
})
export class OvertimeTypeDetailsTabComponent extends AppComponentBase {
    private _overtimeTypeDetailsService = inject(OvertimeTypeDetailsServiceProxy);

    readonly overtimeTypeId = input.required<number>();

    readonly createOrEditModal = viewChild<CreateOrEditOvertimeTypeDetailModalComponent>('createOrEditModal');
    readonly dataTable = viewChild<Table>('dataTable');
    readonly paginator = viewChild<Paginator>('paginator');

    readonly activeMenuItems = signal<MenuItem[]>([]);

    // No ngOnInit load: the PrimeNG table's (onLazyLoad) triggers the first getRecords().
    getRecords(event?: LazyLoadEvent): void {
        if (this.primengTableHelper.shouldResetPaging(event)) {
            this.paginator().changePage(0);
            return;
        }

        this.primengTableHelper.showLoadingIndicator();

        this._overtimeTypeDetailsService
            .getAll(
                new GetAllOvertimeTypeDetailsInput({
                    overtimeTypeId: this.overtimeTypeId(),
                    // Latest period first unless the user sorts otherwise.
                    sorting: this.primengTableHelper.getSorting(this.dataTable()) || 'startDate DESC',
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

    rateTypeName(rateType: OvertimeRateType): string {
        return this.l(rateType === OvertimeRateType.Fixed ? 'Fixed' : 'Actual');
    }

    reloadPage(): void {
        const rows = this.paginator().rows || this.primengTableHelper.defaultRecordsCountPerPage;
        this.getRecords({ first: this.paginator().getPage() * rows, rows } as LazyLoadEvent);
    }

    createRecord(): void {
        this.createOrEditModal().show(undefined, this.overtimeTypeId());
    }

    showMenu(event: Event, record: OvertimeTypeDetailDto, menu: any): void {
        this.activeMenuItems.set(this.getMenuItems(record));
        menu.toggle(event);
    }

    getMenuItems(record: OvertimeTypeDetailDto): MenuItem[] {
        const items: MenuItem[] = [];

        if (this.permission.isGranted('Pages.GeneralMasterInfo.OvertimeTypeDetails.Edit')) {
            items.push({
                label: this.l('Edit'),
                icon: 'pi pi-pencil',
                command: () => this.createOrEditModal().show(record.id, this.overtimeTypeId()),
            });
        }

        if (this.permission.isGranted('Pages.GeneralMasterInfo.OvertimeTypeDetails.Delete')) {
            items.push({
                label: this.l('Delete'),
                icon: 'pi pi-trash',
                command: () => this.deleteRecord(record),
            });
        }

        return items;
    }

    deleteRecord(record: OvertimeTypeDetailDto): void {
        this.message.confirm(this.l('OvertimeTypeDetailDeleteWarningMessage'), this.l('AreYouSure'), (isConfirmed) => {
            if (isConfirmed) {
                this._overtimeTypeDetailsService.delete(record.id).subscribe(() => {
                    this.reloadPage();
                    this.notify.success(this.l('SuccessfullyDeleted'));
                });
            }
        });
    }
}
