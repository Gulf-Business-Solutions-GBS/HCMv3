import { Component, computed, input, output } from '@angular/core';
import { AppComponentBase } from '@shared/common/app-component-base';
import { LocalizePipe } from '@shared/common/pipes/localize.pipe';
import { LuxonFormatPipe } from '@shared/utils/luxon-format.pipe';
import { CostingProcessStatusDto, FinanceRunStatus } from '@shared/service-proxies/service-proxies';
import {
    ENGINE_RUN_RING_CIRCUMFERENCE,
    ENGINE_RUN_RING_RADIUS,
    engineRunRingDashOffset,
} from '@app/shared/common/engine-run-progress/engine-run-ring';

/**
 * Legacy status panel of uscCostingFile.ascx (CalculateProcessStatus, lines 2484-2585; status label, lines
 * 2117-2184): the status text, the progress ring, the employee being processed, the estimate, and the All /
 * Successful / Failed counters with "Show details". Shared by the Costing File and Post JV screens.
 *
 * Laid out like the Payroll Engine's Run Progress ([ringLayout] of engine-run-progress), whose styles it reuses. The
 * finance runs report a different status DTO, with no skipped count and no elapsed time, so those are not shown.
 */
@Component({
    selector: 'financeRunStatus',
    templateUrl: './finance-run-status.component.html',
    styleUrls: ['../../../shared/common/engine-run-progress/engine-run-progress.component.css'],
    imports: [LocalizePipe, LuxonFormatPipe],
})
export class FinanceRunStatusComponent extends AppComponentBase {
    readonly status = input<CostingProcessStatusDto | undefined>(undefined);

    /** Legacy "Show details": opens the per-employee / per-batch log. */
    readonly showDetails = output<void>();

    /** Asks the host screen to read the status again. */
    readonly refresh = output<void>();

    readonly ringRadius = ENGINE_RUN_RING_RADIUS;
    readonly ringCircumference = ENGINE_RUN_RING_CIRCUMFERENCE;
    readonly ringDashOffset = engineRunRingDashOffset;

    readonly statusKey = computed(() => {
        switch (this.status()?.runStatus) {
            case FinanceRunStatus.Running:
                return 'EngineRunStatus_Running';
            case FinanceRunStatus.Completed:
                return 'EngineRunStatus_Completed';
            case FinanceRunStatus.CompletedWithErrors:
                return 'EngineRunStatus_CompletedWithErrors';
            case FinanceRunStatus.Stopped:
                return 'EngineRunStatus_Aborted';
            case FinanceRunStatus.Interrupted:
                return 'EngineRunInterrupted';
            default:
                return '';
        }
    });

    /** A finished run is 100%, even when another engine has since emptied the log the server works it out from. */
    readonly progress = computed(() => {
        const status = this.status();
        if (
            status?.runStatus === FinanceRunStatus.Completed ||
            status?.runStatus === FinanceRunStatus.CompletedWithErrors
        ) {
            return 100;
        }

        return Math.max(0, Math.min(100, status?.progressPercent ?? 0));
    });

    readonly remainingRecords = computed(() => {
        const status = this.status();
        return Math.max(0, (status?.noOfEmployee ?? 0) - (status?.totalRecords ?? 0));
    });

    /** Legacy's "hh : mm" estimate. */
    readonly remainingText = computed(() => {
        const minutes = this.status()?.remainingMinutes;
        if (minutes === undefined || minutes === null || minutes < 0) {
            return '';
        }

        const hours = Math.floor(minutes / 60);
        const rest = Math.round(minutes % 60);
        return `${hours.toString().padStart(2, '0')}h : ${rest.toString().padStart(2, '0')}m`;
    });
}
