import { Component, effect, inject, input, output, signal, viewChild } from '@angular/core';
import { AppComponentBase } from '@shared/common/app-component-base';
import {
    GetAllWorkflowGroupDetailsInput,
    WorkflowGroupDetailDto,
    WorkflowGroupDetailsServiceProxy,
    WorkflowRequestAction,
} from '@shared/service-proxies/service-proxies';
import { LazyLoadEvent, MenuItem } from 'primeng/api';
import { Paginator, PaginatorModule } from 'primeng/paginator';
import { Table, TableModule } from 'primeng/table';
import { TieredMenu } from 'primeng/tieredmenu';
import { finalize } from 'rxjs/operators';
import { BusyIfDirective } from '@shared/utils/busy-if.directive';
import { LocalizePipe } from '@shared/common/pipes/localize.pipe';
import { PermissionPipe } from '@shared/common/pipes/permission.pipe';
import { CreateOrEditWorkflowGroupDetailModalComponent } from './create-or-edit-workflow-group-detail-modal.component';
import { RowActionsComponent } from '@app/shared/common/row-actions/row-actions.component';

@Component({
    selector: 'workflow-group-details',
    templateUrl: './workflow-group-details.component.html',
    imports: [
        RowActionsComponent,
        BusyIfDirective,
        TableModule,
        PaginatorModule,
        TieredMenu,
        LocalizePipe,
        PermissionPipe,
        CreateOrEditWorkflowGroupDetailModalComponent,
    ],
})
export class WorkflowGroupDetailsComponent extends AppComponentBase {
    private _service = inject(WorkflowGroupDetailsServiceProxy);

    readonly workflowGroupId = input<number>();

    /** Asks the page to show a line's field access; as in LHRMS it is reached from the line. */
    readonly fieldAccessRequested = output<WorkflowGroupDetailDto>();
    /** Tells the page a line is gone, so it can stop showing that line's field access. */
    readonly lineDeleted = output<number>();

    readonly createOrEditModal = viewChild<CreateOrEditWorkflowGroupDetailModalComponent>('createOrEditModal');
    readonly dataTable = viewChild<Table>('dataTable');
    readonly paginator = viewChild<Paginator>('paginator');

    readonly activeMenuItems = signal<MenuItem[]>([]);

    constructor() {
        super();
        effect(() => {
            if (this.workflowGroupId()) {
                this.reloadPage();
            }
        });
    }

    getRecords(event?: LazyLoadEvent): void {
        if (!this.workflowGroupId()) {
            return;
        }

        if (this.primengTableHelper.shouldResetPaging(event)) {
            this.paginator().changePage(0);
            return;
        }

        this.primengTableHelper.showLoadingIndicator();

        this._service
            .getAll(
                new GetAllWorkflowGroupDetailsInput({
                    workflowGroupId: this.workflowGroupId(),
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
        const rows = this.paginator()
            ? this.paginator().rows || this.primengTableHelper.defaultRecordsCountPerPage
            : this.primengTableHelper.defaultRecordsCountPerPage;
        this.getRecords({ first: (this.paginator() ? this.paginator().getPage() : 0) * rows, rows } as LazyLoadEvent);
    }

    /** The action a line applies to; a line with none applies to every action. */
    actionName(record: WorkflowGroupDetailDto): string {
        return record.requestAction === undefined || record.requestAction === null
            ? this.l('AllActions')
            : this.l('WorkflowRequestAction_' + WorkflowRequestAction[record.requestAction]);
    }

    createRecord(): void {
        this.createOrEditModal().show(this.workflowGroupId());
    }

    showMenu(event: Event, record: WorkflowGroupDetailDto, menu: any): void {
        this.activeMenuItems.set(this.getMenuItems(record));
        menu.toggle(event);
    }

    getMenuItems(record: WorkflowGroupDetailDto): MenuItem[] {
        const items: MenuItem[] = [];

        if (this.permission.isGranted('Pages.Workflow.WorkflowGroupDetails.Edit')) {
            items.push({
                label: this.l('Edit'),
                icon: 'pi pi-pencil',
                command: () => this.createOrEditModal().show(this.workflowGroupId(), record.id),
            });
        }

        if (this.permission.isGranted('Pages.Workflow.WorkflowGroupFieldAccesses')) {
            items.push({
                label: this.l('WorkflowGroupFieldAccesses'),
                icon: 'pi pi-lock',
                command: () => this.fieldAccessRequested.emit(record),
            });
        }

        if (this.permission.isGranted('Pages.Workflow.WorkflowGroupDetails.Delete')) {
            items.push({
                label: this.l('Delete'),
                icon: 'pi pi-trash',
                command: () => this.deleteRecord(record),
            });
        }

        return items;
    }

    deleteRecord(record: WorkflowGroupDetailDto): void {
        this.message.confirm(this.l('AreYouSure'), this.l('AreYouSure'), (isConfirmed) => {
            if (isConfirmed) {
                this._service.delete(record.id).subscribe(() => {
                    this.lineDeleted.emit(record.id);
                    this.reloadPage();
                    this.notify.success(this.l('SuccessfullyDeleted'));
                });
            }
        });
    }
}
