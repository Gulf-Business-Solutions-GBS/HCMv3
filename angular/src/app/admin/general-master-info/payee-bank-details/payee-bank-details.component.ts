import { Component, inject, input, signal, viewChild } from '@angular/core';
import { AppComponentBase } from '@shared/common/app-component-base';
import {
    PayeeBankDetailDto,
    PayeeBankDetailsServiceProxy,
    GetAllPayeeBankDetailsInput,
} from '@shared/service-proxies/service-proxies';
import { Table, TableModule } from 'primeng/table';
import { Paginator, PaginatorModule } from 'primeng/paginator';
import { LazyLoadEvent } from 'primeng/api';
import { TieredMenu } from 'primeng/tieredmenu';
import { MenuItem } from 'primeng/api';
import { Tooltip } from 'primeng/tooltip';
import { finalize } from 'rxjs/operators';
import { CreateOrEditPayeeBankDetailModalComponent } from './create-or-edit-payee-bank-detail-modal.component';
import { BusyIfDirective } from '../../../../shared/utils/busy-if.directive';
import { LocalizePipe } from '@shared/common/pipes/localize.pipe';
import { PermissionPipe } from '@shared/common/pipes/permission.pipe';
import { PermissionAnyPipe } from '@shared/common/pipes/permission-any.pipe';
import { RowActionsComponent } from '@app/shared/common/row-actions/row-actions.component';

/**
 * The payee bank details of one bank, shown inside that bank's detail view (legacy Bank.PayeeBankDetail collection).
 * Created only once the bank is saved, so the table's first (onLazyLoad) already has the bank.
 */
@Component({
    selector: 'payee-bank-details',
    templateUrl: './payee-bank-details.component.html',
    imports: [
        RowActionsComponent,
        BusyIfDirective,
        TableModule,
        PaginatorModule,
        TieredMenu,
        Tooltip,
        CreateOrEditPayeeBankDetailModalComponent,
        LocalizePipe,
        PermissionPipe,
        PermissionAnyPipe,
    ],
})
export class PayeeBankDetailsComponent extends AppComponentBase {
    private _payeeBankDetailsService = inject(PayeeBankDetailsServiceProxy);

    readonly bankId = input<number>();

    readonly createOrEditModal = viewChild<CreateOrEditPayeeBankDetailModalComponent>('createOrEditModal');
    readonly dataTable = viewChild<Table>('dataTable');
    readonly paginator = viewChild<Paginator>('paginator');

    readonly activeMenuItems = signal<MenuItem[]>([]);

    getPayeeBankDetails(event?: LazyLoadEvent): void {
        if (!this.bankId()) {
            return;
        }

        if (this.primengTableHelper.shouldResetPaging(event)) {
            this.paginator()?.changePage(0);
            return;
        }

        this.primengTableHelper.showLoadingIndicator();

        this._payeeBankDetailsService
            .getAll(
                new GetAllPayeeBankDetailsInput({
                    bankId: this.bankId(),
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
        const paginator = this.paginator();
        const rows = paginator
            ? paginator.rows || this.primengTableHelper.defaultRecordsCountPerPage
            : this.primengTableHelper.defaultRecordsCountPerPage;
        this.getPayeeBankDetails({ first: (paginator ? paginator.getPage() : 0) * rows, rows } as LazyLoadEvent);
    }

    createPayeeBankDetail(): void {
        this.createOrEditModal()?.show(this.bankId());
    }

    showMenu(event: Event, record: PayeeBankDetailDto, menu: any): void {
        this.activeMenuItems.set(this.getMenuItems(record));
        menu.toggle(event);
    }

    getMenuItems(record: PayeeBankDetailDto): MenuItem[] {
        const items: MenuItem[] = [];

        if (this.permission.isGranted('Pages.GeneralMasterInfo.PayeeBankDetails.Edit')) {
            items.push({
                label: this.l('Edit'),
                icon: 'pi pi-pencil',
                command: () => this.createOrEditModal()?.show(this.bankId(), record.id),
            });
        }

        if (this.permission.isGranted('Pages.GeneralMasterInfo.PayeeBankDetails.Delete')) {
            items.push({
                label: this.l('Delete'),
                icon: 'pi pi-trash',
                command: () => this.deletePayeeBankDetail(record),
            });
        }

        return items;
    }

    deletePayeeBankDetail(record: PayeeBankDetailDto): void {
        this.message.confirm(this.l('PayeeBankDetailDeleteWarningMessage'), this.l('AreYouSure'), (isConfirmed) => {
            if (isConfirmed) {
                this._payeeBankDetailsService.delete(record.id).subscribe(() => {
                    this.reloadPage();
                    this.notify.success(this.l('SuccessfullyDeleted'));
                });
            }
        });
    }
}
