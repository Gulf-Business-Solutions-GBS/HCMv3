import { Component, inject, output, signal, viewChild } from '@angular/core';
import { AppComponentBase } from '@shared/common/app-component-base';
import {
    CreateOrEditTimeEventDataSourceDto,
    TimeAttAPILookupDto,
    TimeAttendanceSourceType,
    TimeEventDataSourcesServiceProxy,
} from '@shared/service-proxies/service-proxies';
import { ModalDirective } from 'ngx-bootstrap/modal';
import { finalize } from 'rxjs/operators';
import { AppBsModalDirective } from '../../../../shared/common/appBsModal/app-bs-modal.directive';
import { FormsModule } from '@angular/forms';
import { ValidationMessagesComponent } from '../../../../shared/utils/validation-messages.component';
import { ButtonBusyDirective } from '../../../../shared/utils/button-busy.directive';
import { LocalizePipe } from '@shared/common/pipes/localize.pipe';
import { NameArFromNameEnDirective } from '@shared/utils/name-ar-from-name-en.directive';

@Component({
    selector: 'createOrEditTimeEventDataSourceModal',
    templateUrl: './create-or-edit-time-event-data-source-modal.component.html',
    imports: [NameArFromNameEnDirective, AppBsModalDirective, FormsModule, ValidationMessagesComponent, ButtonBusyDirective, LocalizePipe],
})
export class CreateOrEditTimeEventDataSourceModalComponent extends AppComponentBase {
    private _timeEventDataSourcesService = inject(TimeEventDataSourcesServiceProxy);

    readonly modal = viewChild<ModalDirective>('createOrEditModal');
    readonly modalSave = output<void>();

    readonly active = signal<boolean>(false);
    readonly saving = signal<boolean>(false);
    readonly timeEventDataSource = signal<CreateOrEditTimeEventDataSourceDto>(new CreateOrEditTimeEventDataSourceDto());
    readonly timeAttAPIs = signal<TimeAttAPILookupDto[]>([]);

    readonly sourceTypes = [
        { value: TimeAttendanceSourceType.Database, name: 'TimeAttendanceSourceType_Database' },
        { value: TimeAttendanceSourceType.BioTimeAPI, name: 'TimeAttendanceSourceType_BioTimeAPI' },
    ];

    show(timeEventDataSourceId?: number): void {
        this.active.set(true);
        this._timeEventDataSourcesService
            .getTimeAttAPIsForLookup()
            .subscribe((result) => this.timeAttAPIs.set(result));

        if (!timeEventDataSourceId) {
            const dto = new CreateOrEditTimeEventDataSourceDto();
            dto.isActive = false;
            dto.sourceType = TimeAttendanceSourceType.Database;
            this.timeEventDataSource.set(dto);
            this.modal().show();
        } else {
            this._timeEventDataSourcesService.getTimeEventDataSourceForEdit(timeEventDataSourceId).subscribe((result) => {
                this.timeEventDataSource.set(result.timeEventDataSource);
                this.modal().show();
            });
        }
    }

    onShown(): void {
        document.getElementById('TimeEventDataSource_Code')?.focus();
    }

    save(): void {
        this.saving.set(true);
        this._timeEventDataSourcesService
            .createOrEdit(this.timeEventDataSource())
            .pipe(finalize(() => this.saving.set(false)))
            .subscribe(() => {
                this.notify.info(this.l('SavedSuccessfully'));
                this.close();
                this.modalSave.emit();
            });
    }

    close(): void {
        this.active.set(false);
        this.modal().hide();
    }

    // Signal-friendly field updaters (keep template bindings immutable).
    updateField(field: keyof CreateOrEditTimeEventDataSourceDto, value: any): void {
        const current = this.timeEventDataSource();
        (current as any)[field] = value;
        const next = new CreateOrEditTimeEventDataSourceDto();
        Object.assign(next, current);
        this.timeEventDataSource.set(next);
    }
}
