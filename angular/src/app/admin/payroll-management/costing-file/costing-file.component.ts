import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TableModule } from 'primeng/table';
import { Tooltip } from 'primeng/tooltip';
import { forkJoin, of } from 'rxjs';
import { finalize } from 'rxjs/operators';
import { appModuleAnimation } from '@shared/animations/routerTransition';
import { SubHeaderComponent } from '../../../shared/common/sub-header/sub-header.component';
import { BusyIfDirective } from '../../../../shared/utils/busy-if.directive';
import { LocalizePipe } from '@shared/common/pipes/localize.pipe';
import { PermissionPipe } from '@shared/common/pipes/permission.pipe';
import { LuxonFormatPipe } from '@shared/utils/luxon-format.pipe';
import { DateInputDirective } from '@shared/common/dates/date-input.directive';

import {
    CostingFileServiceProxy,
    CostingProcessStatusDto,
    PostJvServiceProxy,
} from '@shared/service-proxies/service-proxies';
import { FinanceScreenBase } from './finance-screen-base';
import { FinanceScreenApi, downloadBase64File } from './finance-screen-api';
import { FinanceRunStatusComponent } from './finance-run-status.component';
import { FinanceRunLogModalComponent } from './finance-run-log-modal.component';
import { CostingEmployeePickerModalComponent } from './costing-employee-picker-modal.component';
import { HelpPageDirective } from '@app/shared/help/help-page.directive';

/** Which run the status panel is following. */
type CostEngineProcess = 'costing' | 'postJv';

/**
 * Cost Engine screen. Ported from legacy HCM10.Web/UserControls/PayrollManagement/uscCostingFile.ascx, which holds
 * both the cost engine and the posting of the JV to Dynamics 365 (legacy hides its separate Post JV menu item).
 *
 * Generate Costing File and Post JV each queue a run on the server and return; the one status panel then follows
 * whichever was started last -- progress, the employee being processed, Stop, and "Show details" -- as legacy's
 * callback panel and timer did. Post JV needs a balanced Journal Voucher preview that is still current; the server
 * re-checks it before queuing.
 */
@Component({
    templateUrl: './costing-file.component.html',
    animations: [appModuleAnimation()],
    imports: [
        HelpPageDirective,
        SubHeaderComponent,
        BusyIfDirective,
        FormsModule,
        TableModule,
        Tooltip,
        LocalizePipe,
        PermissionPipe,
        LuxonFormatPipe,
        DateInputDirective,
        FinanceRunStatusComponent,
        FinanceRunLogModalComponent,
        CostingEmployeePickerModalComponent,
    ],
})
export class CostingFileComponent extends FinanceScreenBase implements OnInit {
    protected readonly api = inject(CostingFileServiceProxy);
    private readonly postJvApi = inject(PostJvServiceProxy);

    readonly activeProcess = signal<CostEngineProcess>('costing');

    readonly isCostingRunning = computed(() => this.isRunning() && this.activeProcess() === 'costing');
    readonly isPostJvRunning = computed(() => this.isRunning() && this.activeProcess() === 'postJv');

    /** Legacy Post JV: only a current, balanced preview of an area with FICompany and FIBank can be posted. */
    readonly canPost = computed(
        () =>
            this.canSubmit() &&
            !this.isRunning() &&
            this.selectedAreaIsFiConfigured() &&
            this.lines().length > 0 &&
            this.isBalanced() &&
            !!this.previewFingerprint()
    );

    readonly postBlockedReason = computed(() => {
        if (this.canPost() || !this.canSubmit() || this.isRunning()) {
            return '';
        }

        if (!this.previewFingerprint() || !this.lines().length) {
            return this.l('JournalVoucherPreviewRequired');
        }

        return this.isBalanced() ? '' : this.l('DebitCreditNotMatched');
    });

    override ngOnInit(): void {
        this.api.getPayrollAreasForLookup().subscribe((areas) => this.payrollAreas.set(areas));
        this.followLatestRun();
    }

    protected override statusApi(): FinanceScreenApi {
        return this.activeProcess() === 'postJv' ? this.postJvApi : this.api;
    }

    /** Clear Status needs CostingFile.Run on the cost engine API or PostJv.Post on Post JV's; use the one granted. */
    protected override clearStatusApi(): FinanceScreenApi {
        return this.permission.isGranted('Pages.PayrollManagement.CostingFile.Run') ? this.api : this.postJvApi;
    }

    /** Legacy "Generate Costing File" button. */
    generateCostingFile(): void {
        if (!this.canSubmit() || this.isRunning()) {
            return;
        }

        this.busy.set(true);
        this.api
            .generateCostingFile(this.buildInput())
            .pipe(finalize(() => this.busy.set(false)))
            .subscribe((started) => {
                this.activeProcess.set('costing');
                this.onRunQueued(started.message);
            });
    }

    /** Legacy "Export Costing File" button. */
    exportCostingFile(): void {
        if (!this.canSubmit()) {
            return;
        }

        this.busy.set(true);
        this.api
            .exportCostingFile(this.buildInput())
            .pipe(finalize(() => this.busy.set(false)))
            .subscribe((result) => downloadBase64File(result));
    }

    /** Legacy "Post JV" button. */
    postJournalVoucher(): void {
        if (!this.canPost()) {
            return;
        }

        this.message.confirm(this.l('PostJournalVoucher'), this.l('AreYouSure'), (isConfirmed) => {
            if (!isConfirmed) {
                return;
            }

            const input = this.buildInput();
            input.previewFingerprint = this.previewFingerprint();

            this.busy.set(true);
            this.postJvApi
                .postJournalVoucher(input)
                .pipe(finalize(() => this.busy.set(false)))
                .subscribe((started) => {
                    this.activeProcess.set('postJv');
                    this.onRunQueued(started.message);
                });
        });
    }

    /**
     * On opening the screen, show the run that is going, or else the one started last -- legacy's panel read the
     * one shared log. Post JV's status is only read when the user may see Post JV.
     */
    private followLatestRun(): void {
        const canSeePostJv = this.permission.isGranted('Pages.PayrollManagement.PostJv');

        forkJoin({
            costing: this.api.getProcessStatus(),
            postJv: canSeePostJv ? this.postJvApi.getProcessStatus() : of(undefined as CostingProcessStatusDto),
        }).subscribe(({ costing, postJv }) => {
            this.activeProcess.set(this.isPostJvLatest(costing, postJv) ? 'postJv' : 'costing');
            this.refreshStatus();
        });
    }

    private isPostJvLatest(costing: CostingProcessStatusDto, postJv: CostingProcessStatusDto | undefined): boolean {
        if (!postJv) {
            return false;
        }

        if (postJv.isRunning !== costing.isRunning) {
            return postJv.isRunning;
        }

        if (!postJv.startedAt) {
            return false;
        }

        return !costing.startedAt || postJv.startedAt > costing.startedAt;
    }
}
