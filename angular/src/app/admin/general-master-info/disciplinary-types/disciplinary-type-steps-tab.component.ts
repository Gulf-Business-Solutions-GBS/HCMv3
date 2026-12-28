import { Component, inject, input, signal, viewChild } from '@angular/core';
import { AppComponentBase } from '@shared/common/app-component-base';
import {
    DisciplinaryTypeDetailDto,
    DisciplinaryTypeDetailsServiceProxy,
    GetAllDisciplinaryTypeDetailsInput,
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
import { CreateOrEditDisciplinaryTypeDetailModalComponent } from '../disciplinary-type-details/create-or-edit-disciplinary-type-detail-modal.component';
import { RowActionsComponent } from '@app/shared/common/row-actions/row-actions.component';

/**
 * Detail tab of the violation type page: its escalation steps (count and deduction type), as LHRMS showed them
 * inside the violation type rather than as a menu of their own.
 */
@Component({
    selector: 'disciplinaryTypeStepsTab',
    templateUrl: './disciplinary-type-steps-tab.component.html',
    imports: [
        RowActionsComponent,
        BusyIfDirective,
        TableModule,
        PaginatorModule,
        TieredMenu,
        CreateOrEditDisciplinaryTypeDetailModalComponent,
        LocalizePipe,
        PermissionPipe,
        PermissionAnyPipe,
    ],
})
export class DisciplinaryTypeStepsTabComponent extends AppComponentBase {
    private _disciplinaryTypeDetailsService = inject(DisciplinaryTypeDetailsServiceProxy);

    readonly disciplinaryTypeId = input.required<number>();

    readonly createOrEditModal = viewChild<CreateOrEditDisciplinaryTypeDetailModalComponent>('createOrEditModal');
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

        this._disciplinaryTypeDetailsService
            .getAll(
                new GetAllDisciplinaryTypeDetailsInput({
                    disciplinaryTypeId: this.disciplinaryTypeId(),
                    // Steps read in count order unless the user sorts otherwise.
                    sorting: this.primengTableHelper.getSorting(this.dataTable()) || 'disciplinaryCount ASC',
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
        this.createOrEditModal().show(undefined, this.disciplinaryTypeId());
    }

    showMenu(event: Event, record: DisciplinaryTypeDetailDto, menu: any): void {
        this.activeMenuItems.set(this.getMenuItems(record));
        menu.toggle(event);
    }

    getMenuItems(record: DisciplinaryTypeDetailDto): MenuItem[] {
        const items: MenuItem[] = [];

        if (this.permission.isGranted('Pages.GeneralMasterInfo.DisciplinaryTypeDetails.Edit')) {
            items.push({
                label: this.l('Edit'),
                icon: 'pi pi-pencil',
                command: () => this.createOrEditModal().show(record.id, this.disciplinaryTypeId()),
            });
        }

        if (this.permission.isGranted('Pages.GeneralMasterInfo.DisciplinaryTypeDetails.Delete')) {
            items.push({
                label: this.l('Delete'),
                icon: 'pi pi-trash',
                command: () => this.deleteRecord(record),
            });
        }

        return items;
    }

    deleteRecord(record: DisciplinaryTypeDetailDto): void {
        this.message.confirm(this.l('DisciplinaryTypeDetailDeleteWarningMessage'), this.l('AreYouSure'), (isConfirmed) => {
            if (isConfirmed) {
                this._disciplinaryTypeDetailsService.delete(record.id).subscribe(() => {
                    this.reloadPage();
                    this.notify.success(this.l('SuccessfullyDeleted'));
                });
            }
        });
    }
}
