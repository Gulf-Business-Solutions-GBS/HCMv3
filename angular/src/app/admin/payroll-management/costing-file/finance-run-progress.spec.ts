import { FinanceRunStatus } from '@shared/service-proxies/service-proxies';
import { financeRunProgress } from './finance-run-progress';

describe('financeRunProgress', () => {
    const run = (runStatus: FinanceRunStatus, noOfEmployee: number, totalRecords: number, progressPercent: number) =>
        financeRunProgress({
            runStatus,
            isRunning: runStatus === FinanceRunStatus.Running,
            noOfEmployee,
            totalRecords,
            progressPercent,
        });

    it('reports the percentage and what is left while running', () => {
        expect(run(FinanceRunStatus.Running, 186, 93, 50)).toEqual({ percent: 50, remaining: 93 });
    });

    it('is 100% once completed, even when the log is empty or holds another run', () => {
        expect(run(FinanceRunStatus.Completed, 6, 186, 100)).toEqual({ percent: 100, remaining: 0 });
        expect(run(FinanceRunStatus.CompletedWithErrors, 0, 186, 0)).toEqual({ percent: 100, remaining: 0 });
    });

    it('keeps the real position of a stopped run', () => {
        expect(run(FinanceRunStatus.Stopped, 200, 50, 25)).toEqual({ percent: 25, remaining: 150 });
    });

    it('does not claim 100% for a stopped run whose log was overwritten', () => {
        expect(run(FinanceRunStatus.Stopped, 6, 50, 100)).toEqual({ percent: undefined, remaining: undefined });
    });
});
