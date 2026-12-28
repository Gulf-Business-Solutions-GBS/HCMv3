import { Component, OnInit, inject, viewChild, signal } from '@angular/core';
import { appModuleAnimation } from '@shared/animations/routerTransition';
import { AppComponentBase } from '@shared/common/app-component-base';
import {
    DisciplinaryTypeDto,
    DisciplinaryTypesServiceProxy,
    GetAllDisciplinaryTypesInput,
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
import { CreateOrEditDisciplinaryTypeModalComponent } from './create-or-edit-disciplinary-type-modal.component';
import { SubHeaderComponent } from '../../../shared/common/sub-header/sub-header.component';
import { BusyIfDirective } from '../../../../shared/utils/busy-if.directive';
import { LocalizePipe } from '@shared/common/pipes/localize.pipe';
import { PermissionPipe } from '@shared/common/pipes/permission.pipe';
import { PermissionAnyPipe } from '@shared/common/pipes/permission-any.pipe';
import { RowActionsComponent } from '@app/shared/common/row-actions/row-actions.component';

@Component({
    templateUrl: './disciplinary-types.component.html',
    animations: [appModuleAnimation()],
    imports: [
        RowActionsComponent,
        SubHeaderComponent,
        BusyIfDirective,
        FormsModule,
        TableModule,
        PaginatorModule,
        TieredMenu,
        Tooltip,
        RouterLink,
        CreateOrEditDisciplinaryTypeModalComponent,
        LocalizePipe,
        PermissionPipe,
        PermissionAnyPipe,
    ],
})
export class DisciplinaryTypesComponent extends AppComponentBase implements OnInit {
    private _disciplinaryTypesService = inject(DisciplinaryTypesServiceProxy);
    private _router = inject(Router);

    readonly createOrEditModal = viewChild<CreateOrEditDisciplinaryTypeModalComponent>('createOrEditModal');
    readonly dataTable = viewChild<Table>('dataTable');
    readonly paginator = viewChild<Paginator>('paginator');

    readonly filterText = signal<string>('');
    readonly activeMenuItems = signal<MenuItem[]>([]);

    ngOnInit(): void {
        // Intentionally empty: the PrimeNG table's (onLazyLoad) triggers the first getDisciplinaryTypes().
    }

    getDisciplinaryTypes(event?: LazyLoadEvent): void {
        if (this.primengTableHelper.shouldResetPaging(event)) {
            this.paginator().changePage(0);
            return;
        }

        this.primengTableHelper.showLoadingIndicator();

        this._disciplinaryTypesService
            .getAll(
                new GetAllDisciplinaryTypesInput({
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
        this.getDisciplinaryTypes({ first: this.paginator().getPage() * rows, rows } as LazyLoadEvent);
    }

    createDisciplinaryType(): void {
        this.createOrEditModal().show();
    }

    showMenu(event: Event, record: DisciplinaryTypeDto, menu: any): void {
        this.activeMenuItems.set(this.getMenuItems(record));
        menu.toggle(event);
    }

    getMenuItems(record: DisciplinaryTypeDto): MenuItem[] {
        // Details opens the type's own page, with its escalation steps as the Detail tab (as in LHRMS).
        const items: MenuItem[] = [
            {
                label: this.l('Details'),
                icon: 'pi pi-eye',
                command: () => this._router.navigate(['/app/admin/disciplinary-types', record.id]),
            },
        ];

        if (this.permission.isGranted('Pages.GeneralMasterInfo.DisciplinaryTypes.Edit')) {
            items.push({
                label: this.l('Edit'),
                icon: 'pi pi-pencil',
                command: () =>
                    this._router.navigate(['/app/admin/disciplinary-types', record.id], { queryParams: { edit: true } }),
            });
        }

        if (this.permission.isGranted('Pages.GeneralMasterInfo.DisciplinaryTypes.Delete')) {
            items.push({
                label: this.l('Delete'),
                icon: 'pi pi-trash',
                command: () => this.deleteDisciplinaryType(record),
            });
        }

        return items;
    }

    deleteDisciplinaryType(record: DisciplinaryTypeDto): void {
        this.message.confirm(
            this.l('DisciplinaryTypeDeleteWarningMessage', record.nameEn),
            this.l('AreYouSure'),
            (isConfirmed) => {
                if (isConfirmed) {
                    this._disciplinaryTypesService.delete(record.id).subscribe(() => {
                        this.reloadPage();
                        this.notify.success(this.l('SuccessfullyDeleted'));
                    });
                }
            }
        );
    }
}
