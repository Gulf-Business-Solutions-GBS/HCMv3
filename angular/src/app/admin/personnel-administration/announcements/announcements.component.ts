import { Component, inject, signal, viewChild } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { finalize } from 'rxjs/operators';
import { DateTime } from 'luxon';
import { Table, TableModule } from 'primeng/table';
import { Paginator, PaginatorModule } from 'primeng/paginator';
import { TieredMenu } from 'primeng/tieredmenu';
import { LazyLoadEvent, MenuItem } from 'primeng/api';
import { appModuleAnimation } from '@shared/animations/routerTransition';
import { AppComponentBase } from '@shared/common/app-component-base';
import { SubHeaderComponent } from '@app/shared/common/sub-header/sub-header.component';
import { BusyIfDirective } from '@shared/utils/busy-if.directive';
import { LuxonFormatPipe } from '@shared/utils/luxon-format.pipe';
import { LocalizePipe } from '@shared/common/pipes/localize.pipe';
import { PermissionPipe } from '@shared/common/pipes/permission.pipe';
import { NewsServiceProxy, NewsDto, GetAllNewsInput } from '@shared/service-proxies/service-proxies';
import { CreateOrEditAnnouncementModalComponent } from './create-or-edit-announcement-modal.component';
import { RowActionsComponent } from '@app/shared/common/row-actions/row-actions.component';

/**
 * Post and manage announcements (legacy Transactions > Personnel Management > "Announcements", News_ListView) --
 * the rows behind the dashboard's Announcements panel.
 */
@Component({
    templateUrl: './announcements.component.html',
    animations: [appModuleAnimation()],
    imports: [
        RowActionsComponent,
        SubHeaderComponent,
        BusyIfDirective,
        FormsModule,
        TableModule,
        PaginatorModule,
        TieredMenu,
        LocalizePipe,
        LuxonFormatPipe,
        PermissionPipe,
        CreateOrEditAnnouncementModalComponent,
    ],
})
export class AnnouncementsComponent extends AppComponentBase {
    private _newsService = inject(NewsServiceProxy);

    readonly createOrEditModal = viewChild<CreateOrEditAnnouncementModalComponent>('createOrEditModal');
    readonly dataTable = viewChild<Table>('dataTable');
    readonly paginator = viewChild<Paginator>('paginator');

    readonly filterText = signal<string>('');
    readonly activeMenuItems = signal<MenuItem[]>([]);

    private readonly canEdit = this.permission.isGranted('Pages.PersonnelAdministration.News.Edit');
    private readonly canDelete = this.permission.isGranted('Pages.PersonnelAdministration.News.Delete');
    readonly canChange = this.canEdit || this.canDelete;

    getRecords(event?: LazyLoadEvent): void {
        // An empty list has no page to go back to: the paginator would ignore the call and the search never run.
        if (this.primengTableHelper.shouldResetPaging(event) && this.primengTableHelper.totalRecordsCount() > 0) {
            this.paginator().changePage(0);
            return;
        }

        this.primengTableHelper.showLoadingIndicator();
        this._newsService
            .getAll(
                new GetAllNewsInput({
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
            });
    }

    reloadPage(): void {
        const rows = this.paginator().rows || this.primengTableHelper.defaultRecordsCountPerPage;
        this.getRecords({ first: this.paginator().getPage() * rows, rows } as LazyLoadEvent);
    }

    createRecord(): void {
        this.createOrEditModal().show();
    }

    showMenu(event: Event, record: NewsDto, menu: TieredMenu): void {
        this.activeMenuItems.set(this.getMenuItems(record));
        menu.toggle(event);
    }

    getMenuItems(record: NewsDto): MenuItem[] {
        const items: MenuItem[] = [];
        if (this.canEdit) {
            items.push({
                label: this.l('Edit'),
                icon: 'pi pi-pencil',
                command: () => this.createOrEditModal().show(record.id),
            });
        }
        if (this.canDelete) {
            items.push({ label: this.l('Delete'), icon: 'pi pi-trash', command: () => this.deleteRecord(record) });
        }
        return items;
    }

    /** Worked out from the dates, which is what decides whether the dashboard shows it right now. */
    status(record: NewsDto): 'Live' | 'Expired' | 'Scheduled' {
        const now = DateTime.now();
        if (record.expiryDate < now) {
            return 'Expired';
        }
        return record.issueDate <= now ? 'Live' : 'Scheduled';
    }

    private deleteRecord(record: NewsDto): void {
        this.message.confirm(this.l('AnnouncementDeleteWarning'), this.l('AreYouSure'), (isConfirmed) => {
            if (!isConfirmed) {
                return;
            }

            this._newsService.delete(record.id).subscribe(() => {
                this.reloadPage();
                this.notify.success(this.l('SuccessfullyDeleted'));
            });
        });
    }
}
