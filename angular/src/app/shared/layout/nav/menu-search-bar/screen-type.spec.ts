import { screenTypeOf, TypedScreen } from './screen-type';

describe('screenTypeOf', () => {
    const typeOf = (route: string, key: string, pathKeys: string[] = [], module?: string) =>
        screenTypeOf({ route, key, pathKeys, module } as TypedScreen);

    it('tags a dashboard by its address', () => {
        expect(typeOf('/app/admin/payroll-dashboard', 'PayrollDashboards', ['ReportsAndAnalytics', 'ManagementAnalytics'])).toBe(
            'dashboard'
        );
    });

    it('tags the home pages as dashboards', () => {
        expect(typeOf('/app/main/home', 'Home', ['Home'])).toBe('dashboard');
        expect(typeOf('/app/main/ess', 'EssHome', ['EmployeeSelfService'])).toBe('dashboard');
    });

    it('tags a screen of the Reports module as a report', () => {
        expect(typeOf('/app/admin/reports/payroll/register', 'PayrollRegister', [], 'Reports')).toBe('report');
    });

    it('tags a screen under a reports sub-menu as a report', () => {
        expect(typeOf('/app/admin/salary-slip', 'SalarySlip', ['ReportsAndAnalytics', 'PayrollReports'])).toBe('report');
    });

    it('tags a report standing in another module as a report', () => {
        expect(typeOf('/app/admin/reports/analysis/applicant-search', 'ApplicantSearch', ['Recruitment', 'CandidateManagement'])).toBe(
            'report'
        );
    });

    it('tags a settings page as settings even inside Administration', () => {
        expect(typeOf('/app/admin/manage-self-service-settings', 'SelfServiceSettings', ['Administration', 'ApplicationManagement'])).toBe(
            'settings'
        );
        expect(typeOf('/app/admin/tenantSettings', 'Settings', ['Administration', 'ApplicationManagement'])).toBe('settings');
    });

    it('tags Visual Settings as settings though its address does not say so', () => {
        expect(typeOf('/app/admin/ui-customization', 'VisualSettings', ['Administration', 'ApplicationManagement'])).toBe('settings');
    });

    it('tags the engines as engines', () => {
        expect(typeOf('/app/admin/payroll-engine', 'PayrollEngine', ['PayrollAndBenefits', 'PayrollProcessing'])).toBe('engine');
        expect(typeOf('/app/admin/time-engine', 'TimeEngine', ['TimeAndAttendance', 'TimeProcessing'])).toBe('engine');
        expect(typeOf('/app/admin/project-cost-engine', 'ProjectCostEngine', ['ProjectManagement'])).toBe('engine');
    });

    it('tags the Cost Engine as an engine though its address is costing-file', () => {
        expect(typeOf('/app/admin/costing-file', 'CostingFile', ['PayrollAndBenefits', 'FinancialPosting'])).toBe('engine');
    });

    it('tags a screen under a Settings sub-menu as a master', () => {
        expect(typeOf('/app/admin/wagetypes', 'Wagetypes', ['PayrollAndBenefits', 'Settings'])).toBe('master');
    });

    it('tags reference data as a master, not as control panel', () => {
        expect(typeOf('/app/admin/banks', 'Banks', ['Administration', 'ReferenceData'])).toBe('master');
    });

    it('tags a screen of General Master Info as a master wherever the menu puts it', () => {
        expect(typeOf('/app/admin/assets', 'Assets', ['SomewhereElse'], 'GeneralMasterInfo')).toBe('master');
    });

    it('tags a lookup list in a module without sub-menus as a master', () => {
        expect(typeOf('/app/admin/incident-statuses', 'IncidentStatuses', ['HealthAndSafetyManagement'])).toBe('master');
        expect(typeOf('/app/admin/buildings', 'Buildings', ['AccommodationManagement'])).toBe('master');
    });

    it('tags the company structure as a master, but not its chart', () => {
        expect(typeOf('/app/admin/cost-centers', 'CostCenters', ['OrganizationManagement', 'CostAllocation'])).toBe('master');
        expect(typeOf('/app/admin/org-charts/organization', 'OrganizationChart', ['OrganizationManagement', 'OrganizationStructure'])).toBe(
            'transaction'
        );
    });

    it('tags the rest of Administration as control panel', () => {
        expect(typeOf('/app/admin/payroll-admin-tools', 'PayrollAdminTools', ['Administration', 'ApplicationManagement'])).toBe(
            'controlPanel'
        );
        expect(typeOf('/app/admin/users', 'Users', ['Administration', 'UserManagement'])).toBe('controlPanel');
    });

    it('tags an administration screen as control panel when only the catalogue says so', () => {
        expect(typeOf('/app/admin/request-masters', 'RequestMasters', [], 'Workflow')).toBe('controlPanel');
    });

    it('tags everything else as a transaction', () => {
        expect(typeOf('/app/admin/payroll-control-records', 'PayrollControlRecords', ['PayrollAndBenefits', 'PayrollControls'])).toBe(
            'transaction'
        );
        expect(typeOf('/app/admin/employee-accommodations', 'EmployeeAccommodations', ['AccommodationManagement'])).toBe('transaction');
    });
});
