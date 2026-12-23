import { Component, inject, output, signal, viewChild } from '@angular/core';
import { AppComponentBase } from '@shared/common/app-component-base';
import {
    CreateOrEditProjectDto,
    GetAllSimpleLookupsInput,
    GetAllWageTypesInput,
    ProjectTypesServiceProxy,
    ProjectsServiceProxy,
    SimpleLookupDto,
    WageTypeDto,
    WageTypesServiceProxy,
} from '@shared/service-proxies/service-proxies';
import { ModalDirective } from 'ngx-bootstrap/modal';
import { finalize } from 'rxjs/operators';
import { AppBsModalDirective } from '@shared/common/appBsModal/app-bs-modal.directive';
import { FormsModule } from '@angular/forms';
import { ValidationMessagesComponent } from '@shared/utils/validation-messages.component';
import { ButtonBusyDirective } from '@shared/utils/button-busy.directive';
import { LocalizePipe } from '@shared/common/pipes/localize.pipe';
import { DateTime } from 'luxon';
import { DateInputDirective } from '@shared/common/dates/date-input.directive';
import { NameArFromNameEnDirective } from '@shared/utils/name-ar-from-name-en.directive';

/** One row of the Project Wage Types grid; the key identifies it on screen. */
interface WageTypeRow {
    key: number;
    wageTypeId?: number;
}

@Component({
    selector: 'createOrEditProjectModal',
    templateUrl: './create-or-edit-project-modal.component.html',
    imports: [
        NameArFromNameEnDirective,
        DateInputDirective,
        AppBsModalDirective,
        FormsModule,
        ValidationMessagesComponent,
        ButtonBusyDirective,
        LocalizePipe,
    ],
})
export class CreateOrEditProjectModalComponent extends AppComponentBase {
    private _service = inject(ProjectsServiceProxy);
    private _projectTypesService = inject(ProjectTypesServiceProxy);
    private _wageTypesService = inject(WageTypesServiceProxy);

    readonly modal = viewChild<ModalDirective>('createOrEditModal');
    readonly modalSave = output<void>();

    readonly active = signal<boolean>(false);
    readonly saving = signal<boolean>(false);
    readonly record = signal<CreateOrEditProjectDto>(new CreateOrEditProjectDto());
    readonly projectTypes = signal<SimpleLookupDto[]>([]);
    /** Active wage types only, as the LHRMS lookup filtered on Status = 1. */
    readonly wageTypes = signal<WageTypeDto[]>([]);
    readonly wageTypeRows = signal<WageTypeRow[]>([]);

    private _nextKey = 1;

    show(id?: number): void {
        this.active.set(true);

        this._projectTypesService
            .getAll(
                new GetAllSimpleLookupsInput({
                    maxResultCount: 1000,
                    skipCount: 0,
                    sorting: undefined,
                    filter: undefined,
                })
            )
            .subscribe((result) => this.projectTypes.set(result.items));

        this.wageTypeRows.set([]);
        this._wageTypesService
            .getAll(new GetAllWageTypesInput({ maxResultCount: 1000, skipCount: 0, sorting: 'Code', filter: undefined }))
            .subscribe((result) => this.wageTypes.set(result.items.filter((w) => w.status)));

        if (!id) {
            this.record.set(new CreateOrEditProjectDto());
            this.modal().show();
        } else {
            this._service.getProjectForEdit(id).subscribe((result) => {
                this.record.set(result.project);
                this.wageTypeRows.set(
                    (result.project.wageTypeIds ?? []).map((wageTypeId) => ({ key: this._nextKey++, wageTypeId }))
                );
                this.modal().show();
            });
        }
    }

    onShown(): void {
        document.getElementById('Project_NameEn')?.focus();
    }

    save(): void {
        const input = new CreateOrEditProjectDto();
        Object.assign(input, this.record());
        input.wageTypeIds = this.wageTypeRows().map((row) => row.wageTypeId);

        this.saving.set(true);
        this._service
            .createOrEdit(input)
            .pipe(finalize(() => this.saving.set(false)))
            .subscribe(() => {
                this.notify.info(this.l('SavedSuccessfully'));
                this.close();
                this.modalSave.emit();
            });
    }

    addWageType(): void {
        this.wageTypeRows.update((rows) => [...rows, { key: this._nextKey++ }]);
    }

    updateWageType(key: number, wageTypeId: number): void {
        this.wageTypeRows.update((rows) => rows.map((row) => (row.key === key ? { ...row, wageTypeId } : row)));
    }

    removeWageType(key: number): void {
        this.wageTypeRows.update((rows) => rows.filter((row) => row.key !== key));
    }

    /** A wage type may appear once per project, so other rows' choices are left out of each list. */
    wageTypeOptions(row: WageTypeRow): WageTypeDto[] {
        const taken = new Set(
            this.wageTypeRows()
                .filter((other) => other.key !== row.key && other.wageTypeId)
                .map((other) => other.wageTypeId)
        );
        return this.wageTypes().filter((w) => !taken.has(w.id) || w.id === row.wageTypeId);
    }

    close(): void {
        this.active.set(false);
        this.modal().hide();
    }

    updateField(field: keyof CreateOrEditProjectDto, value: any): void {
        const current = this.record();
        (current as any)[field] = value;
        const next = new CreateOrEditProjectDto();
        Object.assign(next, current);
        this.record.set(next);
    }

    updateDateField(field: keyof CreateOrEditProjectDto, value: string): void {
        const current = this.record();
        (current as any)[field] = value ? DateTime.fromISO(value) : (undefined as any);
        const next = new CreateOrEditProjectDto();
        Object.assign(next, current);
        this.record.set(next);
    }
}
