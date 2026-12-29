import { CostingProcessStatusDto, FinanceRunStatus } from '@shared/service-proxies/service-proxies';

export interface FinanceRunProgress {
    /** 0 to 100, or undefined when it cannot be told. */
    percent: number | undefined;

    /** Records left, or undefined when it cannot be told. */
    remaining: number | undefined;
}

/**
 * Progress of a cost engine or Post JV run. The server works the percentage out from noOfEmployee, which it reads
 * from a log the Project Cost Engine also writes to, so once a run has ended that total can belong to another run.
 * A completed run is therefore 100% whatever the log says, and a stopped one is unknown if the total is too small.
 */
export function financeRunProgress(
    status: Pick<CostingProcessStatusDto, 'runStatus' | 'isRunning' | 'noOfEmployee' | 'totalRecords' | 'progressPercent'>
): FinanceRunProgress {
    if (
        status.runStatus === FinanceRunStatus.Completed ||
        status.runStatus === FinanceRunStatus.CompletedWithErrors
    ) {
        return { percent: 100, remaining: 0 };
    }

    const percent = Math.max(0, Math.min(100, status.progressPercent ?? 0));
    const total = status.noOfEmployee ?? 0;
    const done = status.totalRecords ?? 0;
    if (total > 0 && total >= done) {
        return { percent, remaining: total - done };
    }

    return { percent: status.isRunning ? percent : undefined, remaining: undefined };
}
