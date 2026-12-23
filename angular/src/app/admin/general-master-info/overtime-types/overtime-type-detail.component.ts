import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { appModuleAnimation } from '@shared/animations/routerTransition';
import { AppComponentBase } from '@shared/common/app-component-base';
import {
    CreateOrEditOvertimeTypeDto,
    GetAllWageTypesInput,
    OvertimeTypesServiceProxy,
    WageTypeDto,
    WageTypesServiceProxy,
} from '@shared/service-proxies/service-proxies';
import { finalize } from 'rxjs/operators';
import { SubHeaderComponent } from '@app/shared/common/sub-header/sub-header.component';
import { BusyIfDirective } from '@shared/utils/busy-if.directive';
import { ButtonBusyDirective } from '@shared/utils/button-busy.directive';
import { ValidationMessagesComponent } from '@shared/utils/validation-messages.component';
import { LocalizePipe } from '@shared/common/pipes/localize.pipe';
import { OvertimeTypeDetailsTabComponent } from './overtime-type-details-tab.component';
import { NameArFromNameEnDirective } from '@shared/utils/name-ar-from-name-en.directive';

/**
 * One overtime type, laid out as in LHRMS: its own fields, with its dated rate rows (Detail) as a tab below
 * rather than as a separate menu item.
 */
@Component({
    templateUrl: './overtime-type-detail.component.html',
    styleUrl:
        '../../payroll-management/absence-deduction-rules/absence-deduction-rule-detail/absence-deduction-rule-detail.component.css',
    animations: [appModuleAnimation()],
    imports: [
        NameArFromNameEnDirective,
        SubHeaderComponent,
        BusyIfDirective,
        ButtonBusyDirective,
        FormsModule,
        ValidationMessagesComponent,
        OvertimeTypeDetailsTabComponent,
        LocalizePipe,
    ],
})
export class OvertimeTypeDetailComponent extends AppComponentBase implements OnInit {
    private _route = inject(ActivatedRoute);
    private _router = inject(Router);
    private _overtimeTypesService = inject(OvertimeTypesServiceProxy);
    private _wageTypesService = inject(WageTypesServiceProxy);

    readonly typeId = signal<number | undefined>(undefined);
    readonly overtimeType = signal<CreateOrEditOvertimeTypeDto>(new CreateOrEditOvertimeTypeDto());

    /** The wage type the payroll pays this overtime through; without one the payroll skips it. */
    readonly wageTypes = signal<WageTypeDto[]>([]);
    readonly loaded = signal<boolean>(false);
    readonly loading = signal<boolean>(false);
    readonly saving = signal<boolean>(false);

    /** The page opens read-only; only a user with the Edit permission is offered the Edit button. */
    readonly editing = signal<boolean>(false);

    /** The type as last loaded or saved, so Cancel can put back whatever was typed since. */
    private _saved: CreateOrEditOvertimeTypeDto | undefined;

    /** Code and name as last loaded or saved, so the title does not change while the name is being typed. */
    readonly savedCode = signal<string>('');
    readonly savedName = signal<string>('');

    readonly title = computed(() =>
        this.savedCode() ? `${this.savedCode()} - ${this.savedName()}` : this.savedName() || this.l('OvertimeTypes')
    );

    readonly canEdit = this.permission.isGranted('Pages.GeneralMasterInfo.OvertimeTypes.Edit');
    readonly canSeeDetails = this.permission.isGranted('Pages.GeneralMasterInfo.OvertimeTypeDetails');

    ngOnInit(): void {
        this._wageTypesService
            .getAll(new GetAllWageTypesInput({ maxResultCount: 1000, skipCount: 0, sorting: 'Code ASC', filter: undefined }))
            .subscribe((result) => this.wageTypes.set(result.items ?? []));

        this._route.paramMap.subscribe((params) => {
            const id = Number(params.get('id'));
            if (id) {
                this.typeId.set(id);
                this.loadType(id);
            }
        });
    }

    loadType(id: number): void {
        this.loading.set(true);
        this._overtimeTypesService
            .getOvertimeTypeForEdit(id)
            .pipe(finalize(() => this.loading.set(false)))
            .subscribe((result) => {
                this.overtimeType.set(result.overtimeType);
                this._saved = this.copy(result.overtimeType);
                this.editing.set(this.canEdit && this._route.snapshot.queryParamMap.get('edit') === 'true');
                this.dropEditParam();
                this.setSavedTitle(result.overtimeType);
                this.loaded.set(true);
            });
    }

    updateField(field: keyof CreateOrEditOvertimeTypeDto, value: any): void {
        const next = this.copy(this.overtimeType());
        (next as any)[field] = value;
        this.overtimeType.set(next);
    }

    save(): void {
        if (!this.canEdit) {
            return;
        }

        this.saving.set(true);
        this._overtimeTypesService
            .createOrEdit(this.overtimeType())
            .pipe(finalize(() => this.saving.set(false)))
            .subscribe(() => {
                this.setSavedTitle(this.overtimeType());
                this._saved = this.copy(this.overtimeType());
                this.editing.set(false);
                this.notify.info(this.l('SavedSuccessfully'));
            });
    }

    goBack(): void {
        this._router.navigate(['/app/admin/overtime-types']);
    }

    startEditing(): void {
        if (this.canEdit) {
            this.editing.set(true);
        }
    }

    /** Throws away unsaved changes and goes back to viewing. */
    cancelEditing(): void {
        if (this._saved) {
            this.overtimeType.set(this.copy(this._saved));
        }
        this.editing.set(false);
    }

    /** The list's Edit action opens this page with ?edit=true; taken off once read so a refresh only views. */
    private dropEditParam(): void {
        if (this._route.snapshot.queryParamMap.has('edit')) {
            this._router.navigate([], {
                relativeTo: this._route,
                queryParams: { edit: null },
                queryParamsHandling: 'merge',
                replaceUrl: true,
            });
        }
    }

    /** A detached copy: the form writes into the object it is given, and the saved version must not follow it. */
    private copy(value: CreateOrEditOvertimeTypeDto): CreateOrEditOvertimeTypeDto {
        return CreateOrEditOvertimeTypeDto.fromJS(value.toJSON());
    }

    private setSavedTitle(value: CreateOrEditOvertimeTypeDto): void {
        this.savedCode.set(value?.code ?? '');
        this.savedName.set(value?.nameEn ?? '');
    }
}
