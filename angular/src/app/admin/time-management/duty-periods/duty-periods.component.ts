import { Component, OnInit, inject, viewChild, signal } from '@angular/core';
import { NgClass } from '@angular/common';
import { appModuleAnimation } from '@shared/animations/routerTransition';
import { AppComponentBase } from '@shared/common/app-component-base';
import {
    DutiesServiceProxy,
    DutyPeriodDto,
    DutyPeriodsServiceProxy,
    GetAllDutiesInput,
    GetAllDutyPeriodsInput,
} from '@shared/service-proxies/service-proxies';
import { Table, TableModule } from 'primeng/table';
import { Paginator, PaginatorModule } from 'primeng/paginator';
import { LazyLoadEvent } from 'primeng/api';
import { TieredMenu } from 'primeng/tieredmenu';
import { MenuItem } from 'primeng/api';
import { Tooltip } from 'primeng/tooltip';
import { FormsModule } from '@angular/forms';
import { finalize } from 'rxjs/operators';
import { CreateOrEditDutyPeriodModalComponent } from './create-or-edit-duty-period-modal.component';
import { SubHeaderComponent } from '../../../shared/common/sub-header/sub-header.component';
import { BusyIfDirective } from '../../../../shared/utils/busy-if.directive';
import { LocalizePipe } from '@shared/common/pipes/localize.pipe';
import { PermissionPipe } from '@shared/common/pipes/permission.pipe';
import { PermissionAnyPipe } from '@shared/common/pipes/permission-any.pipe';
import { LuxonFormatPipe } from '../../../../shared/utils/luxon-format.pipe';
import { RowActionsComponent } from '@app/shared/common/row-actions/row-actions.component';

@Component({
    templateUrl: './duty-periods.component.html',
    animations: [appModuleAnimation()],
    imports: [
        RowActionsComponent,
        SubHeaderComponent,
        BusyIfDirective,
        FormsModule,
        NgClass,
        TableModule,
        PaginatorModule,
        TieredMenu,
        Tooltip,
        CreateOrEditDutyPeriodModalComponent,
        LocalizePipe,
        PermissionPipe,
        PermissionAnyPipe,
        LuxonFormatPipe,
    ],
})
export class DutyPeriodsComponent extends AppComponentBase implements OnInit {
    private _dutyPeriodsService = inject(DutyPeriodsServiceProxy);
    private _dutiesService = inject(DutiesServiceProxy);

    readonly createOrEditModal = viewChild<CreateOrEditDutyPeriodModalComponent>('createOrEditModal');
    readonly dataTable = viewChild<Table>('dataTable');
    readonly paginator = viewChild<Paginator>('paginator');

    readonly filterText = signal<string>('');
    readonly activeMenuItems = signal<MenuItem[]>([]);

    /** ManageTimeSettings.EnableRosterDuty: on, a duty period has week rows instead of seven weekday duties. */
    readonly enableRosterDuty = signal<boolean>(false);

    /** Duty id -> name, for the weekday columns (the list rows only carry the duty ids). */
    readonly dutyNames = signal<Map<number, string>>(new Map<number, string>());

    /** The weekday duty columns, in legacy order: localization key and the row field holding the duty id. */
    readonly weekdayColumns: { labelKey: string; field: keyof DutyPeriodDto }[] = [
        { labelKey: 'SundayDuty', field: 'sundayDutyId' },
        { labelKey: 'MondayDuty', field: 'mondayDutyId' },
        { labelKey: 'TuesdayDuty', field: 'tuesdayDutyId' },
        { labelKey: 'WednesdayDuty', field: 'wednesdayDutyId' },
        { labelKey: 'ThursdayDuty', field: 'thursdayDutyId' },
        { labelKey: 'FridayDuty', field: 'fridayDutyId' },
        { labelKey: 'SaturdayDuty', field: 'saturdayDutyId' },
    ];

    ngOnInit(): void {
        // The list itself is not loaded here: the PrimeNG table's (onLazyLoad) triggers the first getDutyPeriods().
        this._dutyPeriodsService.getSettings().subscribe((settings) => {
            this.enableRosterDuty.set(settings.enableRosterDuty);
        });

        this._dutiesService
            .getAll(
                new GetAllDutiesInput({
                    filter: undefined,
                    isActive: undefined,
                    includeIds: undefined,
                    sorting: undefined,
                    maxResultCount: 1000,
                    skipCount: 0,
                })
            )
            .subscribe((result) => {
                this.dutyNames.set(new Map(result.items.map((duty) => [duty.id, duty.nameEn ?? ''])));
            });
    }

    dutyName(record: DutyPeriodDto, field: keyof DutyPeriodDto): string {
        const dutyId = record[field] as number | undefined;
        return dutyId ? (this.dutyNames().get(dutyId) ?? '') : '';
    }

    getDutyPeriods(event?: LazyLoadEvent): void {
        if (this.primengTableHelper.shouldResetPaging(event)) {
            this.paginator().changePage(0);
            // With no rows the paginator has no page to change to and fires nothing: load here instead.
            if (this.primengTableHelper.records() && this.primengTableHelper.records().length > 0) {
                return;
            }
        }

        this.primengTableHelper.showLoadingIndicator();

        this._dutyPeriodsService
            .getAll(
                new GetAllDutyPeriodsInput({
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
        this.getDutyPeriods({ first: this.paginator().getPage() * rows, rows } as LazyLoadEvent);
    }

    createDutyPeriod(): void {
        this.createOrEditModal().show();
    }

    showMenu(event: Event, record: DutyPeriodDto, menu: any): void {
        this.activeMenuItems.set(this.getMenuItems(record));
        menu.toggle(event);
    }

    getMenuItems(record: DutyPeriodDto): MenuItem[] {
        const items: MenuItem[] = [];

        if (this.permission.isGranted('Pages.TimeManagement.DutyPeriods.Edit')) {
            items.push({
                label: this.l('Edit'),
                icon: 'pi pi-pencil',
                command: () => this.createOrEditModal().show(record.id),
            });
        }

        if (this.permission.isGranted('Pages.TimeManagement.DutyPeriods.Create')) {
            items.push({
                label: this.l('CopyDutyPeriod'),
                icon: 'pi pi-copy',
                command: () => this.createOrEditModal().showCopy(record.id, record.nameEn),
            });
        }

        if (this.permission.isGranted('Pages.TimeManagement.DutyPeriods.Delete')) {
            items.push({
                label: this.l('Delete'),
                icon: 'pi pi-trash',
                command: () => this.deleteDutyPeriod(record),
            });
        }

        return items;
    }

    deleteDutyPeriod(record: DutyPeriodDto): void {
        this.message.confirm(
            this.l('SimpleLookupDeleteWarningMessage', record.nameEn),
            this.l('AreYouSure'),
            (isConfirmed) => {
                if (isConfirmed) {
                    this._dutyPeriodsService.delete(record.id).subscribe(() => {
                        this.reloadPage();
                        this.notify.success(this.l('SuccessfullyDeleted'));
                    });
                }
            }
        );
    }
}
