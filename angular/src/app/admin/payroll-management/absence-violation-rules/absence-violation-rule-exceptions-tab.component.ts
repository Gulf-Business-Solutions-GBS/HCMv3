import { Component, inject, input, signal, viewChild } from '@angular/core';
import { AppComponentBase } from '@shared/common/app-component-base';
import {
    AbsenceViolationRuleExceptionDto,
    AbsenceViolationRuleExceptionsServiceProxy,
    GetAllAbsenceViolationRuleExceptionsInput,
} from '@shared/service-proxies/service-proxies';
import { LazyLoadEvent, MenuItem } from 'primeng/api';
import { Paginator, PaginatorModule } from 'primeng/paginator';
import { Table, TableModule } from 'primeng/table';
import { TieredMenu } from 'primeng/tieredmenu';
import { finalize } from 'rxjs/operators';
import { BusyIfDirective } from '@shared/utils/busy-if.directive';
import { LuxonFormatPipe } from '@shared/utils/luxon-format.pipe';
import { LocalizePipe } from '@shared/common/pipes/localize.pipe';
import { PermissionPipe } from '@shared/common/pipes/permission.pipe';
import { PermissionAnyPipe } from '@shared/common/pipes/permission-any.pipe';
import { CreateOrEditAbsenceViolationRuleExceptionModalComponent } from '../absence-violation-rule-exceptions/create-or-edit-absence-violation-rule-exception-modal.component';
import { RowActionsComponent } from '@app/shared/common/row-actions/row-actions.component';

/**
 * Exception tab of the absence violation rule page: employees the rule skips for a period, in LHRMS column order
 * (Emp Code, Employee, Start Date, End Date).
 */
@Component({
    selector: 'absenceViolationRuleExceptionsTab',
    templateUrl: './absence-violation-rule-exceptions-tab.component.html',
    imports: [
        RowActionsComponent,
        BusyIfDirective,
        TableModule,
        PaginatorModule,
        TieredMenu,
        CreateOrEditAbsenceViolationRuleExceptionModalComponent,
        LuxonFormatPipe,
        LocalizePipe,
        PermissionPipe,
        PermissionAnyPipe,
    ],
})
export class AbsenceViolationRuleExceptionsTabComponent extends AppComponentBase {
    private _absenceViolationRuleExceptionsService = inject(AbsenceViolationRuleExceptionsServiceProxy);

    readonly absenceViolationRuleId = input.required<number>();

    readonly createOrEditModal = viewChild<CreateOrEditAbsenceViolationRuleExceptionModalComponent>('createOrEditModal');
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

        this._absenceViolationRuleExceptionsService
            .getAll(
                new GetAllAbsenceViolationRuleExceptionsInput({
                    absenceViolationRuleId: this.absenceViolationRuleId(),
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
        this.createOrEditModal().show(undefined, this.absenceViolationRuleId());
    }

    showMenu(event: Event, record: AbsenceViolationRuleExceptionDto, menu: any): void {
        this.activeMenuItems.set(this.getMenuItems(record));
        menu.toggle(event);
    }

    getMenuItems(record: AbsenceViolationRuleExceptionDto): MenuItem[] {
        const items: MenuItem[] = [];

        if (this.permission.isGranted('Pages.PayrollManagement.AbsenceViolationRuleExceptions.Edit')) {
            items.push({
                label: this.l('Edit'),
                icon: 'pi pi-pencil',
                command: () => this.createOrEditModal().show(record.id, this.absenceViolationRuleId()),
            });
        }

        if (this.permission.isGranted('Pages.PayrollManagement.AbsenceViolationRuleExceptions.Delete')) {
            items.push({
                label: this.l('Delete'),
                icon: 'pi pi-trash',
                command: () => this.deleteRecord(record),
            });
        }

        return items;
    }

    deleteRecord(record: AbsenceViolationRuleExceptionDto): void {
        this.message.confirm(
            this.l('SimpleLookupDeleteWarningMessage', record.employeeName),
            this.l('AreYouSure'),
            (isConfirmed) => {
                if (isConfirmed) {
                    this._absenceViolationRuleExceptionsService.delete(record.id).subscribe(() => {
                        this.reloadPage();
                        this.notify.success(this.l('SuccessfullyDeleted'));
                    });
                }
            }
        );
    }
}
