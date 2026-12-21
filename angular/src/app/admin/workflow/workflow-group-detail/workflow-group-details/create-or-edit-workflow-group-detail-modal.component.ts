import { Component, computed, inject, output, signal, viewChild } from '@angular/core';
import { AppComponentBase } from '@shared/common/app-component-base';
import {
    CreateOrEditWorkflowGroupDetailDto,
    GetAllRequestMastersInput,
    RequestMasterDto,
    RequestMastersServiceProxy,
    WorkflowGroupDetailsServiceProxy,
    WorkflowGroupRequestTypeDto,
    WorkflowRequestAction,
    WorkflowSubTypeOptionDto,
} from '@shared/service-proxies/service-proxies';
import { ModalDirective } from 'ngx-bootstrap/modal';
import { finalize } from 'rxjs/operators';
import { AppBsModalDirective } from '@shared/common/appBsModal/app-bs-modal.directive';
import { FormsModule } from '@angular/forms';
import { ValidationMessagesComponent } from '@shared/utils/validation-messages.component';
import { ButtonBusyDirective } from '@shared/utils/button-busy.directive';
import { LocalizePipe } from '@shared/common/pipes/localize.pipe';

@Component({
    selector: 'createOrEditWorkflowGroupDetailModal',
    templateUrl: './create-or-edit-workflow-group-detail-modal.component.html',
    imports: [AppBsModalDirective, FormsModule, ValidationMessagesComponent, ButtonBusyDirective, LocalizePipe],
})
export class CreateOrEditWorkflowGroupDetailModalComponent extends AppComponentBase {
    private _service = inject(WorkflowGroupDetailsServiceProxy);
    private _requestMastersService = inject(RequestMastersServiceProxy);

    readonly modal = viewChild<ModalDirective>('createOrEditModal');
    readonly modalSave = output<void>();

    readonly active = signal<boolean>(false);
    readonly saving = signal<boolean>(false);
    readonly record = signal<CreateOrEditWorkflowGroupDetailDto>(new CreateOrEditWorkflowGroupDetailDto());
    readonly requestMasters = signal<RequestMasterDto[]>([]);
    readonly requestTypes = signal<WorkflowGroupRequestTypeDto[]>([]);
    readonly requestSubTypes = signal<WorkflowSubTypeOptionDto[]>([]);
    readonly customSubTypes = signal<WorkflowSubTypeOptionDto[]>([]);

    /** The chosen request type's catalog entry: it decides the sub type caption and the custom sub type. */
    readonly selectedRequestType = computed(() =>
        this.requestTypes().find((type) => type.code === this.record().requestTypeName)
    );

    /** As in LHRMS the caption follows the request type: "Leave Type", "Document Type", "Violation Type" ... */
    readonly subTypeCaption = computed(() => this.l(this.selectedRequestType()?.subTypeCaptionKey || 'RequestSubType'));

    /** As in LHRMS Custom SubType shows only for a type that has one, where it is a leave type. */
    readonly showCustomSubType = computed(() => !!this.selectedRequestType()?.customSubTypeSource);

    /** A line may apply to one action only; left empty it applies to every action. */
    readonly requestActions = [
        { value: WorkflowRequestAction.New, name: 'New' },
        { value: WorkflowRequestAction.Amendment, name: 'Amendment' },
        { value: WorkflowRequestAction.Cancellation, name: 'Cancellation' },
        { value: WorkflowRequestAction.Return, name: 'Return' },
    ];

    show(workflowGroupId: number, id?: number): void {
        this.active.set(true);
        this.requestSubTypes.set([]);
        this.customSubTypes.set([]);

        this._requestMastersService
            .getAll(
                new GetAllRequestMastersInput({
                    maxResultCount: 1000,
                    skipCount: 0,
                    sorting: undefined,
                    filter: undefined,
                })
            )
            .subscribe((result) => this.requestMasters.set(result.items));

        this._service.getRequestTypes().subscribe((requestTypes) => {
            if (!id) {
                const record = new CreateOrEditWorkflowGroupDetailDto();
                record.workflowGroupId = workflowGroupId;
                this.requestTypes.set(requestTypes);
                this.record.set(record);
                this.modal().show();
                return;
            }

            this._service.getWorkflowGroupDetailForEdit(id).subscribe((result) => {
                const record = result.workflowGroupDetail;
                this.requestTypes.set(this.withStoredType(requestTypes, record.requestTypeName));
                this.record.set(record);
                this.loadSubTypes(record.requestTypeName);
                this.modal().show();
            });
        });
    }

    onShown(): void {
        document.getElementById('WorkflowGroupDetail_RequestTypeName')?.focus();
    }

    /** As in LHRMS: a different request type has different sub types, so both are cleared and reloaded. */
    onRequestTypeChange(requestTypeName: string): void {
        const next = new CreateOrEditWorkflowGroupDetailDto();
        Object.assign(next, this.record());
        next.requestTypeName = requestTypeName;
        next.requestSubTypeId = undefined;
        next.customSubTypeId = undefined;
        this.record.set(next);

        this.loadSubTypes(requestTypeName);
    }

    save(): void {
        this.saving.set(true);
        this._service
            .createOrEdit(this.record())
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

    updateField(field: keyof CreateOrEditWorkflowGroupDetailDto, value: any): void {
        const current = this.record();
        (current as any)[field] = value;
        const next = new CreateOrEditWorkflowGroupDetailDto();
        Object.assign(next, current);
        this.record.set(next);
    }

    private loadSubTypes(requestTypeName: string): void {
        this.requestSubTypes.set([]);
        this.customSubTypes.set([]);

        if (!requestTypeName) {
            return;
        }

        this._service.getRequestSubTypeOptions(requestTypeName).subscribe((options) => {
            if (this.record().requestTypeName === requestTypeName) {
                this.requestSubTypes.set(this.withStoredOption(options, this.record().requestSubTypeId));
            }
        });

        if (this.requestTypes().find((type) => type.code === requestTypeName)?.customSubTypeSource) {
            this._service.getCustomSubTypeOptions(requestTypeName).subscribe((options) => {
                if (this.record().requestTypeName === requestTypeName) {
                    this.customSubTypes.set(this.withStoredOption(options, this.record().customSubTypeId));
                }
            });
        }
    }

    /** Keeps a line's request type selectable when it is no longer (or never was) an active catalog entry. */
    private withStoredType(requestTypes: WorkflowGroupRequestTypeDto[], code: string): WorkflowGroupRequestTypeDto[] {
        if (!code || requestTypes.some((type) => type.code === code)) {
            return requestTypes;
        }

        return [...requestTypes, new WorkflowGroupRequestTypeDto({ code, nameEn: code, nameAr: code } as any)];
    }

    /** Keeps a line's sub type selectable when the dropdown no longer offers it, e.g. a deactivated leave type. */
    private withStoredOption(options: WorkflowSubTypeOptionDto[], id: number | undefined): WorkflowSubTypeOptionDto[] {
        if (id === undefined || id === null || options.some((option) => option.id === id)) {
            return options;
        }

        return [...options, new WorkflowSubTypeOptionDto({ id, nameEn: String(id), nameAr: String(id) } as any)];
    }
}
