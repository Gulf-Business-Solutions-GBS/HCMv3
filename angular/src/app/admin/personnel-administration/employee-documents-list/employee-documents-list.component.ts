import { Component, OnInit, inject, viewChild, signal } from '@angular/core';
import { appModuleAnimation } from '@shared/animations/routerTransition';
import { AppComponentBase } from '@shared/common/app-component-base';
import {
    DocumentMvmtStatus,
    DocumentStatus,
    EmployeeDocumentDto,
    EmployeeDocumentsServiceProxy,
    EmployeeStatus,
    GetAllEmployeeDocumentsInput,
} from '@shared/service-proxies/service-proxies';
import { Table, TableModule } from 'primeng/table';
import { Paginator, PaginatorModule } from 'primeng/paginator';
import { LazyLoadEvent, MenuItem } from 'primeng/api';
import { TieredMenu } from 'primeng/tieredmenu';
import { FormsModule } from '@angular/forms';
import { finalize } from 'rxjs/operators';
import { CreateOrEditEmployeeDocumentModalComponent } from '../employee-detail/documents/create-or-edit-employee-document-modal.component';
import { EmployeeDocumentMovementsModalComponent } from '../employee-detail/documents/employee-document-movements-modal.component';
import { SubHeaderComponent } from '@app/shared/common/sub-header/sub-header.component';
import { BusyIfDirective } from '@shared/utils/busy-if.directive';
import { LocalizePipe } from '@shared/common/pipes/localize.pipe';
import { LuxonFormatPipe } from '@shared/utils/luxon-format.pipe';
import { PermissionPipe } from '@shared/common/pipes/permission.pipe';
import { RowActionsComponent } from '@app/shared/common/row-actions/row-actions.component';

/**
 * Every employee's documents in one list (legacy Transactions > Personnel Administration > "Document",
 * Employee_Document_ListView). The same records are also on the Documents section of each employee's record; this is
 * for HR working across employees, and is where the employee is picked when adding a document.
 */
@Component({
    templateUrl: './employee-documents-list.component.html',
    animations: [appModuleAnimation()],
    imports: [
        RowActionsComponent,
        SubHeaderComponent,
        BusyIfDirective,
        FormsModule,
        TableModule,
        PaginatorModule,
        TieredMenu,
        CreateOrEditEmployeeDocumentModalComponent,
        EmployeeDocumentMovementsModalComponent,
        LocalizePipe,
        LuxonFormatPipe,
        PermissionPipe,
    ],
})
export class EmployeeDocumentsListComponent extends AppComponentBase implements OnInit {
    private _service = inject(EmployeeDocumentsServiceProxy);

    readonly createOrEditModal = viewChild<CreateOrEditEmployeeDocumentModalComponent>('createOrEditModal');
    readonly movementsModal = viewChild<EmployeeDocumentMovementsModalComponent>('movementsModal');
    readonly dataTable = viewChild<Table>('dataTable');
    readonly paginator = viewChild<Paginator>('paginator');

    readonly documentStatus = DocumentStatus;
    readonly documentMvmtStatus = DocumentMvmtStatus;
    readonly employeeStatus = EmployeeStatus;

    readonly filterText = signal<string>('');
    readonly activeMenuItems = signal<MenuItem[]>([]);

    ngOnInit(): void {
        // Intentionally empty: the PrimeNG table's (onLazyLoad) triggers the first getRecords().
    }

    getRecords(event?: LazyLoadEvent): void {
        // With nothing listed there is no page to go back to: changePage(0) would do nothing, and a search made
        // after one that found nothing would never be sent.
        if (this.primengTableHelper.shouldResetPaging(event) && this.primengTableHelper.totalRecordsCount() > 0) {
            this.paginator().changePage(0);
            return;
        }

        this.primengTableHelper.showLoadingIndicator();

        this._service
            .getAll(
                new GetAllEmployeeDocumentsInput({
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

    showMenu(event: Event, record: EmployeeDocumentDto, menu: any): void {
        this.activeMenuItems.set(this.getMenuItems(record));
        menu.toggle(event);
    }

    getMenuItems(record: EmployeeDocumentDto): MenuItem[] {
        const items: MenuItem[] = [];

        if (this.permission.isGranted('Pages.PersonnelAdministration.EmployeeDocuments.Edit')) {
            items.push({
                label: this.l('Edit'),
                icon: 'pi pi-pencil',
                // From the list the employee stays a lookup, as on legacy's form.
                command: () => this.createOrEditModal().show(undefined, record.id),
            });
        }

        items.push({
            label: this.l('DocumentMovements'),
            icon: 'pi pi-history',
            command: () => this.movementsModal().show(record.id),
        });

        if (this.permission.isGranted('Pages.PersonnelAdministration.EmployeeDocuments.Delete')) {
            items.push({
                label: this.l('Delete'),
                icon: 'pi pi-trash',
                command: () => this.deleteRecord(record),
            });
        }

        return items;
    }

    deleteRecord(record: EmployeeDocumentDto): void {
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
