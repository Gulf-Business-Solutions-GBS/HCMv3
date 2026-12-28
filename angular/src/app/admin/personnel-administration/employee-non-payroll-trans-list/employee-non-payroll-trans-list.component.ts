import { Component, OnInit, inject, viewChild, signal } from '@angular/core';
import { appModuleAnimation } from '@shared/animations/routerTransition';
import { AppComponentBase } from '@shared/common/app-component-base';
import {
    EmployeeNonPayrollTransDto,
    EmployeeNonPayrollTransServiceProxy,
    GetAllEmployeeNonPayrollTransInput,
    SetEmployeeNonPayrollTransLockedInput,
} from '@shared/service-proxies/service-proxies';
import { Table, TableModule } from 'primeng/table';
import { Paginator, PaginatorModule } from 'primeng/paginator';
import { LazyLoadEvent, MenuItem } from 'primeng/api';
import { TieredMenu } from 'primeng/tieredmenu';
import { FormsModule } from '@angular/forms';
import { finalize } from 'rxjs/operators';
import { CreateOrEditEmployeeNonPayrollTranModalComponent } from '../employee-detail/non-payroll-trans/create-or-edit-employee-non-payroll-tran-modal.component';
import { SubHeaderComponent } from '@app/shared/common/sub-header/sub-header.component';
import { BusyIfDirective } from '@shared/utils/busy-if.directive';
import { LocalizePipe } from '@shared/common/pipes/localize.pipe';
import { PermissionPipe } from '@shared/common/pipes/permission.pipe';
import { PermissionAnyPipe } from '@shared/common/pipes/permission-any.pipe';
import { LuxonFormatPipe } from '@shared/utils/luxon-format.pipe';
import { RowActionsComponent } from '@app/shared/common/row-actions/row-actions.component';

/**
 * Every employee's non-payroll transactions in one list (legacy Transactions > Personnel Management "NonPayroll
 * Transaction"). The same records are also on the Non-Payroll Transactions section of each employee's record.
 *
 * <p>Lock and Unlock (legacy NonPayrollLockController) act on the ticked rows and are offered only to a user holding
 * a role whose Row Level Security data has Show Unlocked ticked.</p>
 */
@Component({
    templateUrl: './employee-non-payroll-trans-list.component.html',
    animations: [appModuleAnimation()],
    imports: [
        RowActionsComponent,
        SubHeaderComponent,
        BusyIfDirective,
        FormsModule,
        TableModule,
        PaginatorModule,
        TieredMenu,
        CreateOrEditEmployeeNonPayrollTranModalComponent,
        LocalizePipe,
        PermissionPipe,
        PermissionAnyPipe,
        LuxonFormatPipe,
    ],
})
export class EmployeeNonPayrollTransListComponent extends AppComponentBase implements OnInit {
    private _service = inject(EmployeeNonPayrollTransServiceProxy);

    readonly createOrEditModal = viewChild<CreateOrEditEmployeeNonPayrollTranModalComponent>('createOrEditModal');
    readonly dataTable = viewChild<Table>('dataTable');
    readonly paginator = viewChild<Paginator>('paginator');

    readonly filterText = signal<string>('');
    readonly activeMenuItems = signal<MenuItem[]>([]);
    readonly selected = signal<EmployeeNonPayrollTransDto[]>([]);
    readonly canLockUnlock = signal<boolean>(false);
    readonly locking = signal<boolean>(false);

    ngOnInit(): void {
        // The PrimeNG table's (onLazyLoad) triggers the first getRecords(); this only asks whether Lock and Unlock
        // are offered.
        this._service.getDefaults().subscribe((defaults) => this.canLockUnlock.set(defaults.canLockUnlock));
    }

    getRecords(event?: LazyLoadEvent): void {
        if (this.primengTableHelper.shouldResetPaging(event)) {
            this.paginator().changePage(0);
            return;
        }

        this.primengTableHelper.showLoadingIndicator();

        this._service
            .getAll(
                new GetAllEmployeeNonPayrollTransInput({
                    employeeId: undefined,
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
                this.selected.set([]);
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

    /** Legacy Lock / Unlock: sets Is Locked on every ticked transaction. */
    setLocked(isLocked: boolean): void {
        const ids = this.selected().map((r) => r.id);
        if (!ids.length) {
            this.notify.warn(this.l('NonPayrollSelectAtLeastOne'));
            return;
        }

        this.locking.set(true);
        this._service
            .setLocked(new SetEmployeeNonPayrollTransLockedInput({ ids, isLocked }))
            .pipe(finalize(() => this.locking.set(false)))
            .subscribe(() => {
                this.notify.success(this.l('SavedSuccessfully'));
                this.reloadPage();
            });
    }

    showMenu(event: Event, record: EmployeeNonPayrollTransDto, menu: any): void {
        this.activeMenuItems.set(this.getMenuItems(record));
        menu.toggle(event);
    }

    getMenuItems(record: EmployeeNonPayrollTransDto): MenuItem[] {
        const items: MenuItem[] = [];

        if (this.permission.isGranted('Pages.PersonnelAdministration.EmployeeNonPayrollTrans.Edit')) {
            items.push({
                label: this.l('Edit'),
                icon: 'pi pi-pencil',
                // The employee is passed so the dialog shows it read-only: a transaction is not moved between employees.
                command: () => this.createOrEditModal().show(record.employeeId, record.id),
            });
        }

        if (this.permission.isGranted('Pages.PersonnelAdministration.EmployeeNonPayrollTrans.Delete')) {
            items.push({
                label: this.l('Delete'),
                icon: 'pi pi-trash',
                command: () => this.deleteRecord(record),
            });
        }

        return items;
    }

    deleteRecord(record: EmployeeNonPayrollTransDto): void {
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
