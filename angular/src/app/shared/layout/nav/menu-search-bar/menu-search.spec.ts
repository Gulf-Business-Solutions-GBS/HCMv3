import { searchScreens, SearchableScreen } from './menu-search';

describe('searchScreens', () => {
    const screen = (name: string, key: string, path: string[], route: string, code?: string): SearchableScreen => ({
        name,
        key,
        path,
        route,
        code,
    });

    const screens = [
        screen('Payroll Areas', 'PayrollAreas', ['Payroll Management'], '/app/admin/payroll-areas', 'PAY001'),
        screen('Wagetypes', 'WageTypes', ['Payroll Management'], '/app/admin/wage-types'),
        screen('Ticket Fares', 'TicketFares', ['Payroll Management'], '/app/admin/ticket-fares'),
        screen('Employee Loans', 'EmployeeLoans', ['Personnel Administration'], '/app/admin/employee-loans'),
        screen('Loan Types', 'LoanTypes', ['General Master Info'], '/app/admin/loan-types'),
        screen('Gratuity Accrual Summaries', 'GratuityAccrualSummaries', ['Payroll Management'], '/app/admin/gas'),
        screen('End of Service', 'EmployeeEndOfServices', ['Personnel Administration'], '/app/admin/eos'),
        screen('مناطق الرواتب', 'PayrollRegions', ['الرواتب'], '/app/admin/regions'),
    ];

    const find = (text: string, limit = 20) => searchScreens(screens, text, limit).map((s) => s.name);

    it('puts a name that starts with the text before one that only contains it', () => {
        expect(find('loan')).toEqual(['Loan Types', 'Employee Loans']);
    });

    it('finds the words in any order, partly typed', () => {
        expect(find('loan emp')).toEqual(['Employee Loans']);
    });

    it('ignores spaces and letter case', () => {
        expect(find('WAGE type')).toEqual(['Wagetypes']);
    });

    it('finds a screen by its code', () => {
        expect(find('pay001')).toEqual(['Payroll Areas']);
    });

    it('lists screens named after the text before those merely in that module', () => {
        const names = find('payroll');

        expect(names[0]).toBe('Payroll Areas');
        expect(names).toContain('Ticket Fares');
    });

    it('narrows a screen down by the module it is in', () => {
        expect(find('payroll fares')).toEqual(['Ticket Fares']);
    });

    it('understands the words legacy HRMS used', () => {
        expect(find('indemnity')).toEqual(['Gratuity Accrual Summaries', 'End of Service']);
        expect(find('separation')).toEqual(['End of Service']);
    });

    it('finds Arabic captions, in Arabic or in English', () => {
        expect(find('الرواتب')).toContain('مناطق الرواتب');
        expect(find('payroll regions')).toEqual(['مناطق الرواتب']);
    });

    it('returns nothing for no match or an empty text, and respects the limit', () => {
        expect(find('zzz')).toEqual([]);
        expect(find('  ')).toEqual([]);
        expect(find('payroll', 2).length).toBe(2);
    });
});
