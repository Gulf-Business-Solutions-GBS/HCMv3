/** A sub-menu of a module. With no name its screens stand directly under the module. */
export interface MenuGroupLayout {
    /** Localization key. */
    name: string;
    /** Routes, as in AppNavigationService, in display order. */
    screens: string[];
}

export interface MenuModuleLayout {
    /** Localization key, and the module's identity. */
    name: string;
    icon: string;
    groups: MenuGroupLayout[];
}

/**
 * WHERE EACH SCREEN STANDS in the burger menu, the top menu and the left menu: module, sub-menu, screen.
 *
 * Modules, sub-menus and their order are those of the approved "Pinnacle HRMS Proposed Menu Structure" sheet.
 * The ten modules after Administration are the exception: they are menus of their own, as in the legacy HRMS,
 * holding the screens that menu holds there, in its order, with the screens only V3 has at the end.
 * Sub-menus that V3 has no screen for yet are left out; V3 screens the sheet does not know stand at the end of the
 * closest sub-menu, or in one of their own before Settings.
 *
 * Only the position is decided here. What a screen is called, its icon and who may open it stay in
 * AppNavigationService, and its code stays in the folder of the module that owns it.
 *
 * Adding a screen to AppNavigationService? Add its route here too; a unit test fails until it is.
 */
export const MENU_LAYOUT: MenuModuleLayout[] = [
    {
        name: 'Home',
        icon: 'flaticon-home',
        groups: [
            {
                name: '',
                screens: [
                    '/app/main/home',
                    '/app/admin/hostDashboard',
                    '/app/main/ai-assistant',
                ],
            },
            {
                name: 'MyTasks',
                screens: [
                    '/app/main/ess/inbox',
                ],
            },
            {
                name: 'GettingStarted',
                screens: [
                    '/app/admin/go-live-payroll-setup',
                    '/app/admin/go-live-workflow-setup',
                ],
            },
        ],
    },
    {
        name: 'PeopleManagement',
        icon: 'flaticon-users',
        groups: [
            {
                name: 'EmployeeRecords',
                screens: [
                    '/app/admin/employees',
                    '/app/admin/employee-workbench',
                    '/app/admin/employee-documents',
                    '/app/admin/employee-dependants',
                    '/app/admin/employee-educations',
                    '/app/admin/employee-certifications',
                    '/app/admin/employee-relationships',
                    '/app/admin/employee-work-experiences',
                    '/app/admin/org-charts/employee',
                ],
            },
            {
                name: 'EmploymentManagement',
                screens: [
                    '/app/admin/employee-banks',
                    '/app/admin/employee-time-policies',
                    '/app/admin/employee-delegations',
                    '/app/admin/employee-extd-work-locations',
                    '/app/admin/employee-dotted-line-managers',
                ],
            },
            {
                name: 'EmployeeLifecycle',
                screens: [
                    '/app/admin/employee-rejoins',
                    '/app/admin/employee-separations',
                    '/app/admin/employee-fnf-payments',
                ],
            },
            {
                name: 'PersonnelManagement',
                screens: [
                    '/app/admin/employee-assets',
                    '/app/admin/employee-disciplinaries',
                    '/app/admin/employee-non-payroll-trans',
                ],
            },
            {
                name: 'EmployeeServices',
                screens: [
                    '/app/admin/employee-letter-requests',
                ],
            },
            {
                name: 'Communications',
                screens: [
                    '/app/admin/announcements',
                ],
            },
            {
                name: 'GovernmentRelations',
                screens: [
                    '/app/admin/employee-visa-infos',
                    '/app/admin/business-types',
                    '/app/admin/govt-job-categories',
                    '/app/admin/govt-job-titles',
                    '/app/admin/organization-documents',
                    '/app/admin/org-policies',
                    '/app/admin/signatories',
                    '/app/admin/sponsors',
                    '/app/admin/passport-types',
                    '/app/admin/visa-types',
                    '/app/admin/work-visa-types',
                ],
            },
            {
                name: 'Settings',
                screens: [
                    '/app/admin/assets',
                    '/app/admin/asset-types',
                    '/app/admin/contract-types',
                    '/app/admin/hr-service-types',
                    '/app/admin/it-service-types',
                    '/app/admin/dependant-types',
                    '/app/admin/disciplinary-types',
                    '/app/admin/disciplinary-deduction-types',
                    '/app/admin/clearance-request-fields',
                    '/app/admin/clearance-request-types',
                    '/app/admin/document-places',
                    '/app/admin/document-types',
                    '/app/admin/educations',
                    '/app/admin/education-branches',
                    '/app/admin/institutions',
                    '/app/admin/news-types',
                    '/app/admin/personal-actions',
                    '/app/admin/personal-action-reasons',
                    '/app/admin/qualifications',
                    '/app/admin/relationship-types',
                    '/app/admin/separation-reasons',
                    '/app/admin/task-types',
                    '/app/admin/training-types',
                    '/app/admin/universities',
                    '/app/admin/grievance-types',
                ],
            },
        ],
    },
    {
        name: 'OrganizationManagement',
        icon: 'flaticon-map',
        groups: [
            {
                name: 'OrganizationStructure',
                screens: [
                    '/app/admin/org-units',
                    '/app/admin/organization-unit-types',
                    '/app/admin/org-charts/organization',
                ],
            },
            {
                name: 'JobsAndPositions',
                screens: [
                    '/app/admin/job-titles',
                    '/app/admin/job-title-details',
                ],
            },
            {
                name: 'Locations',
                screens: [
                    '/app/admin/work-locations',
                ],
            },
            {
                name: 'CostAllocation',
                screens: [
                    '/app/admin/cost-centers',
                    '/app/admin/budgeting-groups',
                    '/app/admin/budgeting-group-rate-details',
                    '/app/admin/cost-center-groups',
                ],
            },
            {
                name: 'CompanyInformation',
                screens: [
                    '/app/admin/organization-bank-infos',
                ],
            },
        ],
    },
    {
        name: 'LeaveAndAbsence',
        icon: 'flaticon-calendar-1',
        groups: [
            {
                name: 'LeaveManagement',
                screens: [
                    '/app/admin/employee-absences',
                ],
            },
            {
                name: 'LeaveEntitlements',
                screens: [
                    '/app/admin/employee-absence-quotas',
                    '/app/admin/employee-abs-adjustments',
                    '/app/admin/employee-attendance-quotas',
                ],
            },
            {
                name: 'LeaveBenefits',
                screens: [
                    '/app/admin/employee-attendances',
                ],
            },
            {
                name: 'RequestsAndApprovals',
                screens: [
                    '/app/admin/leave-plans',
                ],
            },
            {
                name: 'Settings',
                screens: [
                    '/app/admin/attendance-types',
                    '/app/admin/absence-types',
                ],
            },
        ],
    },
    {
        name: 'TimeAndAttendance',
        icon: 'flaticon-time',
        groups: [
            {
                name: 'AttendanceManagement',
                screens: [
                    '/app/admin/time-events',
                    '/app/admin/time-logs',
                ],
            },
            {
                name: 'RosterAndShiftPlanning',
                screens: [
                    '/app/admin/employee-duty-periods',
                    '/app/admin/employee-substitute-duties',
                    '/app/admin/daily-duties',
                    '/app/admin/employee-duty-schedules',
                    '/app/admin/roster-daily-duties',
                    '/app/admin/roster-duty-periods',
                    '/app/admin/roster-duty-period-details',
                    '/app/admin/roster-duty-schedules',
                    '/app/admin/roster-groups',
                    '/app/admin/roster-group-details',
                    '/app/admin/roster-group-schedules',
                    '/app/admin/roster-schedule-viewer',
                    '/app/admin/work-location-duty-periods',
                ],
            },
            {
                name: 'TimeProcessing',
                screens: [
                    '/app/admin/time-engine',
                    '/app/admin/time-registers',
                    '/app/admin/monthly-time-registers',
                    '/app/admin/monthly-time-register-details',
                    '/app/admin/yearly-time-registers',
                    '/app/admin/yearly-time-register-details',
                    '/app/admin/simulation-time-registers',
                    '/app/admin/simulation-time-register-details',
                    '/app/admin/time-transfers',
                ],
            },
            {
                name: 'Settings',
                screens: [
                    '/app/admin/access-units',
                    '/app/admin/break-shifts',
                    '/app/admin/duties',
                    '/app/admin/duty-periods',
                    '/app/admin/holiday-calendars',
                    '/app/admin/time-event-data-sources',
                    '/app/admin/time-policies',
                    '/app/admin/time-transfer-types',
                    '/app/admin/time-types',
                    '/app/admin/trans-types',
                    '/app/admin/overtime-types',
                ],
            },
        ],
    },
    {
        name: 'PayrollAndBenefits',
        icon: 'flaticon-coins',
        groups: [
            {
                name: 'Compensation',
                screens: [
                    '/app/admin/employee-remunerations',
                    '/app/admin/temp-employee-benefits',
                    '/app/admin/employee-benefit-exceptions',
                ],
            },
            {
                name: 'PayrollTransactions',
                screens: [
                    '/app/admin/employee-payments',
                    '/app/admin/employee-recurring-payments',
                    '/app/admin/employee-loans',
                    '/app/admin/employee-overtimes',
                    '/app/admin/overtime-batches',
                    '/app/admin/employee-asset-invoices',
                ],
            },
            {
                name: 'PayrollControls',
                screens: [
                    '/app/admin/employee-on-holds',
                    '/app/admin/payroll-control-records',
                ],
            },
            {
                name: 'PayrollProcessing',
                screens: [
                    '/app/admin/payroll-engine',
                    '/app/admin/simulation-salary-registers',
                    '/app/admin/payroll-logs',
                ],
            },
            {
                name: 'PayrollResults',
                screens: [
                    '/app/admin/salary-registers',
                    '/app/admin/wagetype-registers',
                ],
            },
            {
                name: 'Disbursement',
                screens: [
                    '/app/admin/bank-file',
                ],
            },
            {
                name: 'FinancialPosting',
                screens: [
                    '/app/admin/costing-file',
                    '/app/admin/cost-registers',
                ],
            },
            {
                name: 'BenefitsAndProvisions',
                screens: [
                    '/app/admin/employee-tickets',
                    '/app/admin/employee-tkt-adjustments',
                    '/app/admin/employee-social-securities',
                    '/app/admin/employee-social-security-claims',
                    '/app/admin/employee-funds',
                    '/app/admin/employee-health-reimburses',
                    '/app/admin/employee-insurance-details',
                    '/app/admin/company-insurance-details',
                    '/app/admin/ticket-accrual-summaries',
                    '/app/admin/gratuity-accrual-summaries',
                    '/app/admin/leave-accrual-summaries',
                ],
            },
            {
                name: 'Settings',
                screens: [
                    '/app/admin/org-unit-wage-acc-groups',
                    '/app/admin/employee-wage-accounts',
                    '/app/admin/absence-deduction-rules',
                    '/app/admin/absence-violation-rules',
                    '/app/admin/payroll-areas',
                    '/app/admin/payroll-calendars',
                    '/app/admin/payroll-periods',
                    '/app/admin/employee-groups',
                    '/app/admin/social-securities',
                    '/app/admin/social-security-rules',
                    '/app/admin/ticket-classes',
                    '/app/admin/ticket-types',
                    '/app/admin/ticket-pax-types',
                    '/app/admin/ticket-routes',
                    '/app/admin/ticket-fares',
                    '/app/admin/wagetypes',
                    '/app/admin/wage-accounts',
                    '/app/admin/wage-acc-groups',
                    '/app/admin/wage-acc-group-details',
                    '/app/admin/indemnity-pay-rules',
                    '/app/admin/indemnity-pay-rule-details',
                    '/app/admin/insurance-plans',
                    '/app/admin/insurance-providers',
                    '/app/admin/bank-files',
                    '/app/admin/benefit-types',
                    '/app/admin/temp-benefit-types',
                    '/app/admin/loan-types',
                    '/app/admin/posting-groups',
                    '/app/admin/payslip-configs',
                    '/app/admin/payroll-reason-types',
                    '/app/admin/cost-elements',
                    '/app/admin/cost-element-types',
                    '/app/admin/account-infos',
                    '/app/admin/account-types',
                ],
            },
        ],
    },
    {
        name: 'Recruitment',
        icon: 'flaticon-user-add',
        groups: [
            {
                name: 'VacancyManagement',
                screens: [
                    '/app/admin/vacancies',
                ],
            },
            {
                name: 'CandidateManagement',
                screens: [
                    '/app/admin/applicants',
                    '/app/admin/reports/analysis/applicant-search',
                ],
            },
            {
                name: 'SelectionAndInterviews',
                screens: [
                    '/app/admin/application-statuses',
                    '/app/admin/interview-details',
                ],
            },
            {
                name: 'Onboarding',
                screens: [
                    '/app/admin/onb-groups',
                    '/app/admin/onb-group-details',
                    '/app/admin/onb-tasks',
                    '/app/admin/onb-templates',
                    '/app/admin/onb-template-details',
                    '/app/admin/onb-applicant-tasks',
                    '/app/admin/onb-app-task-comments',
                    '/app/admin/onb-video-links',
                ],
            },
            {
                name: 'Settings',
                screens: [
                    '/app/admin/recruitment-types',
                ],
            },
        ],
    },
    {
        name: 'PerformanceManagement',
        icon: 'flaticon-medal',
        groups: [
            {
                name: 'GoalsAndObjectives',
                screens: [
                    '/app/admin/kpi-by-org-units',
                    '/app/admin/kpi-by-org-unit-details',
                    '/app/admin/kpi-by-job-titles',
                    '/app/admin/kpi-by-job-title-details',
                ],
            },
            {
                name: 'AppraisalManagement',
                screens: [
                    '/app/admin/pa-cycles',
                    '/app/admin/pa-periods',
                    '/app/admin/pa-timelines',
                    '/app/admin/pa-timeline-exceptions',
                    '/app/admin/pa-peer-nominees',
                ],
            },
            {
                name: 'AppraisalProcessing',
                screens: [
                    '/app/admin/pa-employees',
                    '/app/admin/pa-forms',
                ],
            },
            {
                name: 'Settings',
                screens: [
                    '/app/admin/appraisal-step-settings',
                    '/app/admin/form-types',
                    '/app/admin/kpi-categories',
                    '/app/admin/kpi-infos',
                    '/app/admin/pa-ratings',
                ],
            },
        ],
    },
    {
        name: 'ReportsAndAnalytics',
        icon: 'flaticon-analytics',
        groups: [
            {
                name: 'WorkforceReports',
                screens: [
                    '/app/admin/reports/analysis/employee-info',
                    '/app/admin/reports/analysis/employee-post-wise',
                    '/app/admin/reports/analysis/employee-contract',
                    '/app/admin/reports/analysis/employee-action',
                    '/app/admin/reports/analysis/employee-action-change',
                    '/app/admin/reports/analysis/employee-bank',
                    '/app/admin/reports/analysis/employee-manager',
                    '/app/admin/reports/analysis/employee-rejoin',
                    '/app/admin/reports/analysis/employee-transfer',
                    '/app/admin/reports/analysis/employee-work-location',
                    '/app/admin/reports/analysis/employee-workflow-role',
                    '/app/admin/reports/analysis/employee-new-joiner',
                    '/app/admin/reports/analysis/employee-probation',
                    '/app/admin/reports/analysis/employee-separation',
                    '/app/admin/reports/analysis/employee-history',
                    '/app/admin/reports/analysis/employee-status',
                    '/app/admin/reports/analysis/staff-headcount',
                    '/app/admin/reports/analysis/staff-turnover',
                ],
            },
            {
                name: 'OrganizationReports',
                screens: [
                    '/app/admin/reports/analysis/org-unit-tree',
                ],
            },
            {
                name: 'PersonnelReports',
                screens: [
                    '/app/admin/reports/analysis/employee-sponsor',
                    '/app/admin/reports/analysis/employee-asset',
                    '/app/admin/reports/analysis/employee-passport',
                    '/app/admin/reports/analysis/employee-doc-movement',
                    '/app/admin/reports/analysis/employee-residency',
                    '/app/admin/reports/analysis/employee-non-payroll',
                    '/app/admin/reports/analysis/employee-document',
                    '/app/admin/reports/analysis/employee-document-custom033',
                    '/app/admin/reports/analysis/employee-disciplinary',
                    '/app/admin/reports/analysis/news',
                    '/app/admin/reports/analysis/sponsor',
                    '/app/admin/reports/analysis/sponsor-job-title-quota',
                    '/app/admin/reports/analysis/asset',
                    '/app/admin/reports/analysis/employee-accommodation',
                    '/app/admin/reports/analysis/employee-training',
                    '/app/admin/reports/analysis/training-course',
                    '/app/admin/reports/analysis/training-schedule',
                    '/app/admin/reports/analysis/employee-travel',
                    '/app/admin/reports/analysis/organization-document',
                ],
            },
            {
                // Legacy Reports > Analysis > "Survey Reports".
                name: 'SurveyReports',
                screens: [
                    '/app/admin/reports/analysis/employee-survey',
                    '/app/admin/reports/analysis/survey-status',
                ],
            },
            {
                name: 'LeaveReports',
                screens: [
                    '/app/admin/leave-planner',
                    '/app/admin/reports/analysis/annual-leave-sheet',
                    '/app/admin/reports/analysis/leave-quota-balance',
                    '/app/admin/reports/analysis/leave-request-analysis',
                ],
            },
            {
                name: 'AttendanceReports',
                screens: [
                    '/app/admin/reports/analysis/emp-overtime',
                    '/app/admin/reports/analysis/emp-overtime-by-day',
                    '/app/admin/reports/analysis/employee-duty-period',
                    '/app/admin/reports/analysis/late-early-log',
                    '/app/admin/reports/analysis/late-early-log-custom036',
                    '/app/admin/reports/analysis/late-early-log-with-photo',
                    '/app/admin/reports/analysis/late-early-log-custom019',
                    '/app/admin/reports/analysis/late-early-log-custom023',
                    '/app/admin/reports/analysis/late-early-log-custom033',
                    '/app/admin/reports/analysis/employee-attendance',
                    '/app/admin/reports/analysis/attendance-log',
                    '/app/admin/reports/analysis/emp-attendance-log',
                    '/app/admin/reports/analysis/daily-attendance-summary',
                    '/app/admin/reports/analysis/daily-man-hours-summary',
                    '/app/admin/reports/analysis/monthly-att-with-tolerance',
                    '/app/admin/reports/analysis/monthly-time-attendance',
                    '/app/admin/reports/analysis/time-analysis-by-dept',
                    '/app/admin/reports/analysis/time-register',
                    '/app/admin/reports/analysis/time-register-approval',
                    '/app/admin/reports/analysis/time-schedule',
                ],
            },
            {
                name: 'PayrollReports',
                screens: [
                    '/app/admin/reports/analysis/employee-ctc',
                    '/app/admin/reports/analysis/salary-benefits',
                    '/app/admin/reports/analysis/employee-basic-pay',
                    '/app/admin/reports/analysis/employee-bonus',
                    '/app/admin/reports/analysis/employee-deduction',
                    '/app/admin/reports/analysis/salary-by-nationality',
                    '/app/admin/reports/analysis/employee-on-hold',
                    '/app/admin/reports/analysis/employee-fnf-payment',
                    '/app/admin/reports/analysis/employee-leave-salary',
                    '/app/admin/reports/analysis/employee-health-reimburse',
                    '/app/admin/reports/analysis/employee-social-security',
                    '/app/admin/reports/analysis/employee-loan',
                    '/app/admin/reports/analysis/payroll-net-pay-contract-diff',
                    '/app/admin/reports/analysis/payroll-sheet',
                    '/app/admin/reports/analysis/payroll-sheet-custom023',
                    '/app/admin/reports/analysis/pre-payroll-report',
                    '/app/admin/reports/analysis/salary-forecast',
                    '/app/admin/reports/analysis/service-bonus',
                    '/app/admin/reports/analysis/staff-overtime',
                    '/app/admin/reports/analysis/staff-notin-payroll',
                    '/app/admin/reports/analysis/air-ticket-quota-balance',
                    '/app/admin/reports/analysis/end-of-service',
                    '/app/admin/reports/analysis/employee-incentive',
                    '/app/admin/reports/analysis/employee-salary-change',
                    '/app/admin/reports/analysis/basic-salary-register',
                    '/app/admin/reports/analysis/payroll-analysis-by-dept',
                    '/app/admin/reports/analysis/payroll-analysis',
                    '/app/admin/reports/analysis/payroll-ctc',
                    '/app/admin/reports/analysis/salary-deduction',
                    '/app/admin/reports/analysis/salary-register',
                    '/app/admin/reports/analysis/salary-retro-result',
                    '/app/admin/reports/analysis/employee-payment',
                    '/app/admin/reports/analysis/monthly-payroll-transaction',
                ],
            },
            {
                name: 'FinancialReports',
                screens: [
                    '/app/admin/reports/analysis/employee-asset-invoice',
                    '/app/admin/reports/analysis/payroll-jv-custom016-loan-format-bmc',
                    '/app/admin/reports/analysis/payroll-jv-custom016-loan-format-myb',
                    '/app/admin/reports/analysis/payroll-jv-custom016-main-format-bmc',
                    '/app/admin/reports/analysis/payroll-jv-custom016-main-format-myb',
                    '/app/admin/reports/analysis/payroll-jv-custom016-detail',
                    '/app/admin/reports/analysis/payroll-jv-custom016-leave-provision',
                    '/app/admin/reports/analysis/payroll-jv-custom016-indemnity-provision',
                    '/app/admin/reports/analysis/payroll-jv-custom017',
                    '/app/admin/reports/analysis/payroll-jv-custom018',
                    '/app/admin/reports/analysis/payroll-jv-custom019',
                    '/app/admin/reports/analysis/payroll-jv-custom023',
                    '/app/admin/reports/analysis/payroll-jv-custom030',
                    '/app/admin/reports/analysis/payroll-jv-custom035',
                    '/app/admin/reports/analysis/payroll-jv-custom042-advance-salary',
                    '/app/admin/reports/analysis/payroll-jv-custom042-annual-leave-provision',
                    '/app/admin/reports/analysis/payroll-jv-custom042-employee-wise-break-down',
                    '/app/admin/reports/analysis/payroll-jv-custom042-indemnity-provision',
                    '/app/admin/reports/analysis/payroll-jv-custom042-lieu-day-leave-provision',
                    '/app/admin/reports/analysis/payroll-jv-custom042-missing-accounts',
                    '/app/admin/reports/analysis/payroll-jv-custom042-overtime',
                    '/app/admin/reports/analysis/payroll-jv-custom042-public-holiday-leave-provision',
                    '/app/admin/reports/analysis/payroll-jv-custom042-ramadan-time-back-leave-provision',
                    '/app/admin/reports/analysis/payroll-jv-custom042-salary',
                    '/app/admin/reports/analysis/payroll-jv-custom045',
                    '/app/admin/reports/analysis/payroll-jv-custom051',
                    '/app/admin/reports/analysis/project-costing',
                    '/app/admin/reports/analysis/project-costing-custom052',
                    '/app/admin/reports/analysis/project-monthwise-summary',
                    '/app/admin/reports/analysis/project-wise-accrual',
                    '/app/admin/reports/analysis/leave-provision',
                    '/app/admin/reports/analysis/indemnity-provision',
                    '/app/admin/reports/analysis/indemnity-provision-as-on-date',
                    '/app/admin/reports/analysis/quota-provision-as-on-date',
                    '/app/admin/reports/analysis/provision-change',
                    '/app/admin/reports/analysis/yearly-leave-indemnity-detail-custom016',
                    '/app/admin/reports/analysis/yearly-leave-indemnity-detail-custom023',
                ],
            },
            {
                name: 'RecruitmentReports',
                screens: [
                    '/app/admin/reports/analysis/candidate-onb-init',
                    '/app/admin/reports/analysis/vacancy-status',
                ],
            },
            {
                name: 'PerformanceReports',
                screens: [
                    '/app/admin/reports/analysis/pa-employee',
                    '/app/admin/reports/analysis/pa-employee-scorecard',
                    '/app/admin/reports/analysis/pa-summary',
                    '/app/admin/reports/analysis/performance-appraisal',
                    '/app/admin/reports/analysis/performance-appraisal-reviewer-summary',
                    '/app/admin/reports/analysis/performance-appraisal-manager-evaluation',
                ],
            },
            {
                name: 'WorkflowReports',
                screens: [
                    '/app/admin/reports/analysis/employee-requests',
                ],
            },
            {
                name: 'ManagementAnalytics',
                screens: [
                    '/app/admin/leave-dashboard',
                    '/app/admin/performance-appraisal-dashboard',
                    '/app/admin/workforce-dashboard',
                    '/app/admin/attendance-dashboard',
                    '/app/admin/overtime-dashboard',
                    '/app/admin/payroll-dashboard',
                    '/app/admin/workflow-dashboard',
                ],
            },
            {
                name: 'PrintReports',
                screens: [
                    '/app/admin/print-reports-launcher',
                    '/app/admin/report-distribution',
                ],
            },
            {
                name: 'SystemReports',
                screens: [
                    '/app/admin/reports/analysis/audit-report',
                    '/app/admin/reports/analysis/execution-log-report',
                ],
            },
        ],
    },
    {
        name: 'Administration',
        icon: 'flaticon-interface-8',
        groups: [
            {
                name: 'UserManagement',
                screens: [
                    '/app/admin/users',
                    '/app/admin/roles',
                    '/app/admin/organization-units',
                    '/app/admin/user-credential-reset',
                    '/app/admin/licence-assignment',
                    '/app/admin/active-sessions',
                ],
            },
            {
                name: 'SecurityAndPermissions',
                screens: [
                    '/app/admin/print-report-permissions',
                    '/app/admin/print-report-permission-details',
                    '/app/admin/sys-objects',
                    '/app/admin/manage-security-settings',
                    '/app/admin/sys-user-org-unit-datas',
                    '/app/admin/screen-codes',
                ],
            },
            {
                name: 'WorkflowAndApprovals',
                screens: [
                    '/app/admin/employee-workflow-roles',
                    '/app/admin/request-masters',
                    '/app/admin/request-detail-parallels',
                    '/app/admin/workflow-groups',
                    '/app/admin/workflow-roles',
                    '/app/admin/manage-workflow-settings',
                    '/app/admin/workflow-transaction-types',
                    '/app/admin/workflow-requests',
                    '/app/admin/request-logs',
                    '/app/admin/work-flow-approvers',
                    '/app/admin/workflow-remarks',
                    '/app/admin/wf-read-logs',
                    '/app/admin/copy-workflow-setup',
                    '/app/admin/transfer-approvals',
                ],
            },
            {
                name: 'ApplicationManagement',
                screens: [
                    '/app/admin/manage-general-settings',
                    '/app/admin/manage-self-service-settings',
                    '/app/admin/languages',
                    '/app/admin/payroll-admin-tools',
                    '/app/admin/system-admin-tools',
                    '/app/admin/tenant-version-check',
                    '/app/admin/maintenance',
                    '/app/admin/subscription-management',
                    '/app/admin/ui-customization',
                    '/app/admin/quick-links',
                    '/app/admin/dynamic-property',
                    '/app/admin/tenantSettings',
                ],
            },
            {
                name: 'BusinessConfiguration',
                screens: [
                    '/app/admin/manage-appraisal-settings',
                    '/app/admin/manage-document-settings',
                    '/app/admin/manage-fi-posting-settings',
                    '/app/admin/manage-org-settings',
                    '/app/admin/manage-payroll-settings',
                    '/app/admin/manage-personnel-settings',
                    '/app/admin/manage-time-settings',
                    '/app/admin/manage-project-costing-settings',
                    '/app/admin/payroll-drivers',
                    '/app/admin/business-rules',
                ],
            },
            {
                name: 'ReferenceData',
                screens: [
                    '/app/admin/banks',
                    '/app/admin/cities',
                    '/app/admin/countries',
                    '/app/admin/currencies',
                    '/app/admin/currency-convertors',
                    '/app/admin/date-types',
                    '/app/admin/governorates',
                    '/app/admin/language-infos',
                    '/app/admin/marital-statuses',
                    '/app/admin/nationalities',
                    '/app/admin/nationality-groups',
                    '/app/admin/religions',
                    '/app/admin/states',
                    '/app/admin/titles',
                ],
            },
            {
                name: 'Notifications',
                screens: [
                    '/app/admin/manage-notification-settings',
                    '/app/admin/system-notifications',
                    '/app/admin/email-tokens',
                    '/app/admin/email-templates',
                    '/app/admin/notification-configs',
                    '/app/admin/notification-masters',
                    '/app/admin/mass-notifications',
                ],
            },
            {
                name: 'Integrations',
                screens: [
                    '/app/admin/time-att-apis',
                    '/app/admin/integrations',
                    '/app/admin/api-dictionary',
                    '/app/admin/webhook-subscriptions',
                ],
            },
            {
                name: 'DataManagement',
                screens: [
                    '/app/admin/bulk-import-export',
                ],
            },
            {
                name: 'AuditAndMonitoring',
                screens: [
                    '/app/admin/auditLogs',
                    '/app/admin/retro-reason-logs',
                    '/app/admin/punch-notification-logs',
                    '/app/admin/bulk-upload-logs',
                    '/app/admin/execution-logs',
                    '/app/admin/email-notification-logs',
                    '/app/admin/health-check-ui',
                    '/app/admin/background-jobs',
                ],
            },
            {
                name: 'ReportManagement',
                screens: [
                    '/app/admin/report-masters',
                    '/app/admin/report-details',
                    '/app/admin/report-settings',
                    '/app/admin/report-setting-details',
                    '/app/admin/manage-report-settings',
                    '/app/admin/print-reports',
                    '/app/admin/domain-types',
                    '/app/admin/report-types',
                    '/app/admin/report-infos',
                    '/app/admin/report-info-details',
                ],
            },
            {
                name: 'AdvancedConfiguration',
                screens: [
                    '/app/admin/number-series',
                    '/app/admin/tenants',
                    '/app/admin/editions',
                    '/app/admin/sys-tenant-configs',
                    '/app/admin/hostSettings',
                ],
            },
        ],
    },
    {
        name: 'AccommodationManagement',
        icon: 'flaticon-home',
        groups: [
            {
                name: '',
                screens: [
                    '/app/admin/employee-accommodations',
                    '/app/admin/accommodation-types',
                    '/app/admin/accommodation-service-types',
                    '/app/admin/locations',
                    '/app/admin/buildings',
                    '/app/admin/floors',
                    '/app/admin/flats',
                    '/app/admin/rooms',
                    '/app/admin/beds',
                ],
            },
        ],
    },
    {
        name: 'TrainingManagement',
        icon: 'flaticon-book',
        groups: [
            {
                name: '',
                screens: [
                    '/app/admin/employee-trainings',
                    '/app/admin/training-schedules',
                    '/app/admin/training-courses',
                ],
            },
        ],
    },
    {
        name: 'CompetencyDevelopment',
        icon: 'flaticon-medal',
        groups: [
            {
                name: '',
                screens: [
                    '/app/admin/cd-forms',
                    '/app/admin/competencies',
                    '/app/admin/competency-by-job-titles',
                    '/app/admin/competency-types',
                    '/app/admin/cd-periods',
                    '/app/admin/competency-by-job-title-details',
                    '/app/admin/cd-ratings',
                ],
            },
        ],
    },
    {
        name: 'TravelManagement',
        icon: 'flaticon-airplane',
        groups: [
            {
                name: '',
                screens: [
                    '/app/admin/travels',
                    '/app/admin/travel-feedbacks',
                    '/app/admin/travel-types',
                    '/app/admin/travel-per-diems',
                    '/app/admin/travel-destinations',
                    '/app/admin/hotels',
                    '/app/admin/expense-types',
                    '/app/admin/travel-airlines',
                    '/app/admin/travel-cancel-reasons',
                    '/app/admin/travel-details',
                    '/app/admin/travel-detail-costs',
                    '/app/admin/travel-cancellation-requests',
                ],
            },
        ],
    },
    {
        name: 'ProjectManagement',
        icon: 'flaticon-folder-1',
        groups: [
            {
                name: '',
                screens: [
                    '/app/admin/project-registers',
                    '/app/admin/employee-projects',
                    '/app/admin/projects',
                    '/app/admin/project-types',
                    '/app/admin/project-logs',
                    '/app/admin/project-cost-engine',
                ],
            },
        ],
    },
    {
        name: 'SuccessionManagement',
        icon: 'flaticon-network',
        groups: [
            {
                name: '',
                screens: [
                    '/app/admin/successor-nominees',
                    '/app/admin/impact-of-losses',
                    '/app/admin/rankings',
                    '/app/admin/readinesses',
                    '/app/admin/reason-for-leavings',
                    '/app/admin/risk-of-losses',
                    '/app/admin/talent-pools',
                    '/app/admin/nine-box-mappings',
                    '/app/admin/succession-ratings',
                    '/app/admin/nine-box-ratings',
                ],
            },
        ],
    },
    {
        name: 'ManpowerPlanningManagement',
        icon: 'flaticon-map',
        groups: [
            {
                name: '',
                screens: [
                    '/app/admin/manpower-planning-periods',
                    '/app/admin/positions',
                    '/app/admin/org-charts/position',
                    '/app/admin/position-relationships',
                    '/app/admin/manpower-plannings',
                ],
            },
        ],
    },
    {
        name: 'HealthAndSafetyManagement',
        icon: 'flaticon-safe-shield-protection',
        groups: [
            {
                name: '',
                screens: [
                    '/app/admin/action-registers',
                    '/app/admin/action-statuses',
                    '/app/admin/first-aid-boxes',
                    '/app/admin/first-aid-medicines',
                    '/app/admin/incident-claims',
                    '/app/admin/incident-claim-statuses',
                    '/app/admin/incident-investigations',
                    '/app/admin/incident-natures',
                    '/app/admin/incident-registers',
                    '/app/admin/incident-severities',
                    '/app/admin/incident-statuses',
                    '/app/admin/incident-types',
                    '/app/admin/investigation-root-causes',
                    '/app/admin/risk-actions',
                    '/app/admin/risk-impacts',
                    '/app/admin/risk-possibilities',
                    '/app/admin/risk-registers',
                    '/app/admin/risk-statuses',
                    '/app/admin/risk-types',
                    '/app/admin/safety-area-assets',
                    '/app/admin/safety-checklists',
                    '/app/admin/site-audits',
                ],
            },
        ],
    },
    {
        name: 'GatePassManagement',
        icon: 'flaticon-security',
        groups: [
            {
                name: '',
                screens: [
                    '/app/admin/employee-pool-cars',
                    '/app/admin/gate-passes',
                    '/app/admin/gate-pass-movements',
                    '/app/admin/gate-pass-statuses',
                    '/app/admin/gate-pass-types',
                    '/app/admin/gate-pass-vendors',
                    '/app/admin/person-types',
                    '/app/admin/pool-cars',
                    '/app/admin/vehicle-brands',
                    '/app/admin/vehicle-models',
                    '/app/admin/vehicle-types',
                ],
            },
        ],
    },
    {
        // Legacy "Survey Management" menu, in legacy order (Employee Survey, Survey, Survey List), followed
        // by the two standalone line screens this port adds.
        name: 'SurveyManagement',
        icon: 'flaticon-notepad',
        groups: [
            {
                name: '',
                screens: [
                    '/app/admin/employee-surveys',
                    '/app/admin/surveys',
                    '/app/admin/take-survey',
                    '/app/admin/survey-details',
                    '/app/admin/employee-survey-details',
                ],
            },
        ],
    },
    {
        name: 'JobProfileManagement',
        icon: 'flaticon-suitcase',
        groups: [
            {
                name: '',
                screens: [
                    '/app/admin/education-certificates',
                    '/app/admin/education-degrees',
                    '/app/admin/interview-questions',
                    '/app/admin/job-description-acknowledgements',
                    '/app/admin/job-descriptions',
                    '/app/admin/job-families',
                    '/app/admin/job-functions',
                    '/app/admin/job-responsibilities',
                    '/app/admin/skills',
                ],
            },
        ],
    },
];
