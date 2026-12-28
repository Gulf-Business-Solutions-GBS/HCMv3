import { PayrollPeriodState } from '@shared/service-proxies/service-proxies';

/** The three things a control record can do, in the order the buttons stand. */
export type PayrollControlAction = 'lock' | 'release' | 'exit';

/**
 * Which of the three a period can use, exactly as legacy enabled them.
 *
 * A period not started, or reopened to correct data, can only be locked. A locked period can be released back
 * for correction or exited. A period already exited can only be locked again, which starts the next month.
 */
export function isPayrollControlActionAllowed(action: PayrollControlAction, state: PayrollPeriodState | undefined): boolean {
    const locked = state === PayrollPeriodState.ReleasedForPayroll;
    return action === 'lock' ? !locked : locked;
}
