import { PayrollPeriodState } from '@shared/service-proxies/service-proxies';
import { isPayrollControlActionAllowed } from './payroll-control-record-actions';

describe('Payroll control record actions', () => {
    const open = PayrollPeriodState.ReleasedForCorrection;
    const locked = PayrollPeriodState.ReleasedForPayroll;
    const closed = PayrollPeriodState.Closed;

    describe('isPayrollControlActionAllowed', () => {
        it('should allow only Lock on a period that has not been started', () => {
            expect(isPayrollControlActionAllowed('lock', undefined)).toBeTrue();
            expect(isPayrollControlActionAllowed('release', undefined)).toBeFalse();
            expect(isPayrollControlActionAllowed('exit', undefined)).toBeFalse();
        });

        it('should allow only Lock on a period released for correction', () => {
            expect(isPayrollControlActionAllowed('lock', open)).toBeTrue();
            expect(isPayrollControlActionAllowed('release', open)).toBeFalse();
            expect(isPayrollControlActionAllowed('exit', open)).toBeFalse();
        });

        it('should allow Release and Exit, not Lock, on a locked period', () => {
            expect(isPayrollControlActionAllowed('lock', locked)).toBeFalse();
            expect(isPayrollControlActionAllowed('release', locked)).toBeTrue();
            expect(isPayrollControlActionAllowed('exit', locked)).toBeTrue();
        });

        it('should allow only Lock on a period already exited', () => {
            expect(isPayrollControlActionAllowed('lock', closed)).toBeTrue();
            expect(isPayrollControlActionAllowed('release', closed)).toBeFalse();
            expect(isPayrollControlActionAllowed('exit', closed)).toBeFalse();
        });
    });
});
