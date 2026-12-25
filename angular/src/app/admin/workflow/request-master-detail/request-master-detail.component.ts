import { Component, OnInit, computed, inject, signal, viewChild } from '@angular/core';
import { FormsModule, NgForm } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { appModuleAnimation } from '@shared/animations/routerTransition';
import { AppComponentBase } from '@shared/common/app-component-base';
import {
    CreateOrEditRequestMasterDto,
    RequestMastersServiceProxy,
    WorkflowSecurityLevel,
} from '@shared/service-proxies/service-proxies';
import { finalize, tap } from 'rxjs/operators';
import { SubHeaderComponent } from '@app/shared/common/sub-header/sub-header.component';
import { BusyIfDirective } from '@shared/utils/busy-if.directive';
import { ButtonBusyDirective } from '@shared/utils/button-busy.directive';
import { LocalizePipe } from '@shared/common/pipes/localize.pipe';
import { RequestMasterFormComponent } from '../request-masters/request-master-form.component';
import { RequestMasterStepsComponent } from './request-master-steps/request-master-steps.component';

interface RequestMasterDetailTab {
    /** Goes in the URL fragment (`/request-masters/12#steps`), so a refresh keeps the tab. */
    id: string;
    labelKey: string;
    permission: string;
}

const REQUEST_MASTER_DETAIL_TABS: RequestMasterDetailTab[] = [
    { id: 'steps', labelKey: 'ApprovalSteps', permission: 'Pages.Workflow.RequestDetails' },
];

/**
 * One approval chain: its own fields, editable in place, and its steps in a tab below.
 *
 * <p>Replaces the standalone Request Details screen. A step is meaningless away from the chain it belongs to,
 * and keeping them apart meant configuring a chain took two screens and a dropdown to pair them back up --
 * with nothing stopping a step being filed against the wrong chain in between.</p>
 */
@Component({
    templateUrl: './request-master-detail.component.html',
    styleUrl: './request-master-detail.component.css',
    animations: [appModuleAnimation()],
    imports: [
        SubHeaderComponent,
        BusyIfDirective,
        ButtonBusyDirective,
        FormsModule,
        RequestMasterFormComponent,
        RequestMasterStepsComponent,
        LocalizePipe,
    ],
})
export class RequestMasterDetailComponent extends AppComponentBase implements OnInit {
    private _route = inject(ActivatedRoute);
    private _router = inject(Router);
    private _service = inject(RequestMastersServiceProxy);

    readonly requestMasterId = signal<number | undefined>(undefined);
    readonly requestMaster = signal<CreateOrEditRequestMasterDto>(new CreateOrEditRequestMasterDto());
    /** The chain's step count: read with the chain, then kept in step with the grid below as steps come and go. */
    readonly workflowSteps = signal<number>(0);
    readonly loaded = signal<boolean>(false);
    readonly loading = signal<boolean>(false);
    readonly saving = signal<boolean>(false);

    /**
     * Whether the fields can be changed. The page opens read-only -- looking a chain up should not leave it
     * one keystroke from being changed -- and only a user with the Edit permission is offered the button.
     */
    readonly editing = signal<boolean>(false);

    /** The chain as last loaded or saved, so Cancel can put back whatever was typed since. */
    private _saved: CreateOrEditRequestMasterDto | undefined;

    /** Code and name as last loaded or saved, so the title does not change while the name is being typed. */
    readonly savedCode = signal<string>('');
    readonly savedName = signal<string>('');

    readonly title = computed(() =>
        this.savedCode() ? `${this.savedCode()} - ${this.savedName()}` : this.l('RequestMasters')
    );

    readonly canEdit = this.permission.isGranted('Pages.Workflow.RequestMasters.Edit');
    readonly canCreate = this.permission.isGranted('Pages.Workflow.RequestMasters.Create');

    readonly form = viewChild<NgForm>('requestMasterForm');
    readonly steps = viewChild(RequestMasterStepsComponent);

    /** Set while a new chain is being saved because its first step was asked for. */
    private _addStepAfterLoad = false;

    readonly tabs = REQUEST_MASTER_DETAIL_TABS.filter((tab) => this.permission.isGranted(tab.permission));
    readonly activeTabId = signal<string | undefined>(this.tabs[0]?.id);

    ngOnInit(): void {
        this._route.paramMap.subscribe((params) => {
            const id = Number(params.get('id'));
            if (id) {
                this.requestMasterId.set(id);
                this.loadRequestMaster(id);
            } else if (params.get('id') === 'new') {
                this.startNew();
            }
        });

        // Browser back/forward and a refresh both land on the tab named in the fragment.
        this._route.fragment.subscribe((fragment) => {
            const requested = this.tabs.find((tab) => tab.id === fragment);
            this.activeTabId.set((requested ?? this.tabs[0])?.id);
        });
    }

    /**
     * A chain that does not exist yet (`/request-masters/new`). Same page as an existing one, steps list
     * included, so adding and editing look alike -- as the LHRMS detail view does. The page opens editable,
     * since there is nothing to look at.
     */
    private startNew(): void {
        if (!this.canCreate) {
            this.goBack();
            return;
        }

        this.requestMasterId.set(undefined);
        this.requestMaster.set(
            new CreateOrEditRequestMasterDto({
                securityLevel: WorkflowSecurityLevel.EmployeeOnly,
                autoCloseInDays: 0,
                dueInDays: 0,
            } as any)
        );
        this._saved = undefined;
        this.workflowSteps.set(0);
        this.setSavedTitle(undefined);
        this.editing.set(true);
        this.loaded.set(true);
    }

    /**
     * The steps list asked for a step on a chain that is not saved yet. A step is filed against a chain's id,
     * so the chain is saved first and the step dialog opens as soon as it has one.
     */
    addStepToNewChain(): void {
        if (!this.form()?.form.valid) {
            this.message.warn(this.l('CompleteChainBeforeAddingSteps'));
            return;
        }

        this._addStepAfterLoad = true;
        this.save();
    }

    loadRequestMaster(id: number): void {
        this.loading.set(true);
        this._service
            .getRequestMasterForEdit(id)
            .pipe(finalize(() => this.loading.set(false)))
            .subscribe((result) => {
                this.requestMaster.set(result.requestMaster);
                this.workflowSteps.set(result.workflowSteps ?? 0);
                this._saved = this.copy(result.requestMaster);
                this.editing.set(this.canEdit && this._route.snapshot.queryParamMap.get('edit') === 'true');
                this.dropEditParam();
                this.setSavedTitle(result.requestMaster);
                this.loaded.set(true);

                if (this._addStepAfterLoad) {
                    this._addStepAfterLoad = false;
                    this.steps()?.createRecord();
                }
            });
    }

    selectTab(tab: RequestMasterDetailTab): void {
        if (this.activeTabId() === tab.id) {
            return;
        }

        this.activeTabId.set(tab.id);
        // replaceUrl: switching tabs on one chain is not a separate place for the back button to visit.
        this._router.navigate([], { relativeTo: this._route, fragment: tab.id, replaceUrl: true });
    }

    save(): void {
        const isNew = !this.requestMasterId();
        if (isNew ? !this.canCreate : !this.canEdit) {
            return;
        }

        this.saving.set(true);
        this._service
            .createOrEdit(this.requestMaster())
            .pipe(
                finalize(() => this.saving.set(false)),
                // A refused save must not leave a step dialog waiting to open on the next load.
                tap({ error: () => (this._addStepAfterLoad = false) })
            )
            .subscribe((saved) => {
                this.notify.info(this.l('SavedSuccessfully'));

                if (isNew) {
                    // The page becomes the new chain's own: the route reloads it, with its numbered code.
                    this._router.navigate(['/app/admin/request-masters', saved.id], { replaceUrl: true });
                } else {
                    // Read back rather than kept as typed: a blank code was numbered by the server.
                    this.loadRequestMaster(saved.id);
                }
            });
    }

    goBack(): void {
        this._router.navigate(['/app/admin/request-masters']);
    }

    startEditing(): void {
        if (this.canEdit) {
            this.editing.set(true);
        }
    }

    /**
     * The list's Edit action opens this page with ?edit=true. Taken off once read, so a refresh or a shared
     * link opens the chain for viewing again rather than straight into editing.
     */
    private dropEditParam(): void {
        if (this._route.snapshot.queryParamMap.has('edit')) {
            this._router.navigate([], {
                relativeTo: this._route,
                queryParams: { edit: null },
                queryParamsHandling: 'merge',
                preserveFragment: true,
                replaceUrl: true,
            });
        }
    }

    /** Throws away unsaved changes and goes back to viewing. */
    cancelEditing(): void {
        // Nothing to go back to viewing on a chain that was never saved.
        if (!this.requestMasterId()) {
            this.goBack();
            return;
        }

        if (this._saved) {
            this.requestMaster.set(this.copy(this._saved));
        }
        this.editing.set(false);
    }

    /** A detached copy: the form writes into the object it is given, and the saved version must not follow it. */
    private copy(value: CreateOrEditRequestMasterDto): CreateOrEditRequestMasterDto {
        return CreateOrEditRequestMasterDto.fromJS(value.toJSON());
    }

    private setSavedTitle(requestMaster: CreateOrEditRequestMasterDto): void {
        this.savedCode.set(requestMaster?.code ?? '');
        this.savedName.set(requestMaster?.nameEn ?? '');
    }
}
