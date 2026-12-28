import { Component, inject, OnInit, signal, viewChild } from '@angular/core';
import { appModuleAnimation } from '@shared/animations/routerTransition';
import { AppComponentBase } from '@shared/common/app-component-base';
import {
    EmployeeSocialSecurityClaimDto,
    EmployeeSocialSecurityClaimsServiceProxy,
    EmployeesServiceProxy,
    GetAllEmployeeSocialSecurityClaimsInput,
    GetAllEmployeesInput,
} from '@shared/service-proxies/service-proxies';
import { Table, TableModule } from 'primeng/table';
import { Paginator, PaginatorModule } from 'primeng/paginator';
import { LazyLoadEvent, MenuItem } from 'primeng/api';
import { TieredMenu } from 'primeng/tieredmenu';
import { SelectModule } from 'primeng/select';
import { FormsModule } from '@angular/forms';
import { finalize } from 'rxjs/operators';
import { CreateOrEditEmployeeSocialSecurityClaimModalComponent } from '../employee-detail/social-security-claims/create-or-edit-employee-social-security-claim-modal.component';
import { SubHeaderComponent } from '@app/shared/common/sub-header/sub-header.component';
import { BusyIfDirective } from '@shared/utils/busy-if.directive';
import { LocalizePipe } from '@shared/common/pipes/localize.pipe';
import { PermissionPipe } from '@shared/common/pipes/permission.pipe';
import { PermissionAnyPipe } from '@shared/common/pipes/permission-any.pipe';
import { LuxonFormatPipe } from '@shared/utils/luxon-format.pipe';
import { RowActionsComponent } from '@app/shared/common/row-actions/row-actions.component';

interface EmployeeOption {
    id: number;
    label: string;
}

/** Employees shown per search; typing narrows the search on the server. */
const EmployeeSearchPageSize = 50;

/**
 * Every employee's Social Security claims in one list (legacy Payroll Management > "Social Security Claim",
 * EmployeeSocialSecurityClaim_ListView). The same claims are also on each employee's Social Security Claim section.
 */
@Component({
    templateUrl: './employee-social-security-claims-list.component.html',
    animations: [appModuleAnimation()],
    imports: [
        RowActionsComponent,
        SubHeaderComponent,
        BusyIfDirective,
        FormsModule,
        SelectModule,
        TableModule,
        PaginatorModule,
        TieredMenu,
        CreateOrEditEmployeeSocialSecurityClaimModalComponent,
        LocalizePipe,
        PermissionPipe,
        PermissionAnyPipe,
        LuxonFormatPipe,
    ],
})
export class EmployeeSocialSecurityClaimsListComponent extends AppComponentBase implements OnInit {
    private _service = inject(EmployeeSocialSecurityClaimsServiceProxy);
    private _employeesService = inject(EmployeesServiceProxy);

    readonly createOrEditModal = viewChild<CreateOrEditEmployeeSocialSecurityClaimModalComponent>('createOrEditModal');
    readonly dataTable = viewChild<Table>('dataTable');
    readonly paginator = viewChild<Paginator>('paginator');

    /** Employee filter; empty shows every employee's records. */
    readonly employeeId = signal<number | undefined>(undefined);
    readonly employees = signal<EmployeeOption[]>([]);
    readonly activeMenuItems = signal<MenuItem[]>([]);

    private employeeSearchTimer: ReturnType<typeof setTimeout> | undefined;

    ngOnInit(): void {
        // Only the employee filter's first options; the table's (onLazyLoad) loads the records.
        this.searchEmployees('');
    }

    /**
     * Employees are searched on the server as the user types (code or name), so every employee can be found:
     * a tenant can have far more employees than one page of options.
     */
    onEmployeeFilter(text: string): void {
        clearTimeout(this.employeeSearchTimer);
        this.employeeSearchTimer = setTimeout(() => this.searchEmployees(text), 300);
    }

    onEmployeeChange(employeeId: number | undefined): void {
        this.employeeId.set(employeeId ?? undefined);
        this.getRecords();
    }

    private searchEmployees(text: string): void {
        this._employeesService
            .getAll(
                new GetAllEmployeesInput({
                    maxResultCount: EmployeeSearchPageSize,
                    skipCount: 0,
                    sorting: undefined,
                    filter: text?.trim() || undefined,
                })
            )
            .subscribe((result) => {
                const found = result.items.map((e) => ({ id: e.id, label: `${e.code} ${e.fullNameEn ?? ''}`.trim() }));
                // Keep the chosen employee in the options, or the select would show it as blank.
                const selected = this.employees().find((e) => e.id === this.employeeId());
                this.employees.set(selected && !found.some((e) => e.id === selected.id) ? [selected, ...found] : found);
            });
    }

    getRecords(event?: LazyLoadEvent): void {
        if (this.primengTableHelper.shouldResetPaging(event)) {
            this.paginator().changePage(0);
            return;
        }

        this.primengTableHelper.showLoadingIndicator();

        this._service
            .getAll(
                new GetAllEmployeeSocialSecurityClaimsInput({
                    employeeId: this.employeeId(),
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
        // With an employee filter set, the new record is for that employee; otherwise it is chosen in the dialog.
        this.createOrEditModal().show(this.employeeId());
    }

    showMenu(event: Event, record: EmployeeSocialSecurityClaimDto, menu: any): void {
        this.activeMenuItems.set(this.getMenuItems(record));
        menu.toggle(event);
    }

    getMenuItems(record: EmployeeSocialSecurityClaimDto): MenuItem[] {
        const items: MenuItem[] = [];

        if (this.permission.isGranted('Pages.PersonnelAdministration.EmployeeSocialSecurityClaims.Edit')) {
            items.push({
                label: this.l('Edit'),
                icon: 'pi pi-pencil',
                command: () =>
                    this.createOrEditModal().show(
                        undefined,
                        record.id,
                        `${record.employeeCode ?? ''} ${record.employeeFullNameEn ?? ''}`.trim()
                    ),
            });
        }

        if (this.permission.isGranted('Pages.PersonnelAdministration.EmployeeSocialSecurityClaims.Delete')) {
            items.push({
                label: this.l('Delete'),
                icon: 'pi pi-trash',
                command: () => this.deleteRecord(record),
            });
        }

        return items;
    }

    deleteRecord(record: EmployeeSocialSecurityClaimDto): void {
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
