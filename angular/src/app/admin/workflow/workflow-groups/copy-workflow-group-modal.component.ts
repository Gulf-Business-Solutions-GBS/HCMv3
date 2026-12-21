import { Component, inject, output, signal, viewChild } from '@angular/core';
import { AppComponentBase } from '@shared/common/app-component-base';
import {
    CopyWorkflowGroupInput,
    GetAllWorkflowGroupsInput,
    WorkflowGroupDto,
    WorkflowGroupsServiceProxy,
} from '@shared/service-proxies/service-proxies';
import { ModalDirective } from 'ngx-bootstrap/modal';
import { finalize } from 'rxjs/operators';
import { AppBsModalDirective } from '@shared/common/appBsModal/app-bs-modal.directive';
import { FormsModule } from '@angular/forms';
import { ValidationMessagesComponent } from '@shared/utils/validation-messages.component';
import { ButtonBusyDirective } from '@shared/utils/button-busy.directive';
import { LocalizePipe } from '@shared/common/pipes/localize.pipe';

/**
 * LHRMS "Copy Workflow Group" popup: pick the group to copy and name the new one. The copy takes the
 * source's detail lines and their field access.
 */
@Component({
    selector: 'copyWorkflowGroupModal',
    templateUrl: './copy-workflow-group-modal.component.html',
    imports: [AppBsModalDirective, FormsModule, ValidationMessagesComponent, ButtonBusyDirective, LocalizePipe],
})
export class CopyWorkflowGroupModalComponent extends AppComponentBase {
    private _service = inject(WorkflowGroupsServiceProxy);

    readonly modal = viewChild<ModalDirective>('copyModal');
    readonly modalSave = output<void>();

    readonly active = signal<boolean>(false);
    readonly saving = signal<boolean>(false);
    readonly workflowGroups = signal<WorkflowGroupDto[]>([]);
    readonly workflowGroupId = signal<number | undefined>(undefined);
    readonly nameEn = signal<string>('');
    readonly nameAr = signal<string>('');

    show(workflowGroupId?: number): void {
        this.workflowGroupId.set(workflowGroupId);
        this.nameEn.set('');
        this.nameAr.set('');
        this.active.set(true);

        this._service
            .getAll(
                new GetAllWorkflowGroupsInput({
                    filter: undefined,
                    sorting: 'nameEn',
                    maxResultCount: 1000,
                    skipCount: 0,
                })
            )
            .subscribe((result) => {
                this.workflowGroups.set(result.items);
                this.modal().show();
            });
    }

    onShown(): void {
        document
            .getElementById(this.workflowGroupId() ? 'CopyWorkflowGroup_NameEn' : 'CopyWorkflowGroup_Source')
            ?.focus();
    }

    /** As on the group itself: an empty Arabic name takes the English one. */
    fillNameAr(): void {
        if (this.nameEn() && !this.nameAr()) {
            this.nameAr.set(this.nameEn());
        }
    }

    save(): void {
        this.saving.set(true);
        this._service
            .copy(
                new CopyWorkflowGroupInput({
                    workflowGroupId: this.workflowGroupId(),
                    nameEn: this.nameEn(),
                    nameAr: this.nameAr(),
                })
            )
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
}
