import { Component, inject, OnInit, signal, viewChild } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { appModuleAnimation } from '@shared/animations/routerTransition';
import { AppComponentBase } from '@shared/common/app-component-base';
import {
    CreateOrEditWorkflowGroupDto,
    WorkflowGroupDetailDto,
    WorkflowGroupsServiceProxy,
} from '@shared/service-proxies/service-proxies';
import { SubHeaderComponent } from '@app/shared/common/sub-header/sub-header.component';
import { LocalizePipe } from '@shared/common/pipes/localize.pipe';
import { PermissionPipe } from '@shared/common/pipes/permission.pipe';
import { CreateOrEditWorkflowGroupModalComponent } from '../workflow-groups/create-or-edit-workflow-group-modal.component';
import { WorkflowGroupDetailsComponent } from './workflow-group-details/workflow-group-details.component';
import { WorkflowGroupFieldAccessesComponent } from './workflow-group-field-accesses/workflow-group-field-accesses.component';
import { HelpPageDirective } from '@app/shared/help/help-page.directive';

/**
 * A workflow group as LHRMS shows it: the group's own fields on top, its detail lines beneath, and the
 * field access of whichever line is opened.
 */
@Component({
    templateUrl: './workflow-group-detail.component.html',
    animations: [appModuleAnimation()],
    imports: [
        HelpPageDirective,
        SubHeaderComponent,
        LocalizePipe,
        PermissionPipe,
        CreateOrEditWorkflowGroupModalComponent,
        WorkflowGroupDetailsComponent,
        WorkflowGroupFieldAccessesComponent,
    ],
})
export class WorkflowGroupDetailComponent extends AppComponentBase implements OnInit {
    private _route = inject(ActivatedRoute);
    private _router = inject(Router);
    private _service = inject(WorkflowGroupsServiceProxy);

    readonly editGroupModal = viewChild<CreateOrEditWorkflowGroupModalComponent>('editGroupModal');

    readonly workflowGroupId = signal<number | undefined>(undefined);
    readonly workflowGroup = signal<CreateOrEditWorkflowGroupDto | undefined>(undefined);
    /** The detail line whose field access is open, if any. */
    readonly fieldAccessLine = signal<WorkflowGroupDetailDto | undefined>(undefined);

    ngOnInit(): void {
        this._route.paramMap.subscribe((params) => {
            const id = Number(params.get('id'));
            if (id) {
                this.workflowGroupId.set(id);
                this.fieldAccessLine.set(undefined);
                this.loadWorkflowGroup(id);
            }
        });
    }

    goBack(): void {
        this._router.navigate(['/app/admin/workflow-groups']);
    }

    editGroup(): void {
        this.editGroupModal().show(this.workflowGroupId());
    }

    reloadGroup(): void {
        this.loadWorkflowGroup(this.workflowGroupId());
    }

    showFieldAccess(line: WorkflowGroupDetailDto): void {
        this.fieldAccessLine.set(line);
        setTimeout(() =>
            document.getElementById('WorkflowGroupFieldAccessCard')?.scrollIntoView({ behavior: 'smooth' })
        );
    }

    onLineDeleted(id: number): void {
        if (this.fieldAccessLine()?.id === id) {
            this.fieldAccessLine.set(undefined);
        }
    }

    private loadWorkflowGroup(id: number): void {
        this._service.getWorkflowGroupForEdit(id).subscribe((result) => {
            this.workflowGroup.set(result.workflowGroup);
        });
    }
}
