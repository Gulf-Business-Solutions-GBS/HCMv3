import { Component, OnInit, inject, signal, viewChild } from '@angular/core';
import { appModuleAnimation } from '@shared/animations/routerTransition';
import { AppComponentBase } from '@shared/common/app-component-base';
import {
    EmployeeWageAccountDto,
    EmployeeWageAccountsServiceProxy,
    GetAllEmployeeWageAccountsInput,
} from '@shared/service-proxies/service-proxies';
import { Table, TableModule } from 'primeng/table';
import { Paginator, PaginatorModule } from 'primeng/paginator';
import { LazyLoadEvent, MenuItem } from 'primeng/api';
import { TieredMenu } from 'primeng/tieredmenu';
import { FormsModule } from '@angular/forms';
import { finalize } from 'rxjs/operators';
import { SubHeaderComponent } from '@app/shared/common/sub-header/sub-header.component';
import { BusyIfDirective } from '@shared/utils/busy-if.directive';
import { LocalizePipe } from '@shared/common/pipes/localize.pipe';
import { PermissionPipe } from '@shared/common/pipes/permission.pipe';
import { PermissionAnyPipe } from '@shared/common/pipes/permission-any.pipe';
import { LuxonFormatPipe } from '@shared/utils/luxon-format.pipe';
import { CostElementSlotsService } from '@app/shared/common/cost-element-slots/cost-element-slots.service';
import { CreateOrEditEmployeeWageAccountModalComponent } from '../../personnel-administration/employee-detail/wage-accounts/create-or-edit-employee-wage-account-modal.component';
import { CopyEmployeeWageAccountsModalComponent } from './copy-employee-wage-accounts-modal.component';
import { RowActionsComponent } from '@app/shared/common/row-actions/row-actions.component';

/**
 * Finance Posting Management > "WageAccount Assignment": every employee's wage account rows in one list (legacy
 * EmployeeWageAccount_ListView), with legacy's "Copy WageAccount Assignment" action. The same rows are also on the
 * Wage Accounts section of each employee's record.
 */
@Component({
    templateUrl: './employee-wage-accounts-list.component.html',
    animations: [appModuleAnimation()],
    imports: [
        RowActionsComponent,
        SubHeaderComponent,
        BusyIfDirective,
        FormsModule,
        TableModule,
        PaginatorModule,
        TieredMenu,
        CreateOrEditEmployeeWageAccountModalComponent,
        CopyEmployeeWageAccountsModalComponent,
        LocalizePipe,
        LuxonFormatPipe,
        PermissionPipe,
        PermissionAnyPipe,
    ],
})
export class EmployeeWageAccountsListComponent extends AppComponentBase implements OnInit {
    private _service = inject(EmployeeWageAccountsServiceProxy);

    /** Columns for the configured cost element slots, captioned with their cost element types. */
    readonly costElementSlots = inject(CostElementSlotsService);

    readonly createOrEditModal = viewChild<CreateOrEditEmployeeWageAccountModalComponent>('createOrEditModal');
    readonly copyModal = viewChild<CopyEmployeeWageAccountsModalComponent>('copyModal');
    readonly dataTable = viewChild<Table>('dataTable');
    readonly paginator = viewChild<Paginator>('paginator');

    readonly filterText = signal<string>('');
    readonly activeMenuItems = signal<MenuItem[]>([]);

    ngOnInit(): void {
        // The PrimeNG table's (onLazyLoad) triggers the first getRecords().
        this.costElementSlots.ensureLoaded().subscribe();
    }

    getRecords(event?: LazyLoadEvent): void {
        // An empty list has no page to go back to: the paginator would ignore the call and the search never run.
        if (this.primengTableHelper.shouldResetPaging(event) && this.primengTableHelper.totalRecordsCount() > 0) {
            this.paginator().changePage(0);
            return;
        }

        this.primengTableHelper.showLoadingIndicator();

        this._service
            .getAll(
                new GetAllEmployeeWageAccountsInput({
                    employeeId: undefined,
                    wageTypeId: undefined,
                    filter: this.filterText(),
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
        this.getRecords({ first: this.paginator().getPage() * rows, rows } as LazyLoadEvent);
    }

    createRecord(): void {
        this.createOrEditModal().show(undefined);
    }

    copyRecords(): void {
        this.copyModal().show();
    }

    showMenu(event: Event, record: EmployeeWageAccountDto, menu: any): void {
        this.activeMenuItems.set(this.getMenuItems(record));
        menu.toggle(event);
    }

    getMenuItems(record: EmployeeWageAccountDto): MenuItem[] {
        const items: MenuItem[] = [];

        if (this.permission.isGranted('Pages.PayrollManagement.EmployeeWageAccounts.Edit')) {
            items.push({
                label: this.l('Edit'),
                icon: 'pi pi-pencil',
                command: () => this.createOrEditModal().show(undefined, record.id),
            });
        }

        if (this.permission.isGranted('Pages.PayrollManagement.EmployeeWageAccounts.Delete')) {
            items.push({
                label: this.l('Delete'),
                icon: 'pi pi-trash',
                command: () => this.deleteRecord(record),
            });
        }

        return items;
    }

    deleteRecord(record: EmployeeWageAccountDto): void {
        this.message.confirm(this.l('AreYouSure'), this.l('AreYouSure'), (isConfirmed) => {
            if (isConfirmed) {
                this._service.delete(record.id).subscribe(() => {
                    this.reloadPage();
                    this.notify.success(this.l('SuccessfullyDeleted'));
                });
            }
        });
    }
}
