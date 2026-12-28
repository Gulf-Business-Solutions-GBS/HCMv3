import { Component, inject, input, signal, viewChild } from '@angular/core';
import { AppComponentBase } from '@shared/common/app-component-base';
import {
    AbsenceViolationAction,
    AbsenceViolationRuleDetailDto,
    AbsenceViolationRuleDetailsServiceProxy,
    GetAllAbsenceViolationRuleDetailsInput,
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
import { CreateOrEditAbsenceViolationRuleDetailModalComponent } from '../absence-violation-rule-details/create-or-edit-absence-violation-rule-detail-modal.component';
import { RowActionsComponent } from '@app/shared/common/row-actions/row-actions.component';

/**
 * Detail tab of the absence violation rule page: the rule's escalation steps, in LHRMS column order
 * (Step, Day Interval, Action, Action Type, Notification Config, Hold Till Punch Found).
 */
@Component({
    selector: 'absenceViolationRuleDetailsTab',
    templateUrl: './absence-violation-rule-details-tab.component.html',
    imports: [
        RowActionsComponent,
        BusyIfDirective,
        TableModule,
        PaginatorModule,
        TieredMenu,
        CreateOrEditAbsenceViolationRuleDetailModalComponent,
        LocalizePipe,
        PermissionPipe,
        PermissionAnyPipe,
    ],
})
export class AbsenceViolationRuleDetailsTabComponent extends AppComponentBase {
    private _absenceViolationRuleDetailsService = inject(AbsenceViolationRuleDetailsServiceProxy);

    readonly absenceViolationRuleId = input.required<number>();

    readonly createOrEditModal = viewChild<CreateOrEditAbsenceViolationRuleDetailModalComponent>('createOrEditModal');
    readonly dataTable = viewChild<Table>('dataTable');
    readonly paginator = viewChild<Paginator>('paginator');

    readonly activeMenuItems = signal<MenuItem[]>([]);

    /** Localization keys of the action names, as the Create/Edit pop-up shows them. */
    private readonly _actionKeys: Record<number, string> = {
        [AbsenceViolationAction.Notification]: 'Notification',
        [AbsenceViolationAction.Violation]: 'Violation',
        [AbsenceViolationAction.Leave]: 'Leave',
    };

    // No ngOnInit load: the PrimeNG table's (onLazyLoad) triggers the first getRecords().
    getRecords(event?: LazyLoadEvent): void {
        if (this.primengTableHelper.shouldResetPaging(event)) {
            this.paginator().changePage(0);
            return;
        }

        this.primengTableHelper.showLoadingIndicator();

        this._absenceViolationRuleDetailsService
            .getAll(
                new GetAllAbsenceViolationRuleDetailsInput({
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

    actionName(action: AbsenceViolationAction): string {
        const key = this._actionKeys[action];
        return key ? this.l(key) : '';
    }

    createRecord(): void {
        this.createOrEditModal().show(undefined, this.absenceViolationRuleId());
    }

    showMenu(event: Event, record: AbsenceViolationRuleDetailDto, menu: any): void {
        this.activeMenuItems.set(this.getMenuItems(record));
        menu.toggle(event);
    }

    getMenuItems(record: AbsenceViolationRuleDetailDto): MenuItem[] {
        const items: MenuItem[] = [];

        if (this.permission.isGranted('Pages.PayrollManagement.AbsenceViolationRuleDetails.Edit')) {
            items.push({
                label: this.l('Edit'),
                icon: 'pi pi-pencil',
                command: () => this.createOrEditModal().show(record.id, this.absenceViolationRuleId()),
            });
        }

        if (this.permission.isGranted('Pages.PayrollManagement.AbsenceViolationRuleDetails.Delete')) {
            items.push({
                label: this.l('Delete'),
                icon: 'pi pi-trash',
                command: () => this.deleteRecord(record),
            });
        }

        return items;
    }

    deleteRecord(record: AbsenceViolationRuleDetailDto): void {
        // Steps have no name of their own; the step number identifies one within its rule.
        this.message.confirm(
            this.l('SimpleLookupDeleteWarningMessage', `${this.l('Step')} ${record.step}`),
            this.l('AreYouSure'),
            (isConfirmed) => {
                if (isConfirmed) {
                    this._absenceViolationRuleDetailsService.delete(record.id).subscribe(() => {
                        this.reloadPage();
                        this.notify.success(this.l('SuccessfullyDeleted'));
                    });
                }
            }
        );
    }
}
