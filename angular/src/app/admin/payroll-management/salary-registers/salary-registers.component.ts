import { Component, OnInit, inject, viewChild, signal } from '@angular/core';
import { DateTime } from 'luxon';
import { appModuleAnimation } from '@shared/animations/routerTransition';
import { AppComponentBase } from '@shared/common/app-component-base';
import {
    SalaryRegisterDto,
    SalaryRegistersServiceProxy,
    GetAllSalaryRegistersInput,
    GetAllPayrollAreasInput,
    PayrollAreaDto,
    PayrollAreasServiceProxy,
} from '@shared/service-proxies/service-proxies';
import { Table, TableModule } from 'primeng/table';
import { Paginator, PaginatorModule } from 'primeng/paginator';
import { LazyLoadEvent } from 'primeng/api';
import { TieredMenu } from 'primeng/tieredmenu';
import { MenuItem } from 'primeng/api';
import { Tooltip } from 'primeng/tooltip';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { finalize } from 'rxjs/operators';
import { CreateOrEditSalaryRegisterModalComponent } from './create-or-edit-salary-register-modal.component';
import { SubHeaderComponent } from '../../../shared/common/sub-header/sub-header.component';
import { BusyIfDirective } from '../../../../shared/utils/busy-if.directive';
import { LocalizePipe } from '@shared/common/pipes/localize.pipe';
import { PermissionPipe } from '@shared/common/pipes/permission.pipe';
import { PermissionAnyPipe } from '@shared/common/pipes/permission-any.pipe';
import { LuxonFormatPipe } from '../../../../shared/utils/luxon-format.pipe';
import { RowActionsComponent } from '@app/shared/common/row-actions/row-actions.component';

@Component({
    templateUrl: './salary-registers.component.html',
    animations: [appModuleAnimation()],
    imports: [
        RowActionsComponent,
        SubHeaderComponent,
        BusyIfDirective,
        FormsModule,
        RouterLink,
        TableModule,
        PaginatorModule,
        TieredMenu,
        Tooltip,
        CreateOrEditSalaryRegisterModalComponent,
        LocalizePipe,
        PermissionPipe,
        PermissionAnyPipe,
        LuxonFormatPipe,
    ],
})
export class SalaryRegistersComponent extends AppComponentBase implements OnInit {
    private _salaryRegistersService = inject(SalaryRegistersServiceProxy);
    private _payrollAreasService = inject(PayrollAreasServiceProxy);
    private _router = inject(Router);

    readonly createOrEditModal = viewChild<CreateOrEditSalaryRegisterModalComponent>('createOrEditModal');
    readonly dataTable = viewChild<Table>('dataTable');
    readonly paginator = viewChild<Paginator>('paginator');

    readonly activeMenuItems = signal<MenuItem[]>([]);
    readonly payrollAreas = signal<PayrollAreaDto[]>([]);
    readonly payrollAreaId = signal<number | undefined>(undefined);
    /** Search box: employee code, English/Arabic name or payroll reason type. */
    readonly filterText = signal<string>('');

    ngOnInit(): void {
        // The PrimeNG table's (onLazyLoad) triggers the first getSalaryRegisters(); only the filter list loads here.
        this._payrollAreasService
            .getAll(
                new GetAllPayrollAreasInput({
                    maxResultCount: 1000,
                    skipCount: 0,
                    sorting: undefined,
                    filter: undefined,
                })
            )
            .subscribe((result) => this.payrollAreas.set(result.items));
    }

    getSalaryRegisters(event?: LazyLoadEvent): void {
        if (this.primengTableHelper.shouldResetPaging(event)) {
            this.paginator().changePage(0);
            return;
        }

        this.primengTableHelper.showLoadingIndicator();

        this._salaryRegistersService
            .getAll(
                new GetAllSalaryRegistersInput({
                    employeeId: undefined,
                    filter: this.filterText(),
                    payrollAreaId: this.payrollAreaId(),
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
        this.getSalaryRegisters({ first: this.paginator().getPage() * rows, rows } as LazyLoadEvent);
    }

    createSalaryRegister(): void {
        this.createOrEditModal().show();
    }

    showMenu(event: Event, record: SalaryRegisterDto, menu: any): void {
        this.activeMenuItems.set(this.getMenuItems(record));
        menu.toggle(event);
    }

    getMenuItems(record: SalaryRegisterDto): MenuItem[] {
        const items: MenuItem[] = [
            {
                label: this.l('View'),
                icon: 'pi pi-eye',
                command: () => this._router.navigate(['/app/admin/salary-registers', record.id]),
            },
        ];

        if (this.permission.isGranted('Pages.PayrollManagement.SalaryRegisters.Edit')) {
            items.push({
                label: this.l('Edit'),
                icon: 'pi pi-pencil',
                command: () => this.createOrEditModal().show(record.id),
            });
        }

        if (this.permission.isGranted('Pages.PayrollManagement.SalaryRegisters.Delete')) {
            items.push({
                label: this.l('Delete'),
                icon: 'pi pi-trash',
                command: () => this.deleteSalaryRegister(record),
            });
        }

        return items;
    }

    deleteSalaryRegister(record: SalaryRegisterDto): void {
        this.message.confirm(
            this.l('SimpleLookupDeleteWarningMessage', record.employeeCode),
            this.l('AreYouSure'),
            (isConfirmed) => {
                if (isConfirmed) {
                    this._salaryRegistersService.delete(record.id).subscribe(() => {
                        this.reloadPage();
                        this.notify.success(this.l('SuccessfullyDeleted'));
                    });
                }
            }
        );
    }

    /** Unset dates come back as 01/01/0001; show those blank. */
    isSet(date: DateTime | undefined): boolean {
        return !!date && date.year > 1;
    }
}
