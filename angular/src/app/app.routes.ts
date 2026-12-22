import { Routes, Route } from '@angular/router';
import { Type } from '@angular/core';
import { AppRouteGuard } from './shared/common/auth/auth-route-guard';
import { startupDashboardGuard } from './shared/common/auth/startup-dashboard.guard';
import { ISimpleLookupServiceProxy, SimpleLookupFlag } from './admin/general-master-info/shared/simple-lookup.types';
import {
    CountriesServiceProxy,
    BankFilesServiceProxy,
    BudgetingGroupsServiceProxy,
    ClearanceRequestTypesServiceProxy,
    SetClearanceRequestTypeIncludeInWorkflowInput,
    BenefitTypesServiceProxy,
    ContractTypesServiceProxy,
    DateTypesServiceProxy,
    DocumentPlacesServiceProxy,
    EducationsServiceProxy,
    EducationBranchesServiceProxy,
    GovernoratesServiceProxy,
    GrievanceTypesServiceProxy,
    HRServiceTypesServiceProxy,
    ITServiceTypesServiceProxy,
    LanguageInfosServiceProxy,
    MaritalStatusesServiceProxy,
    NationalityGroupsServiceProxy,
    NewsTypesServiceProxy,
    PassportTypesServiceProxy,
    PostingGroupsServiceProxy,
    QualificationsServiceProxy,
    RecruitmentTypesServiceProxy,
    RelationshipTypesServiceProxy,
    ReligionsServiceProxy,
    StatesServiceProxy,
    TaskTypesServiceProxy,
    TitlesServiceProxy,
    TrainingTypesServiceProxy,
    UniversitiesServiceProxy,
    VisaTypesServiceProxy,
    WorkVisaTypesServiceProxy,
    CostCenterGroupsServiceProxy,
    CostElementTypesServiceProxy,
    JobTitlesServiceProxy,
    TimeTypesServiceProxy,
    TransTypesServiceProxy,
    TimeTransferTypesServiceProxy,
    AccountTypesServiceProxy,
    PayrollReasonTypesServiceProxy,
    TicketClassesServiceProxy,
    TicketRoutesServiceProxy,
    AbsenceViolationRulesServiceProxy,
    PayrollPeriodsServiceProxy,
    WageAccGroupsServiceProxy,
    BusinessTypesServiceProxy,
    GovtJobCategoriesServiceProxy,
    ProjectTypesServiceProxy,
    ExpenseTypesServiceProxy,
    HotelsServiceProxy,
    TravelAirlinesServiceProxy,
    TravelCancelReasonsServiceProxy,
    TravelDestinationsServiceProxy,
    InsurancePlansServiceProxy,
    InsuranceProvidersServiceProxy,
    JobFamiliesServiceProxy,
    JobFunctionsServiceProxy,
    JobResponsibilitiesServiceProxy,
    EducationCertificatesServiceProxy,
    EducationDegreesServiceProxy,
    InterviewQuestionsServiceProxy,
    SkillsServiceProxy,
    GatePassTypesServiceProxy,
    GatePassMovementsServiceProxy,
    GatePassStatusesServiceProxy,
    PersonTypesServiceProxy,
    VehicleTypesServiceProxy,
    VehicleBrandsServiceProxy,
    VehicleModelsServiceProxy,
    ImpactOfLossesServiceProxy,
    NineBoxRatingsServiceProxy,
    RankingsServiceProxy,
    ReadinessesServiceProxy,
    ReasonForLeavingsServiceProxy,
    RiskOfLossesServiceProxy,
    SuccessionRatingsServiceProxy,
    TalentPoolsServiceProxy,
    ActionStatusesServiceProxy,
    FirstAidMedicinesServiceProxy,
    IncidentClaimStatusesServiceProxy,
    IncidentNaturesServiceProxy,
    IncidentSeveritiesServiceProxy,
    IncidentStatusesServiceProxy,
    IncidentTypesServiceProxy,
    InvestigationRootCausesServiceProxy,
    RiskActionsServiceProxy,
    RiskImpactsServiceProxy,
    RiskPossibilitiesServiceProxy,
    RiskStatusesServiceProxy,
    RiskTypesServiceProxy,
    SafetyAreaAssetsServiceProxy,
} from '@shared/service-proxies/service-proxies';

/** Builds a route entry for the shared SimpleLookupComponent (Code/NameEn/NameAr master data). */
function simpleLookupRoute(
    path: string,
    permissionSuffix: string,
    titleKey: string,
    serviceProxyType: Type<ISimpleLookupServiceProxy>,
    modulePrefix: string = 'GeneralMasterInfo',
    flag?: SimpleLookupFlag,
    detailRoute?: string
): Route {
    const base = `Pages.${modulePrefix}.${permissionSuffix}`;
    return {
        path,
        loadComponent: () =>
            import('./admin/general-master-info/shared/simple-lookup.component').then((m) => m.SimpleLookupComponent),
        data: {
            permission: base,
            createPermission: `${base}.Create`,
            editPermission: `${base}.Edit`,
            deletePermission: `${base}.Delete`,
            titleKey,
            serviceProxyType,
            flag,
            detailRoute,
        },
    };
}

/** Legacy NameEn setter on this lookup: leaving Name (En) fills an empty Name (Ar) with the same text. */
function withNameArFromNameEn(route: Route): Route {
    return { ...route, data: { ...route.data, copyNameEnToNameAr: true } };
}

/** Lookup listed under the Finance Posting Management menu: its sub-header names that group. */
function inFinancePosting(route: Route): Route {
    return { ...route, data: { ...route.data, descriptionKey: 'FinancePostingManagement' } };
}

export const appRoutes: Routes = [
    {
        path: 'app',
        loadComponent: () => import('./app.component').then((m) => m.AppComponent),
        canActivate: [AppRouteGuard],
        canActivateChild: [AppRouteGuard],
        children: [
            {
                path: '',
                children: [
                    {
                        path: 'notifications',
                        loadComponent: () =>
                            import('./shared/layout/notifications/notifications.component').then(
                                (m) => m.NotificationsComponent
                            ),
                    },
                    {
                        // Where a list steps for an instant after an Excel import, so that coming back
                        // rebuilds it. See ImportExcelButtonComponent.close().
                        path: 'reload',
                        loadComponent: () =>
                            import('./shared/common/import-excel/reload.component').then((m) => m.ReloadComponent),
                    },
                    // The landing page: the tenant's configured startup dashboard (General Settings),
                    // otherwise the best route for the user's permissions -- see the guard.
                    { path: '', pathMatch: 'full', canActivate: [startupDashboardGuard], children: [] },
                ],
            },
            {
                path: 'main',
                data: { preload: true },
                children: [
                    {
                        path: 'home',
                        loadComponent: () =>
                            import('./main/dashboard/dashboard.component').then((m) => m.DashboardComponent),
                        data: { permission: 'Pages.Tenant.Dashboard' },
                    },
                    {
                        // The first page of a module in the burger menu or the top menu.
                        path: 'module/:name',
                        loadComponent: () =>
                            import('./main/module-overview/module-overview.component').then((m) => m.ModuleOverviewComponent),
                    },
                    {
                        // AI assistant (feat/ai-agent). On trial behind Ess.AiAgent; making it the landing page
                        // later means pointing the empty /app redirect and AppRouteGuard.selectBestRoute here.
                        path: 'ai-assistant',
                        loadComponent: () =>
                            import('./main/ai-assistant/ai-assistant.component').then((m) => m.AiAssistantComponent),
                        data: { permission: 'Ess.AiAgent' },
                    },
                    {
                        // Employee Self Service. Lives under /app/main alongside the tenant dashboard, in
                        // the same application as the admin screens -- those are permission-filtered, so an
                        // employee holding only the Employee role never sees them. The per-transaction
                        // screens (leave, asset, ...) are added here as each is built; the landing page
                        // already lists them from the WorkflowTransactionType catalog.
                        path: 'ess/leave',
                        loadComponent: () =>
                            import('./main/ess/my-leave/my-leave.component').then((m) => m.MyLeaveComponent),
                        data: { permission: 'Ess.MyLeave' },
                    },
                    {
                        path: 'ess/leave-plan',
                        loadComponent: () =>
                            import('./main/ess/my-leave-plan/my-leave-plan.component').then((m) => m.MyLeavePlanComponent),
                        data: { permission: 'Ess.MyLeavePlans' },
                    },
                    {
                        path: 'ess/appraisal',
                        loadComponent: () =>
                            import('./main/ess/my-appraisal/my-appraisal.component').then((m) => m.MyAppraisalComponent),
                        data: { permission: 'Ess.MyAppraisals' },
                    },
                    {
                        path: 'ess/inbox',
                        loadComponent: () =>
                            import('./main/ess/inbox/ess-inbox.component').then((m) => m.EssInboxComponent),
                        data: { permission: 'Ess.Inbox' },
                    },
                    // The central request list: every type at once, which is why it sits with the inbox
                    // above rather than among the per-type screens below. It is not a catalog tile and has
                    // no WorkflowTransactionType row of its own.
                    {
                        path: 'ess/requests',
                        loadComponent: () =>
                            import('./main/ess/my-requests/my-requests.component').then((m) => m.MyRequestsComponent),
                        data: { permission: 'Ess.MyRequests' },
                    },
                    // The paths here must match WorkflowTransactionType.EssRoute in the catalog seed, since
                    // the landing tiles route from that column rather than from anything declared here.
                    {
                        path: 'ess/asset',
                        loadComponent: () =>
                            import('./main/ess/my-asset/my-asset.component').then((m) => m.MyAssetComponent),
                        data: { permission: 'Ess.MyAssets' },
                    },
                    // Document, withdrawal and letter requests share one screen. The three paths all open
                    // it -- not redirects, so a link carrying ?requestId= keeps it -- because the catalog
                    // (and every notification already sent) still names each type's own path. The screen
                    // shows only the requests this employee may use, so the parent permission is enough.
                    {
                        path: 'ess/document',
                        loadComponent: () =>
                            import('./main/ess/my-document-center/my-document-center.component').then(
                                (m) => m.MyDocumentCenterComponent
                            ),
                        data: { permission: 'Ess' },
                    },
                    {
                        path: 'ess/passport-withdrawal',
                        loadComponent: () =>
                            import('./main/ess/my-document-center/my-document-center.component').then(
                                (m) => m.MyDocumentCenterComponent
                            ),
                        data: { permission: 'Ess' },
                    },
                    {
                        path: 'ess/exit-permit',
                        loadComponent: () =>
                            import('./main/ess/my-exit-permit/my-exit-permit.component').then((m) => m.MyExitPermitComponent),
                        data: { permission: 'Ess.MyExitPermits' },
                    },
                    {
                        path: 'ess/hr-service',
                        loadComponent: () =>
                            import('./main/ess/my-hr-service/my-hr-service.component').then((m) => m.MyHRServiceComponent),
                        data: { permission: 'Ess.MyHRServices' },
                    },
                    {
                        path: 'ess/letter',
                        loadComponent: () =>
                            import('./main/ess/my-document-center/my-document-center.component').then(
                                (m) => m.MyDocumentCenterComponent
                            ),
                        data: { permission: 'Ess' },
                    },
                    {
                        path: 'ess/loan',
                        loadComponent: () =>
                            import('./main/ess/my-loan/my-loan.component').then((m) => m.MyLoanComponent),
                        data: { permission: 'Ess.MyLoans' },
                    },
                    {
                        path: 'ess/overtime',
                        loadComponent: () =>
                            import('./main/ess/my-overtime/my-overtime.component').then((m) => m.MyOvertimeComponent),
                        data: { permission: 'Ess.MyOvertime' },
                    },
                    {
                        path: 'ess/ticket',
                        loadComponent: () =>
                            import('./main/ess/my-ticket/my-ticket.component').then((m) => m.MyTicketComponent),
                        data: { permission: 'Ess.MyTickets' },
                    },
                    {
                        path: 'ess/attendance',
                        loadComponent: () =>
                            import('./main/ess/my-attendance/my-attendance.component').then((m) => m.MyAttendanceComponent),
                        data: { permission: 'Ess.MyAttendance' },
                    },
                    {
                        path: 'ess/bank',
                        loadComponent: () =>
                            import('./main/ess/my-bank/my-bank.component').then((m) => m.MyBankComponent),
                        data: { permission: 'Ess.MyBank' },
                    },
                    {
                        path: 'ess/travel-claim',
                        loadComponent: () =>
                            import('./main/ess/my-travel-claim/my-travel-claim.component').then((m) => m.MyTravelClaimComponent),
                        data: { permission: 'Ess.MyTravelClaims' },
                    },
                    {
                        path: 'ess/travel',
                        loadComponent: () =>
                            import('./main/ess/my-travel/my-travel.component').then((m) => m.MyTravelComponent),
                        data: { permission: 'Ess.MyTravel' },
                    },
                    {
                        path: 'ess/delegation',
                        loadComponent: () =>
                            import('./main/ess/my-delegation/my-delegation.component').then((m) => m.MyDelegationComponent),
                        data: { permission: 'Ess.MyDelegations' },
                    },
                    {
                        path: 'ess/loan-exemption',
                        loadComponent: () =>
                            import('./main/ess/my-loan-exemption/my-loan-exemption.component').then((m) => m.MyLoanExemptionComponent),
                        data: { permission: 'Ess.MyLoanExemptions' },
                    },
                    {
                        path: 'ess/punch',
                        loadComponent: () =>
                            import('./main/ess/my-punch/my-punch.component').then((m) => m.MyPunchComponent),
                        data: { permission: 'Ess.MyPunches' },
                    },
                    {
                        path: 'ess/geo-punch',
                        loadComponent: () =>
                            import('./main/ess/my-geo-punch/my-geo-punch.component').then((m) => m.MyGeoPunchComponent),
                        data: { permission: 'Ess.GeoPunch' },
                    },
                    {
                        path: 'ess/clearance',
                        loadComponent: () =>
                            import('./main/ess/my-clearance/my-clearance.component').then((m) => m.MyClearanceComponent),
                        data: { permission: 'Ess.MyClearances' },
                    },
                    {
                        path: 'ess/health-reimburse',
                        loadComponent: () =>
                            import('./main/ess/my-health-reimburse/my-health-reimburse.component').then(
                                (m) => m.MyHealthReimburseComponent
                            ),
                        data: { permission: 'Ess.MyHealthReimburses' },
                    },
                    {
                        // The personal-data screen uses Ess.MyProfile rather than a permission of its own:
                        // "my profile" is precisely what it is, and the app service is authorized on the
                        // same one.
                        path: 'ess/my-details',
                        loadComponent: () =>
                            import('./main/ess/my-personal-data/my-personal-data.component').then(
                                (m) => m.MyPersonalDataComponent
                            ),
                        data: { permission: 'Ess.MyProfile' },
                    },
                    { path: '', redirectTo: 'dashboard', pathMatch: 'full' },
                ],
            },
            {
                path: 'admin',
                data: { preload: true },
                canLoad: [AppRouteGuard],
                children: [
                    {
                        path: 'users',
                        loadComponent: () => import('./admin/users/users.component').then((m) => m.UsersComponent),
                        data: { permission: 'Pages.Administration.Users' },
                    },
                    {
                        path: 'roles',
                        loadComponent: () => import('./admin/roles/roles.component').then((m) => m.RolesComponent),
                        data: { permission: 'Pages.Administration.Roles' },
                    },
                    {
                        path: 'access-units',
                        loadComponent: () =>
                            import('./admin/general-master-info/access-units/access-units.component').then(
                                (m) => m.AccessUnitsComponent
                            ),
                        data: { permission: 'Pages.GeneralMasterInfo.AccessUnits' },
                    },
                    {
                        path: 'cities',
                        loadComponent: () =>
                            import('./admin/general-master-info/cities/cities.component').then(
                                (m) => m.CitiesComponent
                            ),
                        data: { permission: 'Pages.GeneralMasterInfo.Cities' },
                    },
                    {
                        path: 'institutions',
                        loadComponent: () =>
                            import('./admin/general-master-info/institutions/institutions.component').then(
                                (m) => m.InstitutionsComponent
                            ),
                        data: { permission: 'Pages.GeneralMasterInfo.Institutions' },
                    },
                    {
                        path: 'nationalities',
                        loadComponent: () =>
                            import('./admin/general-master-info/nationalities/nationalities.component').then(
                                (m) => m.NationalitiesComponent
                            ),
                        data: { permission: 'Pages.GeneralMasterInfo.Nationalities' },
                    },
                    {
                        path: 'dependant-types',
                        loadComponent: () =>
                            import('./admin/general-master-info/dependant-types/dependant-types.component').then(
                                (m) => m.DependantTypesComponent
                            ),
                        data: { permission: 'Pages.GeneralMasterInfo.DependantTypes' },
                    },
                    {
                        path: 'currencies',
                        loadComponent: () =>
                            import('./admin/general-master-info/currencies/currencies.component').then(
                                (m) => m.CurrenciesComponent
                            ),
                        data: { permission: 'Pages.GeneralMasterInfo.Currencies' },
                    },
                    {
                        path: 'separation-reasons',
                        loadComponent: () =>
                            import('./admin/general-master-info/separation-reasons/separation-reasons.component').then(
                                (m) => m.SeparationReasonsComponent
                            ),
                        data: { permission: 'Pages.GeneralMasterInfo.SeparationReasons' },
                    },
                    {
                        path: 'disciplinary-deduction-types',
                        loadComponent: () =>
                            import('./admin/general-master-info/disciplinary-deduction-types/disciplinary-deduction-types.component').then(
                                (m) => m.DisciplinaryDeductionTypesComponent
                            ),
                        data: { permission: 'Pages.GeneralMasterInfo.DisciplinaryDeductionTypes' },
                    },
                    {
                        path: 'personal-actions',
                        loadComponent: () =>
                            import('./admin/general-master-info/personal-actions/personal-actions.component').then(
                                (m) => m.PersonalActionsComponent
                            ),
                        data: { permission: 'Pages.GeneralMasterInfo.PersonalActions' },
                    },
                    {
                        path: 'personal-action-reasons',
                        loadComponent: () =>
                            import('./admin/general-master-info/personal-action-reasons/personal-action-reasons.component').then(
                                (m) => m.PersonalActionReasonsComponent
                            ),
                        data: { permission: 'Pages.GeneralMasterInfo.PersonalActionReasons' },
                    },
                    {
                        path: 'banks',
                        loadComponent: () =>
                            import('./admin/general-master-info/banks/banks.component').then((m) => m.BanksComponent),
                        data: { permission: 'Pages.GeneralMasterInfo.Banks' },
                    },
                    // Payee bank details are kept on each Bank now; old links land on the banks list.
                    { path: 'payee-bank-details', redirectTo: 'banks' },
                    {
                        path: 'budgeting-group-rate-details',
                        loadComponent: () =>
                            import('./admin/general-master-info/budgeting-group-rate-details/budgeting-group-rate-details.component').then(
                                (m) => m.BudgetingGroupRateDetailsComponent
                            ),
                        data: { permission: 'Pages.GeneralMasterInfo.BudgetingGroupRateDetails' },
                    },
                    {
                        path: 'clearance-request-fields',
                        loadComponent: () =>
                            import('./admin/general-master-info/clearance-request-fields/clearance-request-fields.component').then(
                                (m) => m.ClearanceRequestFieldsComponent
                            ),
                        data: { permission: 'Pages.GeneralMasterInfo.ClearanceRequestFields' },
                    },
                    {
                        path: 'clearance-request-fields/:id',
                        loadComponent: () =>
                            import('./admin/general-master-info/clearance-request-fields/clearance-request-field-detail/clearance-request-field-detail.component').then(
                                (m) => m.ClearanceRequestFieldDetailComponent
                            ),
                        data: { permission: 'Pages.GeneralMasterInfo.ClearanceRequestFields' },
                    },
                    {
                        path: 'clearance-request-field-details',
                        loadComponent: () =>
                            import('./admin/general-master-info/clearance-request-field-details/clearance-request-field-details.component').then(
                                (m) => m.ClearanceRequestFieldDetailsComponent
                            ),
                        data: { permission: 'Pages.GeneralMasterInfo.ClearanceRequestFieldDetails' },
                    },
                    {
                        path: 'disciplinary-types',
                        loadComponent: () =>
                            import('./admin/general-master-info/disciplinary-types/disciplinary-types.component').then(
                                (m) => m.DisciplinaryTypesComponent
                            ),
                        data: { permission: 'Pages.GeneralMasterInfo.DisciplinaryTypes' },
                    },
                    {
                        // One violation type with its escalation steps as the Detail tab, as in LHRMS.
                        path: 'disciplinary-types/:id',
                        loadComponent: () =>
                            import('./admin/general-master-info/disciplinary-types/disciplinary-type-detail.component').then(
                                (m) => m.DisciplinaryTypeDetailComponent
                            ),
                        data: { permission: 'Pages.GeneralMasterInfo.DisciplinaryTypes' },
                    },
                    {
                        // No menu item any more (the steps are on the violation type's page); kept for old links.
                        path: 'disciplinary-type-details',
                        loadComponent: () =>
                            import('./admin/general-master-info/disciplinary-type-details/disciplinary-type-details.component').then(
                                (m) => m.DisciplinaryTypeDetailsComponent
                            ),
                        data: { permission: 'Pages.GeneralMasterInfo.DisciplinaryTypeDetails' },
                    },
                    {
                        path: 'notification-configs',
                        loadComponent: () =>
                            import('./admin/general-master-info/notification-configs/notification-configs.component').then(
                                (m) => m.NotificationConfigsComponent
                            ),
                        data: { permission: 'Pages.GeneralMasterInfo.NotificationConfigs' },
                    },
                    {
                        path: 'notification-groups',
                        loadComponent: () =>
                            import('./admin/general-master-info/notification-groups/notification-groups.component').then(
                                (m) => m.NotificationGroupsComponent
                            ),
                        data: { permission: 'Pages.GeneralMasterInfo.NotificationGroups' },
                    },
                    {
                        path: 'document-types',
                        loadComponent: () =>
                            import('./admin/general-master-info/document-types/document-types.component').then(
                                (m) => m.DocumentTypesComponent
                            ),
                        data: { permission: 'Pages.GeneralMasterInfo.DocumentTypes' },
                    },
                    {
                        path: 'loan-types',
                        loadComponent: () =>
                            import('./admin/general-master-info/loan-types/loan-types.component').then(
                                (m) => m.LoanTypesComponent
                            ),
                        data: { permission: 'Pages.GeneralMasterInfo.LoanTypes' },
                    },
                    {
                        path: 'loan-type-details',
                        loadComponent: () =>
                            import('./admin/general-master-info/loan-type-details/loan-type-details.component').then(
                                (m) => m.LoanTypeDetailsComponent
                            ),
                        data: { permission: 'Pages.GeneralMasterInfo.LoanTypeDetails' },
                    },
                    {
                        path: 'overtime-types',
                        loadComponent: () =>
                            import('./admin/general-master-info/overtime-types/overtime-types.component').then(
                                (m) => m.OvertimeTypesComponent
                            ),
                        data: { permission: 'Pages.GeneralMasterInfo.OvertimeTypes' },
                    },
                    {
                        path: 'overtime-types/:id',
                        loadComponent: () =>
                            import('./admin/general-master-info/overtime-types/overtime-type-detail.component').then(
                                (m) => m.OvertimeTypeDetailComponent
                            ),
                        data: { permission: 'Pages.GeneralMasterInfo.OvertimeTypes' },
                    },
                    {
                        path: 'overtime-type-details',
                        loadComponent: () =>
                            import('./admin/general-master-info/overtime-type-details/overtime-type-details.component').then(
                                (m) => m.OvertimeTypeDetailsComponent
                            ),
                        data: { permission: 'Pages.GeneralMasterInfo.OvertimeTypeDetails' },
                    },
                    {
                        path: 'assets',
                        loadComponent: () =>
                            import('./admin/general-master-info/assets/assets.component').then(
                                (m) => m.AssetsComponent
                            ),
                        data: { permission: 'Pages.GeneralMasterInfo.Assets' },
                    },
                    {
                        path: 'number-series',
                        loadComponent: () =>
                            import('./admin/general-master-info/number-series/number-series.component').then(
                                (m) => m.NumberSeriesComponent
                            ),
                        data: { permission: 'Pages.GeneralMasterInfo.NumberSeries' },
                    },
                    {
                        path: 'currency-convertors',
                        loadComponent: () =>
                            import('./admin/general-master-info/currency-convertors/currency-convertors.component').then(
                                (m) => m.CurrencyConvertorsComponent
                            ),
                        data: { permission: 'Pages.GeneralMasterInfo.CurrencyConvertors' },
                    },
                    {
                        path: 'asset-types',
                        loadComponent: () =>
                            import('./admin/general-master-info/asset-types/asset-types.component').then(
                                (m) => m.AssetTypesComponent
                            ),
                        data: { permission: 'Pages.GeneralMasterInfo.AssetTypes' },
                    },
                    simpleLookupRoute('countries', 'Countries', 'Countries', CountriesServiceProxy),
                    simpleLookupRoute(
                        'budgeting-groups',
                        'BudgetingGroups',
                        'BudgetingGroups',
                        BudgetingGroupsServiceProxy
                    ),
                    simpleLookupRoute(
                        'clearance-request-types',
                        'ClearanceRequestTypes',
                        'ClearanceRequestTypes',
                        ClearanceRequestTypesServiceProxy,
                        'GeneralMasterInfo',
                        {
                            labelKey: 'IncludeInWorkflow',
                            loadIds: (service: ClearanceRequestTypesServiceProxy) => service.getIdsIncludedInWorkflow(),
                            set: (service: ClearanceRequestTypesServiceProxy, id: number, value: boolean) =>
                                service.setIncludeInWorkflow(
                                    new SetClearanceRequestTypeIncludeInWorkflowInput({ id, includeInWorkflow: value })
                                ),
                        }
                    ),
                    simpleLookupRoute('bank-files', 'BankFiles', 'BankFiles', BankFilesServiceProxy),
                    simpleLookupRoute('benefit-types', 'BenefitTypes', 'BenefitTypes', BenefitTypesServiceProxy),
                    simpleLookupRoute('contract-types', 'ContractTypes', 'ContractTypes', ContractTypesServiceProxy),
                    simpleLookupRoute('date-types', 'DateTypes', 'DateTypes', DateTypesServiceProxy),
                    simpleLookupRoute(
                        'document-places',
                        'DocumentPlaces',
                        'DocumentPlaces',
                        DocumentPlacesServiceProxy
                    ),
                    simpleLookupRoute('educations', 'Educations', 'Educations', EducationsServiceProxy),
                    simpleLookupRoute(
                        'education-branches',
                        'EducationBranches',
                        'EducationBranches',
                        EducationBranchesServiceProxy
                    ),
                    simpleLookupRoute('governorates', 'Governorates', 'Governorates', GovernoratesServiceProxy),
                    simpleLookupRoute(
                        'grievance-types',
                        'GrievanceTypes',
                        'GrievanceTypes',
                        GrievanceTypesServiceProxy
                    ),
                    simpleLookupRoute(
                        'hr-service-types',
                        'HRServiceTypes',
                        'HRServiceTypes',
                        HRServiceTypesServiceProxy
                    ),
                    simpleLookupRoute(
                        'it-service-types',
                        'ITServiceTypes',
                        'ITServiceTypes',
                        ITServiceTypesServiceProxy
                    ),
                    simpleLookupRoute('language-infos', 'LanguageInfos', 'LanguageInfos', LanguageInfosServiceProxy),
                    simpleLookupRoute(
                        'marital-statuses',
                        'MaritalStatuses',
                        'MaritalStatuses',
                        MaritalStatusesServiceProxy
                    ),
                    simpleLookupRoute(
                        'nationality-groups',
                        'NationalityGroups',
                        'NationalityGroups',
                        NationalityGroupsServiceProxy
                    ),
                    simpleLookupRoute('news-types', 'NewsTypes', 'NewsTypes', NewsTypesServiceProxy),
                    simpleLookupRoute('passport-types', 'PassportTypes', 'PassportTypes', PassportTypesServiceProxy),
                    simpleLookupRoute('posting-groups', 'PostingGroups', 'PostingGroups', PostingGroupsServiceProxy),
                    simpleLookupRoute('qualifications', 'Qualifications', 'Qualifications', QualificationsServiceProxy),
                    withNameArFromNameEn(
                        simpleLookupRoute(
                            'recruitment-types',
                            'RecruitmentTypes',
                            'RecruitmentTypes',
                            RecruitmentTypesServiceProxy
                        )
                    ),
                    simpleLookupRoute(
                        'relationship-types',
                        'RelationshipTypes',
                        'RelationshipTypes',
                        RelationshipTypesServiceProxy
                    ),
                    simpleLookupRoute('religions', 'Religions', 'Religions', ReligionsServiceProxy),
                    simpleLookupRoute('states', 'States', 'States', StatesServiceProxy),
                    simpleLookupRoute('task-types', 'TaskTypes', 'TaskTypes', TaskTypesServiceProxy),
                    simpleLookupRoute('titles', 'Titles', 'Titles', TitlesServiceProxy),
                    simpleLookupRoute('training-types', 'TrainingTypes', 'TrainingTypes', TrainingTypesServiceProxy),
                    simpleLookupRoute('universities', 'Universities', 'Universities', UniversitiesServiceProxy),
                    simpleLookupRoute('visa-types', 'VisaTypes', 'VisaTypes', VisaTypesServiceProxy),
                    simpleLookupRoute('work-visa-types', 'WorkVisaTypes', 'WorkVisaTypes', WorkVisaTypesServiceProxy),
                    simpleLookupRoute(
                        'cost-center-groups',
                        'CostCenterGroups',
                        'CostCenterGroups',
                        CostCenterGroupsServiceProxy,
                        'OrganizationManagement'
                    ),
                    // Finance Posting Management > Cost Element Type (legacy caption).
                    inFinancePosting(withNameArFromNameEn(
                        simpleLookupRoute(
                            'cost-element-types',
                            'CostElementTypes',
                            'CostElementType',
                            CostElementTypesServiceProxy,
                            'OrganizationManagement'
                        )
                    )),
                    simpleLookupRoute(
                        'job-titles',
                        'JobTitles',
                        'JobTitles',
                        JobTitlesServiceProxy,
                        'OrganizationManagement'
                    ),
                    {
                        path: 'job-title-details',
                        loadComponent: () =>
                            import('./admin/organization-management/job-title-details/job-title-details.component').then(
                                (m) => m.JobTitleDetailsComponent
                            ),
                        data: { permission: 'Pages.OrganizationManagement.JobTitleDetails' },
                    },
                    {
                        path: 'cost-centers',
                        loadComponent: () =>
                            import('./admin/organization-management/cost-centers/cost-centers.component').then(
                                (m) => m.CostCentersComponent
                            ),
                        data: { permission: 'Pages.OrganizationManagement.CostCenters' },
                    },
                    {
                        path: 'cost-elements',
                        loadComponent: () =>
                            import('./admin/organization-management/cost-elements/cost-elements.component').then(
                                (m) => m.CostElementsComponent
                            ),
                        data: { permission: 'Pages.OrganizationManagement.CostElements' },
                    },
                    {
                        path: 'organization-unit-types',
                        loadComponent: () =>
                            import('./admin/organization-management/organization-unit-types/organization-unit-types.component').then(
                                (m) => m.OrganizationUnitTypesComponent
                            ),
                        data: { permission: 'Pages.OrganizationManagement.OrganizationUnitTypes' },
                    },
                    {
                        path: 'work-locations',
                        loadComponent: () =>
                            import('./admin/organization-management/work-locations/work-locations.component').then(
                                (m) => m.WorkLocationsComponent
                            ),
                        data: { permission: 'Pages.OrganizationManagement.WorkLocations' },
                    },
                    {
                        path: 'organization-bank-infos',
                        loadComponent: () =>
                            import('./admin/organization-management/organization-bank-infos/organization-bank-infos.component').then(
                                (m) => m.OrganizationBankInfosComponent
                            ),
                        data: { permission: 'Pages.OrganizationManagement.OrganizationBankInfos' },
                    },
                    {
                        path: 'org-units',
                        loadComponent: () =>
                            import('./admin/organization-management/org-units/org-units.component').then(
                                (m) => m.OrgUnitsComponent
                            ),
                        data: { permission: 'Pages.OrganizationManagement.OrgUnits' },
                    },
                    // The three org charts live as tabs on one page. Each stays a route of its own so it
                    // remains deep-linkable, lazily loaded, and guarded by its own permission -- a user may
                    // hold one chart and not the others.
                    {
                        path: 'org-charts',
                        loadComponent: () =>
                            import('./admin/org-charts/org-charts.component').then((m) => m.OrgChartsComponent),
                        children: [
                            {
                                path: 'organization',
                                loadComponent: () =>
                                    import(
                                        './admin/organization-management/company-structure-chart/company-structure-chart.component'
                                    ).then((m) => m.CompanyStructureChartComponent),
                                data: { permission: 'Pages.OrganizationManagement.CompanyStructureChart' },
                            },
                            {
                                path: 'employee',
                                loadComponent: () =>
                                    import(
                                        './admin/personnel-administration/employee-org-chart/employee-org-chart.component'
                                    ).then((m) => m.EmployeeOrgChartComponent),
                                data: { permission: 'Pages.PersonnelAdministration.EmployeeOrgChart' },
                            },
                            {
                                path: 'position',
                                loadComponent: () =>
                                    import(
                                        './admin/manpower-planning-management/position-org-chart/position-org-chart.component'
                                    ).then((m) => m.PositionOrgChartComponent),
                                data: { permission: 'Pages.ManpowerPlanningManagement.PositionOrgChart' },
                            },
                        ],
                    },
                    simpleLookupRoute('time-types', 'TimeTypes', 'TimeTypes', TimeTypesServiceProxy, 'TimeManagement'),
                    simpleLookupRoute(
                        'trans-types',
                        'TransTypes',
                        'TransTypes',
                        TransTypesServiceProxy,
                        'TimeManagement'
                    ),
                    simpleLookupRoute(
                        'time-transfer-types',
                        'TimeTransferTypes',
                        'TimeTransferTypes',
                        TimeTransferTypesServiceProxy,
                        'TimeManagement'
                    ),
                    {
                        path: 'break-shifts',
                        loadComponent: () =>
                            import('./admin/time-management/break-shifts/break-shifts.component').then(
                                (m) => m.BreakShiftsComponent
                            ),
                        data: { permission: 'Pages.TimeManagement.BreakShifts' },
                    },
                    {
                        path: 'duties',
                        loadComponent: () =>
                            import('./admin/time-management/duties/duties.component').then((m) => m.DutiesComponent),
                        data: { permission: 'Pages.TimeManagement.Duties' },
                    },
                    {
                        path: 'daily-duties',
                        loadComponent: () =>
                            import('./admin/time-management/daily-duties/daily-duties.component').then(
                                (m) => m.DailyDutiesComponent
                            ),
                        data: { permission: 'Pages.TimeManagement.DailyDuties' },
                    },
                    {
                        path: 'holiday-calendars',
                        loadComponent: () =>
                            import('./admin/time-management/holiday-calendars/holiday-calendars.component').then(
                                (m) => m.HolidayCalendarsComponent
                            ),
                        data: { permission: 'Pages.TimeManagement.HolidayCalendars' },
                    },
                    // Holidays and their dates are edited inside the Holiday Calendar form (legacy: one nested screen).
                    // The old addresses stay as redirects for saved shortcuts and already-seeded screen rows.
                    { path: 'holidays', redirectTo: 'holiday-calendars' },
                    { path: 'holiday-periods', redirectTo: 'holiday-calendars' },
                    {
                        path: 'time-policies',
                        loadComponent: () =>
                            import('./admin/time-management/time-policies/time-policies.component').then(
                                (m) => m.TimePoliciesComponent
                            ),
                        data: { permission: 'Pages.TimeManagement.TimePolicies' },
                    },
                    {
                        path: 'duty-periods',
                        loadComponent: () =>
                            import('./admin/time-management/duty-periods/duty-periods.component').then(
                                (m) => m.DutyPeriodsComponent
                            ),
                        data: { permission: 'Pages.TimeManagement.DutyPeriods' },
                    },
                    {
                        path: 'duty-period-details',
                        loadComponent: () =>
                            import('./admin/time-management/duty-period-details/duty-period-details.component').then(
                                (m) => m.DutyPeriodDetailsComponent
                            ),
                        data: { permission: 'Pages.TimeManagement.DutyPeriodDetails' },
                    },
                    {
                        path: 'roster-duty-periods',
                        loadComponent: () =>
                            import('./admin/time-management/roster-duty-periods/roster-duty-periods.component').then(
                                (m) => m.RosterDutyPeriodsComponent
                            ),
                        data: { permission: 'Pages.TimeManagement.RosterDutyPeriods' },
                    },
                    {
                        path: 'roster-duty-period-details',
                        loadComponent: () =>
                            import('./admin/time-management/roster-duty-period-details/roster-duty-period-details.component').then(
                                (m) => m.RosterDutyPeriodDetailsComponent
                            ),
                        data: { permission: 'Pages.TimeManagement.RosterDutyPeriodDetails' },
                    },
                    {
                        path: 'roster-duty-schedules',
                        loadComponent: () =>
                            import('./admin/time-management/roster-duty-schedules/roster-duty-schedules.component').then(
                                (m) => m.RosterDutySchedulesComponent
                            ),
                        data: { permission: 'Pages.TimeManagement.RosterDutySchedules' },
                    },
                    {
                        path: 'employee-duty-schedules',
                        loadComponent: () =>
                            import('./admin/time-management/employee-duty-schedules/employee-duty-schedules.component').then(
                                (m) => m.EmployeeDutySchedulesListComponent
                            ),
                        data: { permission: 'Pages.TimeManagement.EmployeeDutySchedules' },
                    },
                    {
                        path: 'roster-groups',
                        loadComponent: () =>
                            import('./admin/time-management/roster-groups/roster-groups.component').then(
                                (m) => m.RosterGroupsComponent
                            ),
                        data: { permission: 'Pages.TimeManagement.RosterGroups' },
                    },
                    {
                        path: 'roster-group-details',
                        loadComponent: () =>
                            import('./admin/time-management/roster-group-details/roster-group-details.component').then(
                                (m) => m.RosterGroupDetailsComponent
                            ),
                        data: { permission: 'Pages.TimeManagement.RosterGroupDetails' },
                    },
                    {
                        path: 'roster-group-schedules',
                        loadComponent: () =>
                            import('./admin/time-management/roster-group-schedules/roster-group-schedules.component').then(
                                (m) => m.RosterGroupSchedulesComponent
                            ),
                        data: { permission: 'Pages.TimeManagement.RosterGroupSchedules' },
                    },
                    {
                        path: 'roster-schedule-viewer',
                        loadComponent: () =>
                            import('./admin/time-management/roster-schedule-viewer/roster-schedule-viewer.component').then(
                                (m) => m.RosterScheduleViewerComponent
                            ),
                        data: { permission: 'Pages.TimeManagement.RosterScheduleViewer' },
                    },
                    {
                        path: 'roster-daily-duties',
                        loadComponent: () =>
                            import('./admin/time-management/roster-daily-duties/roster-daily-duties.component').then(
                                (m) => m.RosterDailyDutiesComponent
                            ),
                        data: { permission: 'Pages.TimeManagement.RosterDailyDuties' },
                    },
                    {
                        path: 'work-location-duty-periods',
                        loadComponent: () =>
                            import('./admin/time-management/work-location-duty-periods/work-location-duty-periods.component').then(
                                (m) => m.WorkLocationDutyPeriodsComponent
                            ),
                        data: { permission: 'Pages.TimeManagement.WorkLocationDutyPeriods' },
                    },
                    {
                        path: 'time-events',
                        loadComponent: () =>
                            import('./admin/time-management/time-events/time-events.component').then(
                                (m) => m.TimeEventsComponent
                            ),
                        data: { permission: 'Pages.TimeManagement.TimeEvents' },
                    },
                    {
                        path: 'time-att-apis',
                        loadComponent: () =>
                            import('./admin/time-management/time-att-apis/time-att-apis.component').then(
                                (m) => m.TimeAttAPIsComponent
                            ),
                        data: { permission: 'Pages.TimeManagement.TimeAttAPIs' },
                    },
                    {
                        path: 'time-event-data-sources',
                        loadComponent: () =>
                            import(
                                './admin/time-management/time-event-data-sources/time-event-data-sources.component'
                            ).then((m) => m.TimeEventDataSourcesComponent),
                        data: { permission: 'Pages.TimeManagement.TimeEventDataSources' },
                    },
                    {
                        path: 'time-logs',
                        loadComponent: () =>
                            import('./admin/time-management/time-logs/time-logs.component').then(
                                (m) => m.TimeLogsComponent
                            ),
                        data: { permission: 'Pages.TimeManagement.TimeLogs' },
                    },
                    {
                        path: 'time-registers',
                        loadComponent: () =>
                            import('./admin/time-management/time-registers/time-registers.component').then(
                                (m) => m.TimeRegistersComponent
                            ),
                        data: { permission: 'Pages.TimeManagement.TimeRegisters' },
                    },
                    {
                        path: 'monthly-time-registers',
                        loadComponent: () =>
                            import('./admin/time-management/monthly-time-registers/monthly-time-registers.component').then(
                                (m) => m.MonthlyTimeRegistersComponent
                            ),
                        data: { permission: 'Pages.TimeManagement.MonthlyTimeRegisters' },
                    },
                    {
                        path: 'monthly-time-register-details',
                        loadComponent: () =>
                            import('./admin/time-management/monthly-time-register-details/monthly-time-register-details.component').then(
                                (m) => m.MonthlyTimeRegisterDetailsComponent
                            ),
                        data: { permission: 'Pages.TimeManagement.MonthlyTimeRegisterDetails' },
                    },
                    {
                        path: 'yearly-time-registers',
                        loadComponent: () =>
                            import('./admin/time-management/yearly-time-registers/yearly-time-registers.component').then(
                                (m) => m.YearlyTimeRegistersComponent
                            ),
                        data: { permission: 'Pages.TimeManagement.YearlyTimeRegisters' },
                    },
                    {
                        path: 'yearly-time-register-details',
                        loadComponent: () =>
                            import('./admin/time-management/yearly-time-register-details/yearly-time-register-details.component').then(
                                (m) => m.YearlyTimeRegisterDetailsComponent
                            ),
                        data: { permission: 'Pages.TimeManagement.YearlyTimeRegisterDetails' },
                    },
                    {
                        path: 'simulation-time-registers',
                        loadComponent: () =>
                            import('./admin/time-management/simulation-time-registers/simulation-time-registers.component').then(
                                (m) => m.SimulationTimeRegistersComponent
                            ),
                        data: { permission: 'Pages.TimeManagement.SimulationTimeRegisters' },
                    },
                    {
                        path: 'simulation-time-register-details',
                        loadComponent: () =>
                            import('./admin/time-management/simulation-time-register-details/simulation-time-register-details.component').then(
                                (m) => m.SimulationTimeRegisterDetailsComponent
                            ),
                        data: { permission: 'Pages.TimeManagement.SimulationTimeRegisterDetails' },
                    },
                    {
                        path: 'time-transfers',
                        loadComponent: () =>
                            import('./admin/time-management/time-transfers/time-transfers.component').then(
                                (m) => m.TimeTransfersComponent
                            ),
                        data: { permission: 'Pages.TimeManagement.TimeTransfers' },
                    },
                    {
                        path: 'time-engine',
                        loadComponent: () =>
                            import('./admin/time-management/time-engine/time-engine.component').then(
                                (m) => m.TimeEngineComponent
                            ),
                        data: { permission: 'Pages.TimeManagement.TimeEngine' },
                    },
                    {
                        path: 'payroll-engine',
                        loadComponent: () =>
                            import('./admin/payroll-management/payroll-engine/payroll-engine.component').then(
                                (m) => m.PayrollEngineComponent
                            ),
                        data: { permission: 'Pages.PayrollManagement.PayrollEngine' },
                    },
                    // Finance Posting Management > Account Type (legacy caption).
                    inFinancePosting(withNameArFromNameEn(
                        simpleLookupRoute(
                            'account-types',
                            'AccountTypes',
                            'AccountType',
                            AccountTypesServiceProxy,
                            'PayrollManagement'
                        )
                    )),
                    simpleLookupRoute(
                        'payroll-reason-types',
                        'PayrollReasonTypes',
                        'PayrollReasonTypes',
                        PayrollReasonTypesServiceProxy,
                        'PayrollManagement'
                    ),
                    simpleLookupRoute(
                        'ticket-classes',
                        'TicketClasses',
                        'TicketClasses',
                        TicketClassesServiceProxy,
                        'PayrollManagement'
                    ),
                    simpleLookupRoute(
                        'ticket-routes',
                        'TicketRoutes',
                        'TicketRoutes',
                        TicketRoutesServiceProxy,
                        'PayrollManagement'
                    ),
                    simpleLookupRoute(
                        'absence-violation-rules',
                        'AbsenceViolationRules',
                        'AbsenceViolationRules',
                        AbsenceViolationRulesServiceProxy,
                        'PayrollManagement',
                        undefined,
                        '/app/admin/absence-violation-rules'
                    ),
                    {
                        // One rule with its Detail and Exception lists as tabs, as in LHRMS.
                        path: 'absence-violation-rules/:id',
                        loadComponent: () =>
                            import('./admin/payroll-management/absence-violation-rules/absence-violation-rule-detail.component').then(
                                (m) => m.AbsenceViolationRuleDetailComponent
                            ),
                        data: { permission: 'Pages.PayrollManagement.AbsenceViolationRules' },
                    },
                    simpleLookupRoute(
                        'payroll-periods',
                        'PayrollPeriods',
                        'PayrollPeriods',
                        PayrollPeriodsServiceProxy,
                        'PayrollManagement'
                    ),
                    simpleLookupRoute(
                        'wage-acc-groups',
                        'WageAccGroups',
                        'WageAccGroups',
                        WageAccGroupsServiceProxy,
                        'PayrollManagement'
                    ),
                    {
                        path: 'attendance-types',
                        loadComponent: () =>
                            import('./admin/payroll-management/attendance-types/attendance-types.component').then(
                                (m) => m.AttendanceTypesComponent
                            ),
                        data: { permission: 'Pages.PayrollManagement.AttendanceTypes' },
                    },
                    {
                        path: 'ticket-pax-types',
                        loadComponent: () =>
                            import('./admin/payroll-management/ticket-pax-types/ticket-pax-types.component').then(
                                (m) => m.TicketPaxTypesComponent
                            ),
                        data: { permission: 'Pages.PayrollManagement.TicketPaxTypes' },
                    },
                    {
                        path: 'account-infos',
                        loadComponent: () =>
                            import('./admin/payroll-management/account-infos/account-infos.component').then(
                                (m) => m.AccountInfosComponent
                            ),
                        data: { permission: 'Pages.PayrollManagement.AccountInfos' },
                    },
                    {
                        path: 'absence-deduction-rules',
                        loadComponent: () =>
                            import('./admin/payroll-management/absence-deduction-rules/absence-deduction-rules.component').then(
                                (m) => m.AbsenceDeductionRulesComponent
                            ),
                        data: { permission: 'Pages.PayrollManagement.AbsenceDeductionRules' },
                    },
                    {
                        path: 'absence-deduction-rules/:id',
                        loadComponent: () =>
                            import('./admin/payroll-management/absence-deduction-rules/absence-deduction-rule-detail/absence-deduction-rule-detail.component').then(
                                (m) => m.AbsenceDeductionRuleDetailComponent
                            ),
                        data: { permission: 'Pages.PayrollManagement.AbsenceDeductionRules' },
                    },
                    {
                        path: 'absence-ded-rule-details',
                        loadComponent: () =>
                            import('./admin/payroll-management/absence-ded-rule-details/absence-ded-rule-details.component').then(
                                (m) => m.AbsenceDedRuleDetailsComponent
                            ),
                        data: { permission: 'Pages.PayrollManagement.AbsenceDedRuleDetails' },
                    },
                    {
                        path: 'absence-violation-rule-details',
                        loadComponent: () =>
                            import('./admin/payroll-management/absence-violation-rule-details/absence-violation-rule-details.component').then(
                                (m) => m.AbsenceViolationRuleDetailsComponent
                            ),
                        data: { permission: 'Pages.PayrollManagement.AbsenceViolationRuleDetails' },
                    },
                    {
                        path: 'absence-violation-rule-exceptions',
                        loadComponent: () =>
                            import('./admin/payroll-management/absence-violation-rule-exceptions/absence-violation-rule-exceptions.component').then(
                                (m) => m.AbsenceViolationRuleExceptionsComponent
                            ),
                        data: { permission: 'Pages.PayrollManagement.AbsenceViolationRuleExceptions' },
                    },
                    {
                        path: 'absence-type-exceptions',
                        loadComponent: () =>
                            import('./admin/payroll-management/absence-type-exceptions/absence-type-exceptions.component').then(
                                (m) => m.AbsenceTypeExceptionsComponent
                            ),
                        data: { permission: 'Pages.PayrollManagement.AbsenceTypeExceptions' },
                    },
                    {
                        path: 'wagetype-exceptions',
                        loadComponent: () =>
                            import('./admin/payroll-management/wage-type-exceptions/wage-type-exceptions.component').then(
                                (m) => m.WageTypeExceptionsComponent
                            ),
                        data: { permission: 'Pages.PayrollManagement.WageTypeExceptions' },
                    },
                    {
                        path: 'absence-payments',
                        loadComponent: () =>
                            import('./admin/payroll-management/absence-payments/absence-payments.component').then(
                                (m) => m.AbsencePaymentsComponent
                            ),
                        data: { permission: 'Pages.PayrollManagement.AbsencePayments' },
                    },
                    {
                        path: 'absence-violation-action-records',
                        loadComponent: () =>
                            import('./admin/payroll-management/absence-violation-action-records/absence-violation-action-records.component').then(
                                (m) => m.AbsenceViolationActionRecordsComponent
                            ),
                        data: { permission: 'Pages.PayrollManagement.AbsenceViolationActionRecords' },
                    },
                    {
                        path: 'absence-violation-action-logs',
                        loadComponent: () =>
                            import('./admin/payroll-management/absence-violation-action-logs/absence-violation-action-logs.component').then(
                                (m) => m.AbsenceViolationActionLogsComponent
                            ),
                        data: { permission: 'Pages.PayrollManagement.AbsenceViolationActionLogs' },
                    },
                    {
                        path: 'absence-types',
                        loadComponent: () =>
                            import('./admin/payroll-management/absence-types/absence-types.component').then(
                                (m) => m.AbsenceTypesComponent
                            ),
                        data: { permission: 'Pages.PayrollManagement.AbsenceTypes' },
                    },
                    {
                        path: 'absence-types/:id',
                        loadComponent: () =>
                            import('./admin/payroll-management/absence-types/absence-type-detail/absence-type-detail.component').then(
                                (m) => m.AbsenceTypeDetailComponent
                            ),
                        data: { permission: 'Pages.PayrollManagement.AbsenceTypes' },
                    },
                    {
                        path: 'employee-groups',
                        loadComponent: () =>
                            import('./admin/payroll-management/employee-groups/employee-groups.component').then(
                                (m) => m.EmployeeGroupsComponent
                            ),
                        data: { permission: 'Pages.PayrollManagement.EmployeeGroups' },
                    },
                    {
                        path: 'employee-groups/:id',
                        loadComponent: () =>
                            import('./admin/payroll-management/employee-groups/employee-group-detail/employee-group-detail.component').then(
                                (m) => m.EmployeeGroupDetailComponent
                            ),
                        data: { permission: 'Pages.PayrollManagement.EmployeeGroups' },
                    },
                    {
                        path: 'employee-sub-groups/:id',
                        loadComponent: () =>
                            import('./admin/payroll-management/employee-sub-group-detail/employee-sub-group-detail.component').then(
                                (m) => m.EmployeeSubGroupDetailComponent
                            ),
                        data: { permission: 'Pages.PayrollManagement.EmployeeSubGroups' },
                    },
                    {
                        path: 'payroll-areas',
                        loadComponent: () =>
                            import('./admin/payroll-management/payroll-areas/payroll-areas.component').then(
                                (m) => m.PayrollAreasComponent
                            ),
                        data: { permission: 'Pages.PayrollManagement.PayrollAreas' },
                    },
                    {
                        path: 'costing-file',
                        loadComponent: () =>
                            import('./admin/payroll-management/costing-file/costing-file.component').then(
                                (m) => m.CostingFileComponent
                            ),
                        data: { permission: 'Pages.PayrollManagement.CostingFile' },
                    },
                    {
                        // Bulk Import / Export. Ported from legacy
                        // HCM10.Web/UserControls/ImportExport/ (uscBulkImportExport + uscBulkImport +
                        // uscImportTimesheet; uscImportExport is dead code and has no screen here).
                        path: 'bulk-import-export',
                        loadComponent: () =>
                            import('./admin/import-export/bulk-import-export/bulk-import-export.component').then(
                                (m) => m.BulkImportExportComponent
                            ),
                        data: { permission: 'Pages.ImportExport.BulkImportExport' },
                    },
                    {
                        path: 'post-jv',
                        loadComponent: () =>
                            import('./admin/payroll-management/post-jv/post-jv.component').then(
                                (m) => m.PostJvComponent
                            ),
                        data: { permission: 'Pages.PayrollManagement.PostJv' },
                    },
                    {
                        // NOTE: this screen lives under admin/payroll/ (not admin/payroll-management/).
                        path: 'bank-file',
                        loadComponent: () =>
                            import('./admin/payroll/bank-file/bank-file.component').then((m) => m.BankFileComponent),
                        data: { permission: 'Pages.PayrollManagement.BankFiles' },
                    },
                    {
                        path: 'payroll-calendars',
                        loadComponent: () =>
                            import('./admin/payroll-management/payroll-calendars/payroll-calendars.component').then(
                                (m) => m.PayrollCalendarsComponent
                            ),
                        data: { permission: 'Pages.PayrollManagement.PayrollCalendars' },
                    },
                    {
                        path: 'payroll-control-records',
                        loadComponent: () =>
                            import('./admin/payroll-management/payroll-control-records/payroll-control-records.component').then(
                                (m) => m.PayrollControlRecordsComponent
                            ),
                        data: { permission: 'Pages.PayrollManagement.PayrollControlRecords' },
                    },
                    {
                        path: 'wagetypes',
                        loadComponent: () =>
                            import('./admin/payroll-management/wage-types/wage-types.component').then(
                                (m) => m.WageTypesComponent
                            ),
                        data: { permission: 'Pages.PayrollManagement.WageTypes' },
                    },
                    {
                        path: 'wagetypes/:id',
                        loadComponent: () =>
                            import('./admin/payroll-management/wage-types/wage-type-detail/wage-type-detail.component').then(
                                (m) => m.WageTypeDetailComponent
                            ),
                        data: { permission: 'Pages.PayrollManagement.WageTypes' },
                    },
                    {
                        path: 'wage-acc-group-details',
                        loadComponent: () =>
                            import('./admin/payroll-management/wage-acc-group-details/wage-acc-group-details.component').then(
                                (m) => m.WageAccGroupDetailsComponent
                            ),
                        data: { permission: 'Pages.PayrollManagement.WageAccGroupDetails' },
                    },
                    {
                        path: 'wage-accounts',
                        loadComponent: () =>
                            import('./admin/payroll-management/wage-accounts/wage-accounts.component').then(
                                (m) => m.WageAccountsComponent
                            ),
                        data: { permission: 'Pages.PayrollManagement.WageAccounts' },
                    },
                    {
                        // Finance Posting Management > WageAccount Assignment: every employee's rows (legacy
                        // EmployeeWageAccount_ListView); also on each employee's Wage Accounts section.
                        path: 'employee-wage-accounts',
                        loadComponent: () =>
                            import(
                                './admin/payroll-management/employee-wage-accounts/employee-wage-accounts-list.component'
                            ).then((m) => m.EmployeeWageAccountsListComponent),
                        data: { permission: 'Pages.PayrollManagement.EmployeeWageAccounts' },
                    },
                    {
                        path: 'wagetype-leaves',
                        loadComponent: () =>
                            import('./admin/payroll-management/wage-type-leaves/wage-type-leaves.component').then(
                                (m) => m.WageTypeLeavesComponent
                            ),
                        data: { permission: 'Pages.PayrollManagement.WageTypeLeaves' },
                    },
                    {
                        path: 'wagetype-security-roles',
                        loadComponent: () =>
                            import('./admin/payroll-management/wage-type-security-roles/wage-type-security-roles.component').then(
                                (m) => m.WageTypeSecurityRolesComponent
                            ),
                        data: { permission: 'Pages.PayrollManagement.WageTypeSecurityRoles' },
                    },
                    {
                        path: 'wagetype-registers',
                        loadComponent: () =>
                            import('./admin/payroll-management/wage-type-registers/wage-type-registers.component').then(
                                (m) => m.WageTypeRegistersComponent
                            ),
                        data: { permission: 'Pages.PayrollManagement.WageTypeRegisters' },
                    },
                    {
                        path: 'indemnity-pay-rules',
                        loadComponent: () =>
                            import('./admin/payroll-management/indemnity-pay-rules/indemnity-pay-rules.component').then(
                                (m) => m.IndemnityPayRulesComponent
                            ),
                        data: { permission: 'Pages.PayrollManagement.IndemnityPayRules' },
                    },
                    {
                        path: 'indemnity-pay-rule-details',
                        loadComponent: () =>
                            import('./admin/payroll-management/indemnity-pay-rule-details/indemnity-pay-rule-details.component').then(
                                (m) => m.IndemnityPayRuleDetailsComponent
                            ),
                        data: { permission: 'Pages.PayrollManagement.IndemnityPayRuleDetails' },
                    },
                    {
                        path: 'org-unit-wage-acc-groups',
                        loadComponent: () =>
                            import('./admin/payroll-management/org-unit-wage-acc-groups/org-unit-wage-acc-groups.component').then(
                                (m) => m.OrgUnitWageAccGroupsComponent
                            ),
                        data: { permission: 'Pages.PayrollManagement.OrgUnitWageAccGroups' },
                    },
                    {
                        path: 'social-securities',
                        loadComponent: () =>
                            import('./admin/payroll-management/social-securities/social-securities.component').then(
                                (m) => m.SocialSecuritiesComponent
                            ),
                        data: { permission: 'Pages.PayrollManagement.SocialSecurities' },
                    },
                    {
                        path: 'social-security-details',
                        loadComponent: () =>
                            import('./admin/payroll-management/social-security-details/social-security-details.component').then(
                                (m) => m.SocialSecurityDetailsComponent
                            ),
                        data: { permission: 'Pages.PayrollManagement.SocialSecurityDetails' },
                    },
                    {
                        path: 'social-security-marital-allowances',
                        loadComponent: () =>
                            import('./admin/payroll-management/social-security-marital-allowances/social-security-marital-allowances.component').then(
                                (m) => m.SocialSecurityMaritalAllowancesComponent
                            ),
                        data: { permission: 'Pages.PayrollManagement.SocialSecurityMaritalAllowances' },
                    },
                    {
                        path: 'social-security-education-allowances',
                        loadComponent: () =>
                            import('./admin/payroll-management/social-security-education-allowances/social-security-education-allowances.component').then(
                                (m) => m.SocialSecurityEducationAllowancesComponent
                            ),
                        data: { permission: 'Pages.PayrollManagement.SocialSecurityEducationAllowances' },
                    },
                    {
                        path: 'social-security-rules',
                        loadComponent: () =>
                            import('./admin/payroll-management/social-security-rules/social-security-rules.component').then(
                                (m) => m.SocialSecurityRulesComponent
                            ),
                        data: { permission: 'Pages.PayrollManagement.SocialSecurityRules' },
                    },
                    {
                        path: 'ticket-types',
                        loadComponent: () =>
                            import('./admin/payroll-management/ticket-types/ticket-types.component').then(
                                (m) => m.TicketTypesComponent
                            ),
                        data: { permission: 'Pages.PayrollManagement.TicketTypes' },
                    },
                    {
                        path: 'ticket-fares',
                        loadComponent: () =>
                            import('./admin/payroll-management/ticket-fares/ticket-fares.component').then(
                                (m) => m.TicketFaresComponent
                            ),
                        data: { permission: 'Pages.PayrollManagement.TicketFares' },
                    },
                    {
                        path: 'ticket-accrual-summaries',
                        loadComponent: () =>
                            import('./admin/payroll-management/ticket-accrual-summaries/ticket-accrual-summaries.component').then(
                                (m) => m.TicketAccrualSummariesComponent
                            ),
                        data: { permission: 'Pages.PayrollManagement.TicketAccrualSummaries' },
                    },
                    {
                        path: 'temp-benefit-types',
                        loadComponent: () =>
                            import('./admin/payroll-management/temp-benefit-types/temp-benefit-types.component').then(
                                (m) => m.TempBenefitTypesComponent
                            ),
                        data: { permission: 'Pages.PayrollManagement.TempBenefitTypes' },
                    },
                    {
                        path: 'temp-employee-benefits',
                        loadComponent: () =>
                            import('./admin/payroll-management/temp-employee-benefits/temp-employee-benefits.component').then(
                                (m) => m.TempEmployeeBenefitsComponent
                            ),
                        data: { permission: 'Pages.PayrollManagement.TempEmployeeBenefits' },
                    },
                    {
                        path: 'payroll-logs',
                        loadComponent: () =>
                            import('./admin/payroll-management/payroll-logs/payroll-logs.component').then(
                                (m) => m.PayrollLogsComponent
                            ),
                        data: { permission: 'Pages.PayrollManagement.PayrollLogs' },
                    },
                    {
                        path: 'cost-registers',
                        loadComponent: () =>
                            import('./admin/payroll-management/cost-registers/cost-registers.component').then(
                                (m) => m.CostRegistersComponent
                            ),
                        data: { permission: 'Pages.PayrollManagement.CostRegisters' },
                    },
                    {
                        path: 'cost-registers/:id',
                        loadComponent: () =>
                            import('./admin/payroll-management/cost-registers/cost-register-detail/cost-register-detail.component').then(
                                (m) => m.CostRegisterDetailComponent
                            ),
                        data: { permission: 'Pages.PayrollManagement.CostRegisters' },
                    },
                    {
                        path: 'cost-register-details',
                        loadComponent: () =>
                            import('./admin/payroll-management/cost-register-details/cost-register-details.component').then(
                                (m) => m.CostRegisterDetailsComponent
                            ),
                        data: { permission: 'Pages.PayrollManagement.CostRegisterDetails' },
                    },
                    {
                        path: 'salary-registers',
                        loadComponent: () =>
                            import('./admin/payroll-management/salary-registers/salary-registers.component').then(
                                (m) => m.SalaryRegistersComponent
                            ),
                        data: { permission: 'Pages.PayrollManagement.SalaryRegisters' },
                    },
                    {
                        path: 'salary-registers/:id',
                        loadComponent: () =>
                            import('./admin/payroll-management/salary-registers/salary-register-detail/salary-register-detail.component').then(
                                (m) => m.SalaryRegisterDetailComponent
                            ),
                        data: { permission: 'Pages.PayrollManagement.SalaryRegisters' },
                    },
                    {
                        path: 'salary-register-details',
                        loadComponent: () =>
                            import('./admin/payroll-management/salary-register-details/salary-register-details.component').then(
                                (m) => m.SalaryRegisterDetailsComponent
                            ),
                        data: { permission: 'Pages.PayrollManagement.SalaryRegisterDetails' },
                    },
                    {
                        path: 'salary-register-days-details',
                        loadComponent: () =>
                            import('./admin/payroll-management/salary-register-days-details/salary-register-days-details.component').then(
                                (m) => m.SalaryRegisterDaysDetailsComponent
                            ),
                        data: { permission: 'Pages.PayrollManagement.SalaryRegisterDaysDetails' },
                    },
                    {
                        path: 'simulation-salary-registers',
                        loadComponent: () =>
                            import('./admin/payroll-management/simulation-salary-registers/simulation-salary-registers.component').then(
                                (m) => m.SimulationSalaryRegistersComponent
                            ),
                        data: { permission: 'Pages.PayrollManagement.SimulationSalaryRegisters' },
                    },
                    {
                        path: 'simulation-salary-registers/:id',
                        loadComponent: () =>
                            import('./admin/payroll-management/simulation-salary-registers/simulation-salary-register-detail/simulation-salary-register-detail.component').then(
                                (m) => m.SimulationSalaryRegisterDetailComponent
                            ),
                        data: { permission: 'Pages.PayrollManagement.SimulationSalaryRegisters' },
                    },
                    {
                        path: 'simulation-salary-register-details',
                        loadComponent: () =>
                            import('./admin/payroll-management/simulation-salary-register-details/simulation-salary-register-details.component').then(
                                (m) => m.SimulationSalaryRegisterDetailsComponent
                            ),
                        data: { permission: 'Pages.PayrollManagement.SimulationSalaryRegisterDetails' },
                    },
                    {
                        path: 'simulation-salary-register-days-details',
                        loadComponent: () =>
                            import('./admin/payroll-management/simulation-salary-register-days-details/simulation-salary-register-days-details.component').then(
                                (m) => m.SimulationSalaryRegisterDaysDetailsComponent
                            ),
                        data: { permission: 'Pages.PayrollManagement.SimulationSalaryRegisterDaysDetails' },
                    },
                    {
                        path: 'gratuity-accrual-summaries',
                        loadComponent: () =>
                            import('./admin/payroll-management/gratuity-accrual-summaries/gratuity-accrual-summaries.component').then(
                                (m) => m.GratuityAccrualSummariesComponent
                            ),
                        data: { permission: 'Pages.PayrollManagement.GratuityAccrualSummaries' },
                    },
                    {
                        path: 'leave-accrual-summaries',
                        loadComponent: () =>
                            import('./admin/payroll-management/leave-accrual-summaries/leave-accrual-summaries.component').then(
                                (m) => m.LeaveAccrualSummariesComponent
                            ),
                        data: { permission: 'Pages.PayrollManagement.LeaveAccrualSummaries' },
                    },
                    {
                        path: 'auditLogs',
                        loadComponent: () =>
                            import('./admin/audit-logs/audit-logs.component').then((m) => m.AuditLogsComponent),
                        data: { permission: 'Pages.Administration.AuditLogs' },
                    },
                    {
                        path: 'entity-changes/:entityId/:entityTypeFullName',
                        loadComponent: () =>
                            import('./admin/entity-changes/entity-changes.component').then(
                                (m) => m.EntityChangesComponent
                            ),
                        data: { permission: 'Pages.Administration.EntityChanges.FullHistory' },
                    },
                    {
                        path: 'maintenance',
                        loadComponent: () =>
                            import('./admin/maintenance/maintenance.component').then((m) => m.MaintenanceComponent),
                        data: { permission: 'Pages.Administration.Host.Maintenance' },
                    },
                    {
                        path: 'health-check-ui',
                        loadComponent: () =>
                            import('./admin/health-check-ui/health-check-ui.component').then(
                                (m) => m.HealthCheckUIComponent
                            ),
                        data: { permission: 'Pages.Administration.Host.HealthCheck' },
                    },
                    {
                        path: 'hostSettings',
                        loadComponent: () =>
                            import('./admin/settings/host-settings.component').then((m) => m.HostSettingsComponent),
                        data: { permission: 'Pages.Administration.Host.Settings' },
                    },
                    {
                        path: 'active-sessions',
                        loadComponent: () =>
                            import('./admin/active-sessions/active-sessions.component').then(
                                (m) => m.ActiveSessionsComponent
                            ),
                        data: { permission: 'Pages.Administration.ActiveSessions' },
                    },
                    {
                        path: 'editions',
                        loadComponent: () =>
                            import('./admin/editions/editions.component').then((m) => m.EditionsComponent),
                        data: { permission: 'Pages.Editions' },
                    },
                    {
                        path: 'languages',
                        loadComponent: () =>
                            import('./admin/languages/languages.component').then((m) => m.LanguagesComponent),
                        data: { permission: 'Pages.Administration.Languages' },
                    },
                    {
                        path: 'languages/:name/texts',
                        loadComponent: () =>
                            import('./admin/languages/language-texts.component').then((m) => m.LanguageTextsComponent),
                        data: { permission: 'Pages.Administration.Languages.ChangeTexts' },
                    },
                    {
                        path: 'tenants',
                        loadComponent: () =>
                            import('./admin/tenants/tenants.component').then((m) => m.TenantsComponent),
                        data: { permission: 'Pages.Tenants' },
                    },
                    {
                        path: 'announcements',
                        loadComponent: () =>
                            import('./admin/personnel-administration/announcements/announcements.component').then(
                                (m) => m.AnnouncementsComponent
                            ),
                        data: { permission: 'Pages.PersonnelAdministration.News' },
                    },
                    {
                        path: 'employees',
                        loadComponent: () =>
                            import('./admin/personnel-administration/employees/employees.component').then(
                                (m) => m.EmployeesComponent
                            ),
                        data: { permission: 'Pages.PersonnelAdministration.Employees' },
                    },
                    {
                        path: 'employee-workbench',
                        loadComponent: () =>
                            import('./admin/personnel-administration/employee-workbench/employee-workbench.component').then(
                                (m) => m.EmployeeWorkbenchComponent
                            ),
                        data: { permission: 'Pages.PersonnelAdministration.EmployeeWorkbench' },
                    },
                    {
                        path: 'report-designer-devexpress',
                        loadComponent: () =>
                            import(
                                './admin/report-designer-devexpress/report-designer-devexpress.component'
                            ).then((m) => m.ReportDesignerDevExpressComponent),
                        data: { permission: 'Pages.Reports.DesignerDevExpress' },
                    },
                    {
                        // Same designer screen, opened on a specific report (Edit action of the Print
                        // Reports launcher). Without the param the component falls back to 'PayslipEn'.
                        path: 'report-designer-devexpress/:reportName',
                        loadComponent: () =>
                            import(
                                './admin/report-designer-devexpress/report-designer-devexpress.component'
                            ).then((m) => m.ReportDesignerDevExpressComponent),
                        data: { permission: 'Pages.Reports.DesignerDevExpress' },
                    },
                    {
                        // REPORT DISTRIBUTION: schedule list.
                        path: 'report-distribution',
                        loadComponent: () =>
                            import('./admin/report-distribution/report-distribution.component').then(
                                (m) => m.ReportDistributionComponent
                            ),
                        data: { permission: 'Pages.Reports.Distribution' },
                    },
                    {
                        // Four-step wizard, new schedule.
                        path: 'report-distribution/wizard',
                        loadComponent: () =>
                            import(
                                './admin/report-distribution/wizard/report-schedule-wizard.component'
                            ).then((m) => m.ReportScheduleWizardComponent),
                        data: { permission: 'Pages.Reports.Distribution' },
                    },
                    {
                        // Same wizard, editing an existing schedule.
                        path: 'report-distribution/wizard/:id',
                        loadComponent: () =>
                            import(
                                './admin/report-distribution/wizard/report-schedule-wizard.component'
                            ).then((m) => m.ReportScheduleWizardComponent),
                        data: { permission: 'Pages.Reports.Distribution' },
                    },
                    {
                        // Run history for one schedule, with the per-recipient delivery breakdown.
                        path: 'report-distribution/runs/:id',
                        loadComponent: () =>
                            import(
                                './admin/report-distribution/runs/report-schedule-runs.component'
                            ).then((m) => m.ReportScheduleRunsComponent),
                        data: { permission: 'Pages.Reports.Distribution' },
                    },
                    {
                        // PRINT REPORTS LAUNCHER (legacy HRMS "Print Reports"): catalog list + Dx viewer.
                        path: 'print-reports-launcher',
                        loadComponent: () =>
                            import(
                                './admin/print-reports-launcher/print-reports-launcher.component'
                            ).then((m) => m.PrintReportsLauncherComponent),
                        data: { permission: 'Pages.Reports.PrintReports' },
                    },
                    {
                        path: 'print-reports-launcher/view/:reportName',
                        loadComponent: () =>
                            import(
                                './admin/print-reports-launcher/view/print-report-view.component'
                            ).then((m) => m.PrintReportViewComponent),
                        data: { permission: 'Pages.Reports.PrintReports' },
                    },
                    {
                        // ANALYSIS GRID REPORTS (legacy HCM10.Web/UserControls/Reports/Analysis).
                        // Every report in the wave adds one entry of exactly this shape.
                        path: 'reports/analysis/employee-contract',
                        loadComponent: () =>
                            import('./admin/reports/analysis/employee-contract-report/employee-contract-report.component').then(
                                (m) => m.EmployeeContractReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.EmployeeContract' },
                    },
                    {
                        path: 'reports/analysis/project-costing',
                        loadComponent: () =>
                            import('./admin/reports/analysis/project-costing-report/project-costing-report.component').then(
                                (m) => m.ProjectCostingReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.ProjectCosting' },
                    },
                    {
                        path: 'reports/analysis/project-costing-custom052',
                        loadComponent: () =>
                            import('./admin/reports/analysis/project-costing-custom052-report/project-costing-custom052-report.component').then(
                                (m) => m.ProjectCostingCustom052ReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.ProjectCostingCustom052' },
                    },
                    {
                        path: 'reports/analysis/project-monthwise-summary',
                        loadComponent: () =>
                            import('./admin/reports/analysis/project-monthwise-summary-report/project-monthwise-summary-report.component').then(
                                (m) => m.ProjectMonthwiseSummaryReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.ProjectMonthwiseSummary' },
                    },
                    {
                        path: 'reports/analysis/project-wise-accrual',
                        loadComponent: () =>
                            import('./admin/reports/analysis/project-wise-accrual-report/project-wise-accrual-report.component').then(
                                (m) => m.ProjectWiseAccrualReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.ProjectWiseAccrual' },
                    },
                    {
                        path: 'reports/analysis/applicant-search',
                        loadComponent: () =>
                            import('./admin/reports/analysis/applicant-search-report/applicant-search-report.component').then(
                                (m) => m.ApplicantSearchReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.ApplicantSearch' },
                    },
                    {
                        path: 'reports/analysis/candidate-onb-init',
                        loadComponent: () =>
                            import('./admin/reports/analysis/candidate-onb-init-report/candidate-onb-init-report.component').then(
                                (m) => m.CandidateOnbInitReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.CandidateOnbInit' },
                    },
                    {
                        path: 'reports/analysis/vacancy-status',
                        loadComponent: () =>
                            import('./admin/reports/analysis/vacancy-status-report/vacancy-status-report.component').then(
                                (m) => m.VacancyStatusReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.VacancyStatus' },
                    },
                    {
                        path: 'reports/analysis/employee-accommodation',
                        loadComponent: () =>
                            import('./admin/reports/analysis/employee-accommodation-report/employee-accommodation-report.component').then(
                                (m) => m.EmployeeAccommodationReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.EmployeeAccommodation' },
                    },
                    {
                        // TRANSACTION ANALYSIS GRID REPORTS (legacy HCM10.Web/UserControls/Reports/Analysis/Transaction).
                        path: 'reports/analysis/news',
                        loadComponent: () =>
                            import('./admin/reports/analysis/news-report/news-report.component').then(
                                (m) => m.NewsReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.News' },
                    },
                    {
                        path: 'reports/analysis/employee-asset-invoice',
                        loadComponent: () =>
                            import('./admin/reports/analysis/employee-asset-invoice-report/employee-asset-invoice-report.component').then(
                                (m) => m.EmployeeAssetInvoiceReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.EmployeeAssetInvoice' },
                    },
                    {
                        path: 'reports/analysis/employee-disciplinary',
                        loadComponent: () =>
                            import('./admin/reports/analysis/employee-disciplinary-report/employee-disciplinary-report.component').then(
                                (m) => m.EmployeeDisciplinaryReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.EmployeeDisciplinary' },
                    },
                    {
                        path: 'reports/analysis/employee-document',
                        loadComponent: () =>
                            import('./admin/reports/analysis/employee-document-report/employee-document-report.component').then(
                                (m) => m.EmployeeDocumentReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.EmployeeDocument' },
                    },
                    {
                        path: 'reports/analysis/employee-document-custom033',
                        loadComponent: () =>
                            import('./admin/reports/analysis/employee-document-custom033-report/employee-document-custom033-report.component').then(
                                (m) => m.EmployeeDocumentCustom033ReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.EmployeeDocumentCustom033' },
                    },
                    {
                        path: 'reports/analysis/employee-health-reimburse',
                        loadComponent: () =>
                            import('./admin/reports/analysis/employee-health-reimburse-report/employee-health-reimburse-report.component').then(
                                (m) => m.EmployeeHealthReimburseReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.EmployeeHealthReimburse' },
                    },
                    {
                        path: 'reports/analysis/employee-action',
                        loadComponent: () =>
                            import('./admin/reports/analysis/employee-action-report/employee-action-report.component').then(
                                (m) => m.EmployeeActionReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.EmployeeAction' },
                    },
                    {
                        path: 'reports/analysis/employee-action-change',
                        loadComponent: () =>
                            import('./admin/reports/analysis/employee-action-change-report/employee-action-change-report.component').then(
                                (m) => m.EmployeeActionChangeReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.EmployeeActionChange' },
                    },
                    {
                        path: 'reports/analysis/employee-asset',
                        loadComponent: () =>
                            import('./admin/reports/analysis/employee-asset-report/employee-asset-report.component').then(
                                (m) => m.EmployeeAssetReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.EmployeeAsset' },
                    },
                    {
                        path: 'reports/analysis/employee-attendance',
                        loadComponent: () =>
                            import('./admin/reports/analysis/employee-attendance-report/employee-attendance-report.component').then(
                                (m) => m.EmployeeAttendanceReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.EmployeeAttendance' },
                    },
                    {
                        path: 'reports/analysis/employee-bank',
                        loadComponent: () =>
                            import('./admin/reports/analysis/employee-bank-report/employee-bank-report.component').then(
                                (m) => m.EmployeeBankReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.EmployeeBank' },
                    },
                    {
                        path: 'reports/analysis/employee-basic-pay',
                        loadComponent: () =>
                            import('./admin/reports/analysis/employee-basic-pay-report/employee-basic-pay-report.component').then(
                                (m) => m.EmployeeBasicPayReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.EmployeeBasicPay' },
                    },
                    {
                        path: 'reports/analysis/employee-manager',
                        loadComponent: () =>
                            import('./admin/reports/analysis/employee-manager-report/employee-manager-report.component').then(
                                (m) => m.EmployeeManagerReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.EmployeeManager' },
                    },
                    {
                        path: 'reports/analysis/employee-post-wise',
                        loadComponent: () =>
                            import('./admin/reports/analysis/employee-post-wise-report/employee-post-wise-report.component').then(
                                (m) => m.EmployeePostWiseReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.EmployeePostWise' },
                    },
                    {
                        path: 'reports/analysis/employee-rejoin',
                        loadComponent: () =>
                            import('./admin/reports/analysis/employee-rejoin-report/employee-rejoin-report.component').then(
                                (m) => m.EmployeeRejoinReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.EmployeeRejoin' },
                    },
                    {
                        path: 'reports/analysis/employee-salary-change',
                        loadComponent: () =>
                            import('./admin/reports/analysis/employee-salary-change-report/employee-salary-change-report.component').then(
                                (m) => m.EmployeeSalaryChangeReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.EmployeeSalaryChange' },
                    },
                    {
                        path: 'reports/analysis/employee-sponsor',
                        loadComponent: () =>
                            import('./admin/reports/analysis/employee-sponsor-report/employee-sponsor-report.component').then(
                                (m) => m.EmployeeSponsorReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.EmployeeSponsor' },
                    },
                    {
                        path: 'reports/analysis/employee-status',
                        loadComponent: () =>
                            import('./admin/reports/analysis/employee-status-report/employee-status-report.component').then(
                                (m) => m.EmployeeStatusReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.EmployeeStatus' },
                    },
                    {
                        path: 'reports/analysis/employee-transfer',
                        loadComponent: () =>
                            import('./admin/reports/analysis/employee-transfer-report/employee-transfer-report.component').then(
                                (m) => m.EmployeeTransferReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.EmployeeTransfer' },
                    },
                    {
                        path: 'reports/analysis/employee-work-location',
                        loadComponent: () =>
                            import('./admin/reports/analysis/employee-work-location-report/employee-work-location-report.component').then(
                                (m) => m.EmployeeWorkLocationReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.EmployeeWorkLocation' },
                    },
                    {
                        path: 'reports/analysis/employee-workflow-role',
                        loadComponent: () =>
                            import('./admin/reports/analysis/employee-workflow-role-report/employee-workflow-role-report.component').then(
                                (m) => m.EmployeeWorkflowRoleReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.EmployeeWorkflowRole' },
                    },
                    {
                        path: 'reports/analysis/salary-benefits',
                        loadComponent: () =>
                            import('./admin/reports/analysis/salary-benefits-report/salary-benefits-report.component').then(
                                (m) => m.SalaryBenefitsReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.SalaryBenefits' },
                    },
                    {
                        path: 'reports/analysis/salary-by-nationality',
                        loadComponent: () =>
                            import('./admin/reports/analysis/salary-by-nationality-report/salary-by-nationality-report.component').then(
                                (m) => m.SalaryByNationalityReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.SalaryByNationality' },
                    },
                    {
                        path: 'reports/analysis/staff-headcount',
                        loadComponent: () =>
                            import('./admin/reports/analysis/staff-headcount-report/staff-headcount-report.component').then(
                                (m) => m.StaffHeadcountReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.StaffHeadcount' },
                    },
                    {
                        path: 'reports/analysis/employee-bonus',
                        loadComponent: () =>
                            import('./admin/reports/analysis/employee-bonus-report/employee-bonus-report.component').then(
                                (m) => m.EmployeeBonusReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.EmployeeBonus' },
                    },
                    {
                        path: 'reports/analysis/employee-ctc',
                        loadComponent: () =>
                            import('./admin/reports/analysis/employee-ctc-report/employee-ctc-report.component').then(
                                (m) => m.EmployeeCTCReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.EmployeeCTC' },
                    },
                    {
                        path: 'reports/analysis/employee-deduction',
                        loadComponent: () =>
                            import('./admin/reports/analysis/employee-deduction-report/employee-deduction-report.component').then(
                                (m) => m.EmployeeDeductionReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.EmployeeDeduction' },
                    },
                    {
                        path: 'reports/analysis/employee-history',
                        loadComponent: () =>
                            import('./admin/reports/analysis/employee-history-report/employee-history-report.component').then(
                                (m) => m.EmployeeHistoryReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.EmployeeHistory' },
                    },
                    {
                        path: 'reports/analysis/employee-incentive',
                        loadComponent: () =>
                            import('./admin/reports/analysis/employee-incentive-report/employee-incentive-report.component').then(
                                (m) => m.EmployeeIncentiveReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.EmployeeIncentive' },
                    },
                    {
                        path: 'reports/analysis/employee-info',
                        loadComponent: () =>
                            import('./admin/reports/analysis/employee-info-report/employee-info-report.component').then(
                                (m) => m.EmployeeInfoReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.EmployeeInfo' },
                    },
                    {
                        // PAYROLL analysis grid reports (legacy
                        // HCM10.Web/UserControls/Reports/Analysis/PayrollReport).
                        path: 'reports/analysis/basic-salary-register',
                        loadComponent: () =>
                            import('./admin/reports/analysis/basic-salary-register-report/basic-salary-register-report.component').then(
                                (m) => m.BasicSalaryRegisterReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.BasicSalaryRegister' },
                    },
                    {
                        path: 'reports/analysis/salary-register',
                        loadComponent: () =>
                            import('./admin/reports/analysis/salary-register-report/salary-register-report.component').then(
                                (m) => m.SalaryRegisterReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.SalaryRegister' },
                    },
                    {
                        path: 'reports/analysis/payroll-sheet',
                        loadComponent: () =>
                            import('./admin/reports/analysis/payroll-sheet-report/payroll-sheet-report.component').then(
                                (m) => m.PayrollSheetReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.PayrollSheet' },
                    },
                    {
                        path: 'reports/analysis/payroll-sheet-custom023',
                        loadComponent: () =>
                            import('./admin/reports/analysis/payroll-sheet-custom023-report/payroll-sheet-custom023-report.component').then(
                                (m) => m.PayrollSheetCustom023ReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.PayrollSheetCustom023' },
                    },
                    {
                        path: 'reports/analysis/payroll-jv-custom017',
                        loadComponent: () =>
                            import('./admin/reports/analysis/payroll-jv-custom017-report/payroll-jv-custom017-report.component').then(
                                (m) => m.PayrollJVCustom017ReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.PayrollJVCustom017' },
                    },
                    {
                        path: 'reports/analysis/payroll-jv-custom016-loan-format-bmc',
                        loadComponent: () =>
                            import(
                                './admin/reports/analysis/payroll-jv-custom016-loan-format-bmc-report/payroll-jv-custom016-loan-format-bmc-report.component'
                            ).then((m) => m.PayrollJVCustom016LoanFormatBmcReportComponent),
                        data: { permission: 'Pages.Reports.Analysis.PayrollJVCustom016LoanFormatBmc' },
                    },
                    {
                        path: 'reports/analysis/payroll-jv-custom016-loan-format-myb',
                        loadComponent: () =>
                            import(
                                './admin/reports/analysis/payroll-jv-custom016-loan-format-myb-report/payroll-jv-custom016-loan-format-myb-report.component'
                            ).then((m) => m.PayrollJVCustom016LoanFormatMybReportComponent),
                        data: { permission: 'Pages.Reports.Analysis.PayrollJVCustom016LoanFormatMyb' },
                    },
                    {
                        path: 'reports/analysis/payroll-jv-custom016-main-format-bmc',
                        loadComponent: () =>
                            import(
                                './admin/reports/analysis/payroll-jv-custom016-main-format-bmc-report/payroll-jv-custom016-main-format-bmc-report.component'
                            ).then((m) => m.PayrollJVCustom016MainFormatBmcReportComponent),
                        data: { permission: 'Pages.Reports.Analysis.PayrollJVCustom016MainFormatBmc' },
                    },
                    {
                        path: 'reports/analysis/payroll-jv-custom016-main-format-myb',
                        loadComponent: () =>
                            import(
                                './admin/reports/analysis/payroll-jv-custom016-main-format-myb-report/payroll-jv-custom016-main-format-myb-report.component'
                            ).then((m) => m.PayrollJVCustom016MainFormatMybReportComponent),
                        data: { permission: 'Pages.Reports.Analysis.PayrollJVCustom016MainFormatMyb' },
                    },
                    {
                        path: 'reports/analysis/payroll-jv-custom016-detail',
                        loadComponent: () =>
                            import(
                                './admin/reports/analysis/payroll-jv-custom016-detail-report/payroll-jv-custom016-detail-report.component'
                            ).then((m) => m.PayrollJVCustom016DetailReportComponent),
                        data: { permission: 'Pages.Reports.Analysis.PayrollJVCustom016Detail' },
                    },
                    {
                        path: 'reports/analysis/payroll-jv-custom016-leave-provision',
                        loadComponent: () =>
                            import(
                                './admin/reports/analysis/payroll-jv-custom016-leave-provision-report/payroll-jv-custom016-leave-provision-report.component'
                            ).then((m) => m.PayrollJVCustom016LeaveProvisionReportComponent),
                        data: { permission: 'Pages.Reports.Analysis.PayrollJVCustom016LeaveProvision' },
                    },
                    {
                        path: 'reports/analysis/payroll-jv-custom016-indemnity-provision',
                        loadComponent: () =>
                            import(
                                './admin/reports/analysis/payroll-jv-custom016-indemnity-provision-report/payroll-jv-custom016-indemnity-provision-report.component'
                            ).then((m) => m.PayrollJVCustom016IndemnityProvisionReportComponent),
                        data: { permission: 'Pages.Reports.Analysis.PayrollJVCustom016IndemnityProvision' },
                    },
                    {
                        path: 'reports/analysis/payroll-jv-custom018',
                        loadComponent: () =>
                            import('./admin/reports/analysis/payroll-jv-custom018-report/payroll-jv-custom018-report.component').then(
                                (m) => m.PayrollJVCustom018ReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.PayrollJVCustom018' },
                    },
                    {
                        path: 'reports/analysis/payroll-jv-custom019',
                        loadComponent: () =>
                            import('./admin/reports/analysis/payroll-jv-custom019-report/payroll-jv-custom019-report.component').then(
                                (m) => m.PayrollJVCustom019ReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.PayrollJVCustom019' },
                    },
                    {
                        path: 'reports/analysis/payroll-jv-custom023',
                        loadComponent: () =>
                            import('./admin/reports/analysis/payroll-jv-custom023-report/payroll-jv-custom023-report.component').then(
                                (m) => m.PayrollJVCustom023ReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.PayrollJVCustom023' },
                    },
                    {
                        path: 'reports/analysis/payroll-jv-custom030',
                        loadComponent: () =>
                            import('./admin/reports/analysis/payroll-jv-custom030-report/payroll-jv-custom030-report.component').then(
                                (m) => m.PayrollJVCustom030ReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.PayrollJVCustom030' },
                    },
                    {
                        path: 'reports/analysis/payroll-jv-custom035',
                        loadComponent: () =>
                            import('./admin/reports/analysis/payroll-jv-custom035-report/payroll-jv-custom035-report.component').then(
                                (m) => m.PayrollJVCustom035ReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.PayrollJVCustom035' },
                    },
                    {
                        path: 'reports/analysis/payroll-jv-custom045',
                        loadComponent: () =>
                            import('./admin/reports/analysis/payroll-jv-custom045-report/payroll-jv-custom045-report.component').then(
                                (m) => m.PayrollJVCustom045ReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.PayrollJVCustom045' },
                    },
                    {
                        path: 'reports/analysis/payroll-jv-custom051',
                        loadComponent: () =>
                            import('./admin/reports/analysis/payroll-jv-custom051-report/payroll-jv-custom051-report.component').then(
                                (m) => m.PayrollJVCustom051ReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.PayrollJVCustom051' },
                    },
                    {
                        path: 'reports/analysis/payroll-jv-custom042-salary',
                        loadComponent: () =>
                            import('./admin/reports/analysis/payroll-jv-custom042-salary-report/payroll-jv-custom042-salary-report.component').then(
                                (m) => m.PayrollJVCustom042SalaryReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.PayrollJVCustom042Salary' },
                    },
                    {
                        path: 'reports/analysis/payroll-jv-custom042-advance-salary',
                        loadComponent: () =>
                            import('./admin/reports/analysis/payroll-jv-custom042-advance-salary-report/payroll-jv-custom042-advance-salary-report.component').then(
                                (m) => m.PayrollJVCustom042AdvanceSalaryReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.PayrollJVCustom042AdvanceSalary' },
                    },
                    {
                        path: 'reports/analysis/payroll-jv-custom042-annual-leave-provision',
                        loadComponent: () =>
                            import('./admin/reports/analysis/payroll-jv-custom042-annual-leave-provision-report/payroll-jv-custom042-annual-leave-provision-report.component').then(
                                (m) => m.PayrollJVCustom042AnnualLeaveProvisionReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.PayrollJVCustom042AnnualLeaveProvision' },
                    },
                    {
                        path: 'reports/analysis/payroll-jv-custom042-public-holiday-leave-provision',
                        loadComponent: () =>
                            import('./admin/reports/analysis/payroll-jv-custom042-public-holiday-leave-provision-report/payroll-jv-custom042-public-holiday-leave-provision-report.component').then(
                                (m) => m.PayrollJVCustom042PublicHolidayLeaveProvisionReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.PayrollJVCustom042PublicHolidayLeaveProvision' },
                    },
                    {
                        path: 'reports/analysis/payroll-jv-custom042-ramadan-time-back-leave-provision',
                        loadComponent: () =>
                            import('./admin/reports/analysis/payroll-jv-custom042-ramadan-time-back-leave-provision-report/payroll-jv-custom042-ramadan-time-back-leave-provision-report.component').then(
                                (m) => m.PayrollJVCustom042RamadanTimeBackLeaveProvisionReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.PayrollJVCustom042RamadanTimeBackLeaveProvision' },
                    },
                    {
                        path: 'reports/analysis/payroll-jv-custom042-lieu-day-leave-provision',
                        loadComponent: () =>
                            import('./admin/reports/analysis/payroll-jv-custom042-lieu-day-leave-provision-report/payroll-jv-custom042-lieu-day-leave-provision-report.component').then(
                                (m) => m.PayrollJVCustom042LieuDayLeaveProvisionReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.PayrollJVCustom042LieuDayLeaveProvision' },
                    },
                    {
                        path: 'reports/analysis/payroll-jv-custom042-indemnity-provision',
                        loadComponent: () =>
                            import('./admin/reports/analysis/payroll-jv-custom042-indemnity-provision-report/payroll-jv-custom042-indemnity-provision-report.component').then(
                                (m) => m.PayrollJVCustom042IndemnityProvisionReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.PayrollJVCustom042IndemnityProvision' },
                    },
                    {
                        path: 'reports/analysis/payroll-jv-custom042-overtime',
                        loadComponent: () =>
                            import('./admin/reports/analysis/payroll-jv-custom042-overtime-report/payroll-jv-custom042-overtime-report.component').then(
                                (m) => m.PayrollJVCustom042OvertimeReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.PayrollJVCustom042Overtime' },
                    },
                    {
                        path: 'reports/analysis/payroll-jv-custom042-missing-accounts',
                        loadComponent: () =>
                            import('./admin/reports/analysis/payroll-jv-custom042-missing-accounts-report/payroll-jv-custom042-missing-accounts-report.component').then(
                                (m) => m.PayrollJVCustom042MissingAccountsReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.PayrollJVCustom042MissingAccounts' },
                    },
                    {
                        path: 'reports/analysis/payroll-jv-custom042-employee-wise-break-down',
                        loadComponent: () =>
                            import('./admin/reports/analysis/payroll-jv-custom042-employee-wise-break-down-report/payroll-jv-custom042-employee-wise-break-down-report.component').then(
                                (m) => m.PayrollJVCustom042EmployeeWiseBreakDownReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.PayrollJVCustom042EmployeeWiseBreakDown' },
                    },
                    {
                        path: 'reports/analysis/payroll-ctc',
                        loadComponent: () =>
                            import('./admin/reports/analysis/payroll-ctc-report/payroll-ctc-report.component').then(
                                (m) => m.PayrollCTCReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.PayrollCTC' },
                    },
                    {
                        path: 'reports/analysis/payroll-net-pay-contract-diff',
                        loadComponent: () =>
                            import('./admin/reports/analysis/payroll-net-pay-contract-diff-report/payroll-net-pay-contract-diff-report.component').then(
                                (m) => m.PayrollNetPayContractDiffReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.PayrollNetPayContractDiff' },
                    },
                    {
                        path: 'reports/analysis/pre-payroll-report',
                        loadComponent: () =>
                            import('./admin/reports/analysis/pre-payroll-report/pre-payroll-report.component').then(
                                (m) => m.PrePayrollReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.PrePayrollReport' },
                    },
                    {
                        path: 'reports/analysis/salary-deduction',
                        loadComponent: () =>
                            import('./admin/reports/analysis/salary-deduction-report/salary-deduction-report.component').then(
                                (m) => m.SalaryDeductionReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.SalaryDeduction' },
                    },
                    {
                        path: 'reports/analysis/salary-forecast',
                        loadComponent: () =>
                            import('./admin/reports/analysis/salary-forecast-report/salary-forecast-report.component').then(
                                (m) => m.SalaryForecastReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.SalaryForecast' },
                    },
                    {
                        path: 'reports/analysis/salary-retro-result',
                        loadComponent: () =>
                            import('./admin/reports/analysis/salary-retro-result-report/salary-retro-result-report.component').then(
                                (m) => m.SalaryRetroResultReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.SalaryRetroResult' },
                    },
                    {
                        path: 'reports/analysis/service-bonus',
                        loadComponent: () =>
                            import('./admin/reports/analysis/service-bonus-report/service-bonus-report.component').then(
                                (m) => m.ServiceBonusReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.ServiceBonus' },
                    },
                    {
                        path: 'reports/analysis/staff-notin-payroll',
                        loadComponent: () =>
                            import('./admin/reports/analysis/staff-notin-payroll-report/staff-notin-payroll-report.component').then(
                                (m) => m.StaffNotinPayrollReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.StaffNotinPayroll' },
                    },
                    {
                        path: 'reports/analysis/staff-overtime',
                        loadComponent: () =>
                            import('./admin/reports/analysis/staff-overtime-report/staff-overtime-report.component').then(
                                (m) => m.StaffOvertimeReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.StaffOvertime' },
                    },
                    {
                        path: 'reports/analysis/staff-turnover',
                        loadComponent: () =>
                            import('./admin/reports/analysis/staff-turnover-report/staff-turnover-report.component').then(
                                (m) => m.StaffTurnoverReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.StaffTurnover' },
                    },
                    {
                        path: 'reports/analysis/payroll-analysis',
                        loadComponent: () =>
                            import('./admin/reports/analysis/payroll-analysis-report/payroll-analysis-report.component').then(
                                (m) => m.PayrollAnalysisReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.PayrollAnalysis' },
                    },
                    {
                        path: 'reports/analysis/payroll-analysis-by-dept',
                        loadComponent: () =>
                            import('./admin/reports/analysis/payroll-analysis-by-dept-report/payroll-analysis-by-dept-report.component').then(
                                (m) => m.PayrollAnalysisByDeptReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.PayrollAnalysisByDept' },
                    },
                    {
                        path: 'reports/analysis/attendance-log',
                        loadComponent: () =>
                            import('./admin/reports/analysis/attendance-log-report/attendance-log-report.component').then(
                                (m) => m.AttendanceLogReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.AttendanceLog' },
                    },
                    {
                        path: 'reports/analysis/emp-attendance-log',
                        loadComponent: () =>
                            import('./admin/reports/analysis/emp-attendance-log-report/emp-attendance-log-report.component').then(
                                (m) => m.EmpAttendanceLogReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.EmpAttendanceLog' },
                    },
                    {
                        path: 'reports/analysis/daily-attendance-summary',
                        loadComponent: () =>
                            import('./admin/reports/analysis/daily-attendance-summary-report/daily-attendance-summary-report.component').then(
                                (m) => m.DailyAttendanceSummaryReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.DailyAttendanceSummary' },
                    },
                    {
                        path: 'reports/analysis/daily-man-hours-summary',
                        loadComponent: () =>
                            import('./admin/reports/analysis/daily-man-hours-summary-report/daily-man-hours-summary-report.component').then(
                                (m) => m.DailyManHoursSummaryReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.DailyManHoursSummary' },
                    },
                    {
                        path: 'reports/analysis/employee-duty-period',
                        loadComponent: () =>
                            import('./admin/reports/analysis/employee-duty-period-report/employee-duty-period-report.component').then(
                                (m) => m.EmployeeDutyPeriodReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.EmployeeDutyPeriod' },
                    },
                    {
                        path: 'reports/analysis/late-early-log',
                        loadComponent: () =>
                            import('./admin/reports/analysis/late-early-log-report/late-early-log-report.component').then(
                                (m) => m.LateEarlyLogReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.LateEarlyLog' },
                    },
                    {
                        path: 'reports/analysis/late-early-log-with-photo',
                        loadComponent: () =>
                            import('./admin/reports/analysis/late-early-log-with-photo-report/late-early-log-with-photo-report.component').then(
                                (m) => m.LateEarlyLogWithPhotoReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.LateEarlyLogWithPhoto' },
                    },
                    // Per-customer TimeReport variants (legacy usc*_Custom0NN controls). Each is a
                    // separate customer implementation with its own column set, so each gets its own
                    // route and its own permission rather than a query parameter on the base screen.
                    {
                        path: 'reports/analysis/late-early-log-custom019',
                        loadComponent: () =>
                            import(
                                './admin/reports/analysis/late-early-log-custom019-report/late-early-log-custom019-report.component'
                            ).then((m) => m.LateEarlyLogCustom019ReportComponent),
                        data: { permission: 'Pages.Reports.Analysis.LateEarlyLogCustom019' },
                    },
                    {
                        path: 'reports/analysis/late-early-log-custom023',
                        loadComponent: () =>
                            import(
                                './admin/reports/analysis/late-early-log-custom023-report/late-early-log-custom023-report.component'
                            ).then((m) => m.LateEarlyLogCustom023ReportComponent),
                        data: { permission: 'Pages.Reports.Analysis.LateEarlyLogCustom023' },
                    },
                    {
                        path: 'reports/analysis/late-early-log-custom033',
                        loadComponent: () =>
                            import(
                                './admin/reports/analysis/late-early-log-custom033-report/late-early-log-custom033-report.component'
                            ).then((m) => m.LateEarlyLogCustom033ReportComponent),
                        data: { permission: 'Pages.Reports.Analysis.LateEarlyLogCustom033' },
                    },
                    {
                        path: 'reports/analysis/late-early-log-custom036',
                        loadComponent: () =>
                            import(
                                './admin/reports/analysis/late-early-log-custom036-report/late-early-log-custom036-report.component'
                            ).then((m) => m.LateEarlyLogCustom036ReportComponent),
                        data: { permission: 'Pages.Reports.Analysis.LateEarlyLogCustom036' },
                    },
                    {
                        path: 'reports/analysis/late-early-log-custom040',
                        loadComponent: () =>
                            import(
                                './admin/reports/analysis/late-early-log-custom040-report/late-early-log-custom040-report.component'
                            ).then((m) => m.LateEarlyLogCustom040ReportComponent),
                        data: { permission: 'Pages.Reports.Analysis.LateEarlyLogCustom040' },
                    },
                    {
                        path: 'reports/analysis/late-early-log-custom045',
                        loadComponent: () =>
                            import(
                                './admin/reports/analysis/late-early-log-custom045-report/late-early-log-custom045-report.component'
                            ).then((m) => m.LateEarlyLogCustom045ReportComponent),
                        data: { permission: 'Pages.Reports.Analysis.LateEarlyLogCustom045' },
                    },
                    {
                        path: 'reports/analysis/late-early-log-custom053',
                        loadComponent: () =>
                            import(
                                './admin/reports/analysis/late-early-log-custom053-report/late-early-log-custom053-report.component'
                            ).then((m) => m.LateEarlyLogCustom053ReportComponent),
                        data: { permission: 'Pages.Reports.Analysis.LateEarlyLogCustom053' },
                    },
                    {
                        path: 'reports/analysis/monthly-att-with-tolerance-custom019',
                        loadComponent: () =>
                            import(
                                './admin/reports/analysis/monthly-att-with-tolerance-custom019-report/monthly-att-with-tolerance-custom019-report.component'
                            ).then((m) => m.MonthlyAttWithToleranceCustom019ReportComponent),
                        data: { permission: 'Pages.Reports.Analysis.MonthlyAttWithToleranceCustom019' },
                    },
                    {
                        path: 'reports/analysis/monthly-att-with-tolerance',
                        loadComponent: () =>
                            import('./admin/reports/analysis/monthly-att-with-tolerance-report/monthly-att-with-tolerance-report.component').then(
                                (m) => m.MonthlyAttWithToleranceReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.MonthlyAttWithTolerance' },
                    },
                    {
                        path: 'reports/analysis/monthly-time-attendance',
                        loadComponent: () =>
                            import('./admin/reports/analysis/monthly-time-attendance-report/monthly-time-attendance-report.component').then(
                                (m) => m.MonthlyTimeAttendanceReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.MonthlyTimeAttendance' },
                    },
                    {
                        path: 'reports/analysis/time-analysis-by-dept',
                        loadComponent: () =>
                            import('./admin/reports/analysis/time-analysis-by-dept-report/time-analysis-by-dept-report.component').then(
                                (m) => m.TimeAnalysisByDeptReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.TimeAnalysisByDept' },
                    },
                    {
                        path: 'reports/analysis/time-register-approval',
                        loadComponent: () =>
                            import('./admin/reports/analysis/time-register-approval-report/time-register-approval-report.component').then(
                                (m) => m.TimeRegisterApprovalReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.TimeRegisterApproval' },
                    },
                    {
                        path: 'reports/analysis/time-register',
                        loadComponent: () =>
                            import('./admin/reports/analysis/time-register-report/time-register-report.component').then(
                                (m) => m.TimeRegisterReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.TimeRegister' },
                    },
                    {
                        path: 'reports/analysis/time-schedule',
                        loadComponent: () =>
                            import('./admin/reports/analysis/time-schedule-report/time-schedule-report.component').then(
                                (m) => m.TimeScheduleReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.TimeSchedule' },
                    },
                    {
                        path: 'reports/analysis/org-unit-tree',
                        loadComponent: () =>
                            import('./admin/reports/analysis/org-unit-tree-report/org-unit-tree-report.component').then(
                                (m) => m.OrgUnitTreeReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.OrgUnitTree' },
                    },
                    {
                        path: 'reports/analysis/organization-document',
                        loadComponent: () =>
                            import('./admin/reports/analysis/organization-document-report/organization-document-report.component').then(
                                (m) => m.OrganizationDocumentReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.OrganizationDocument' },
                    },
                    {
                        path: 'reports/analysis/employee-requests',
                        loadComponent: () =>
                            import('./admin/reports/analysis/employee-requests-report/employee-requests-report.component').then(
                                (m) => m.EmployeeRequestsReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.EmployeeRequests' },
                    },
                    {
                        path: 'reports/analysis/leave-request-analysis',
                        loadComponent: () =>
                            import('./admin/reports/analysis/leave-request-report/leave-request-report.component').then(
                                (m) => m.LeaveRequestReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.LeaveRequestAnalysis' },
                    },
                    {
                        path: 'reports/analysis/employee-leave-salary',
                        loadComponent: () =>
                            import('./admin/reports/analysis/employee-leave-salary-report/employee-leave-salary-report.component').then(
                                (m) => m.EmployeeLeaveSalaryReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.EmployeeLeaveSalary' },
                    },
                    {
                        path: 'reports/analysis/employee-loan',
                        loadComponent: () =>
                            import('./admin/reports/analysis/employee-loan-report/employee-loan-report.component').then(
                                (m) => m.EmployeeLoanReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.EmployeeLoan' },
                    },
                    {
                        path: 'reports/analysis/employee-non-payroll',
                        loadComponent: () =>
                            import('./admin/reports/analysis/employee-non-payroll-report/employee-non-payroll-report.component').then(
                                (m) => m.EmployeeNonPayrollReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.EmployeeNonPayroll' },
                    },
                    {
                        path: 'reports/analysis/employee-payment',
                        loadComponent: () =>
                            import('./admin/reports/analysis/employee-payment-report/employee-payment-report.component').then(
                                (m) => m.EmployeePaymentReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.EmployeePayment' },
                    },
                    {
                        path: 'reports/analysis/employee-social-security',
                        loadComponent: () =>
                            import(
                                './admin/reports/analysis/employee-social-security-report/employee-social-security-report.component'
                            ).then((m) => m.EmployeeSocialSecurityReportComponent),
                        data: { permission: 'Pages.Reports.Analysis.EmployeeSocialSecurity' },
                    },
                    {
                        path: 'reports/analysis/emp-overtime',
                        loadComponent: () =>
                            import('./admin/reports/analysis/emp-overtime-report/emp-overtime-report.component').then(
                                (m) => m.EmpOvertimeReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.EmpOvertime' },
                    },
                    {
                        path: 'reports/analysis/emp-overtime-by-day',
                        loadComponent: () =>
                            import('./admin/reports/analysis/emp-overtime-by-day-report/emp-overtime-by-day-report.component').then(
                                (m) => m.EmpOvertimeByDayReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.EmpOvertimeByDay' },
                    },
                    {
                        path: 'reports/analysis/monthly-payroll-transaction',
                        loadComponent: () =>
                            import(
                                './admin/reports/analysis/monthly-payroll-transaction-report/monthly-payroll-transaction-report.component'
                            ).then((m) => m.MonthlyPayrollTransactionReportComponent),
                        data: { permission: 'Pages.Reports.Analysis.MonthlyPayrollTransaction' },
                    },
                    {
                        path: 'reports/analysis/employee-doc-movement',
                        loadComponent: () =>
                            import('./admin/reports/analysis/employee-doc-movement-report/employee-doc-movement-report.component').then(
                                (m) => m.EmployeeDocMovementReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.EmployeeDocMovement' },
                    },
                    {
                        path: 'reports/analysis/employee-fnf-payment',
                        loadComponent: () =>
                            import('./admin/reports/analysis/employee-fnf-payment-report/employee-fnf-payment-report.component').then(
                                (m) => m.EmployeeFnFPaymentReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.EmployeeFnFPayment' },
                    },
                    {
                        path: 'reports/analysis/employee-new-joiner',
                        loadComponent: () =>
                            import('./admin/reports/analysis/employee-new-joiner-report/employee-new-joiner-report.component').then(
                                (m) => m.EmployeeNewJoinerReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.EmployeeNewJoiner' },
                    },
                    {
                        path: 'reports/analysis/employee-on-hold',
                        loadComponent: () =>
                            import('./admin/reports/analysis/employee-on-hold-report/employee-on-hold-report.component').then(
                                (m) => m.EmployeeOnHoldReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.EmployeeOnHold' },
                    },
                    {
                        path: 'reports/analysis/employee-passport',
                        loadComponent: () =>
                            import('./admin/reports/analysis/employee-passport-report/employee-passport-report.component').then(
                                (m) => m.EmployeePassportReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.EmployeePassport' },
                    },
                    {
                        path: 'reports/analysis/employee-probation',
                        loadComponent: () =>
                            import('./admin/reports/analysis/employee-probation-report/employee-probation-report.component').then(
                                (m) => m.EmployeeProbationReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.EmployeeProbation' },
                    },
                    {
                        path: 'reports/analysis/employee-residency',
                        loadComponent: () =>
                            import('./admin/reports/analysis/employee-residency-report/employee-residency-report.component').then(
                                (m) => m.EmployeeResidencyReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.EmployeeResidency' },
                    },
                    {
                        path: 'reports/analysis/employee-separation',
                        loadComponent: () =>
                            import('./admin/reports/analysis/employee-separation-report/employee-separation-report.component').then(
                                (m) => m.EmployeeSeparationReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.EmployeeSeparation' },
                    },
                    {
                        path: 'reports/analysis/employee-training',
                        loadComponent: () =>
                            import('./admin/reports/analysis/employee-training-report/employee-training-report.component').then(
                                (m) => m.EmployeeTrainingReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.EmployeeTraining' },
                    },
                    {
                        path: 'reports/analysis/training-course',
                        loadComponent: () =>
                            import('./admin/reports/analysis/training-course-report/training-course-report.component').then(
                                (m) => m.TrainingCourseReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.TrainingCourse' },
                    },
                    {
                        path: 'reports/analysis/training-schedule',
                        loadComponent: () =>
                            import('./admin/reports/analysis/training-schedule-report/training-schedule-report.component').then(
                                (m) => m.TrainingScheduleReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.TrainingSchedule' },
                    },
                    {
                        path: 'reports/analysis/employee-survey',
                        loadComponent: () =>
                            import('./admin/reports/analysis/employee-survey-report/employee-survey-report.component').then(
                                (m) => m.EmployeeSurveyReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.EmployeeSurvey' },
                    },
                    {
                        path: 'reports/analysis/survey-status',
                        loadComponent: () =>
                            import('./admin/reports/analysis/survey-status-report/survey-status-report.component').then(
                                (m) => m.SurveyStatusReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.SurveyStatus' },
                    },
                    {
                        path: 'reports/analysis/audit-report',
                        loadComponent: () =>
                            import('./admin/reports/analysis/audit-report/audit-report.component').then(
                                (m) => m.AuditReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.AuditReport' },
                    },
                    {
                        path: 'reports/analysis/execution-log-report',
                        loadComponent: () =>
                            import('./admin/reports/analysis/execution-log-report/execution-log-report.component').then(
                                (m) => m.ExecutionLogReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.ExecutionLogReport' },
                    },
                    {
                        path: 'reports/analysis/sponsor',
                        loadComponent: () =>
                            import('./admin/reports/analysis/sponsor-report/sponsor-report.component').then(
                                (m) => m.SponsorReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.Sponsor' },
                    },
                    {
                        path: 'reports/analysis/sponsor-job-title-quota',
                        loadComponent: () =>
                            import('./admin/reports/analysis/sponsor-job-title-quota-report/sponsor-job-title-quota-report.component').then(
                                (m) => m.SponsorJobTitleQuotaReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.SponsorJobTitleQuota' },
                    },
                    {
                        path: 'reports/analysis/pa-employee',
                        loadComponent: () =>
                            import('./admin/reports/analysis/pa-employee-report/pa-employee-report.component').then(
                                (m) => m.PAEmployeeReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.PAEmployee' },
                    },
                    {
                        path: 'reports/analysis/pa-employee-scorecard',
                        loadComponent: () =>
                            import('./admin/reports/analysis/pa-employee-scorecard-report/pa-employee-scorecard-report.component').then(
                                (m) => m.PAEmployeeScorecardReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.PAEmployeeScorecard' },
                    },
                    {
                        path: 'reports/analysis/pa-summary',
                        loadComponent: () =>
                            import('./admin/reports/analysis/pa-summary-report/pa-summary-report.component').then(
                                (m) => m.PASummaryReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.PASummary' },
                    },
                    {
                        path: 'reports/analysis/performance-appraisal',
                        loadComponent: () =>
                            import('./admin/reports/analysis/performance-appraisal-report/performance-appraisal-report.component').then(
                                (m) => m.PerformanceAppraisalReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.PerformanceAppraisal' },
                    },
                    {
                        path: 'reports/analysis/performance-appraisal-reviewer-summary',
                        loadComponent: () =>
                            import('./admin/reports/analysis/performance-appraisal-reviewer-summary-report/performance-appraisal-reviewer-summary-report.component').then(
                                (m) => m.PerformanceAppraisalReviewerSummaryReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.PerformanceAppraisalReviewerSummary' },
                    },
                    {
                        path: 'reports/analysis/performance-appraisal-manager-evaluation',
                        loadComponent: () =>
                            import('./admin/reports/analysis/performance-appraisal-manager-evaluation-report/performance-appraisal-manager-evaluation-report.component').then(
                                (m) => m.PerformanceAppraisalManagerEvaluationReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.PerformanceAppraisalManagerEvaluation' },
                    },
                    {
                        path: 'reports/analysis/employee-travel',
                        loadComponent: () =>
                            import('./admin/reports/analysis/employee-travel-report/employee-travel-report.component').then(
                                (m) => m.EmployeeTravelReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.EmployeeTravel' },
                    },
                    {
                        path: 'reports/analysis/asset',
                        loadComponent: () =>
                            import('./admin/reports/analysis/asset-report/asset-report.component').then(
                                (m) => m.AssetReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.Asset' },
                    },
                    {
                        path: 'reports/analysis/air-ticket-quota-balance',
                        loadComponent: () =>
                            import(
                                './admin/reports/analysis/air-ticket-quota-balance-report/air-ticket-quota-balance-report.component'
                            ).then((m) => m.AirTicketQuotaBalanceReportComponent),
                        data: { permission: 'Pages.Reports.Analysis.AirTicketQuotaBalance' },
                    },
                    {
                        path: 'reports/analysis/annual-leave-sheet',
                        loadComponent: () =>
                            import('./admin/reports/analysis/annual-leave-sheet-report/annual-leave-sheet-report.component').then(
                                (m) => m.AnnualLeaveSheetReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.AnnualLeaveSheet' },
                    },
                    {
                        path: 'reports/analysis/end-of-service',
                        loadComponent: () =>
                            import('./admin/reports/analysis/end-of-service-report/end-of-service-report.component').then(
                                (m) => m.EndOfServiceReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.EndOfService' },
                    },
                    {
                        path: 'reports/analysis/indemnity-provision',
                        loadComponent: () =>
                            import(
                                './admin/reports/analysis/indemnity-provision-report/indemnity-provision-report.component'
                            ).then((m) => m.IndemnityProvisionReportComponent),
                        data: { permission: 'Pages.Reports.Analysis.IndemnityProvision' },
                    },
                    {
                        path: 'reports/analysis/indemnity-provision-as-on-date',
                        loadComponent: () =>
                            import(
                                './admin/reports/analysis/indemnity-provision-as-on-date-report/indemnity-provision-as-on-date-report.component'
                            ).then((m) => m.IndemnityProvisionAsOnDateReportComponent),
                        data: { permission: 'Pages.Reports.Analysis.IndemnityProvisionAsOnDate' },
                    },
                    {
                        path: 'reports/analysis/leave-provision',
                        loadComponent: () =>
                            import('./admin/reports/analysis/leave-provision-report/leave-provision-report.component').then(
                                (m) => m.LeaveProvisionReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.LeaveProvision' },
                    },
                    {
                        path: 'reports/analysis/leave-quota-balance',
                        loadComponent: () =>
                            import(
                                './admin/reports/analysis/leave-quota-balance-report/leave-quota-balance-report.component'
                            ).then((m) => m.LeaveQuotaBalanceReportComponent),
                        data: { permission: 'Pages.Reports.Analysis.LeaveQuotaBalance' },
                    },
                    {
                        path: 'reports/analysis/provision-change',
                        loadComponent: () =>
                            import('./admin/reports/analysis/provision-change-report/provision-change-report.component').then(
                                (m) => m.ProvisionChangeReportComponent
                            ),
                        data: { permission: 'Pages.Reports.Analysis.ProvisionChange' },
                    },
                    {
                        path: 'reports/analysis/quota-provision-as-on-date',
                        loadComponent: () =>
                            import(
                                './admin/reports/analysis/quota-provision-as-on-date-report/quota-provision-as-on-date-report.component'
                            ).then((m) => m.QuotaProvisionAsOnDateReportComponent),
                        data: { permission: 'Pages.Reports.Analysis.QuotaProvisionAsOnDate' },
                    },
                    {
                        path: 'reports/analysis/yearly-leave-indemnity-detail-custom016',
                        loadComponent: () =>
                            import(
                                './admin/reports/analysis/yearly-leave-indemnity-detail-custom016-report/yearly-leave-indemnity-detail-custom016-report.component'
                            ).then((m) => m.YearlyLeaveIndemnityDetailCustom016ReportComponent),
                        data: { permission: 'Pages.Reports.Analysis.YearlyLeaveIndemnityDetailCustom016' },
                    },
                    {
                        path: 'reports/analysis/yearly-leave-indemnity-detail-custom023',
                        loadComponent: () =>
                            import(
                                './admin/reports/analysis/yearly-leave-indemnity-detail-custom023-report/yearly-leave-indemnity-detail-custom023-report.component'
                            ).then((m) => m.YearlyLeaveIndemnityDetailCustom023ReportComponent),
                        data: { permission: 'Pages.Reports.Analysis.YearlyLeaveIndemnityDetailCustom023' },
                    },
                    {
                        path: 'employees/:id',
                        loadComponent: () =>
                            import('./admin/personnel-administration/employee-detail/employee-detail.component').then(
                                (m) => m.EmployeeDetailComponent
                            ),
                        data: { permission: 'Pages.PersonnelAdministration.Employees' },
                    },
                    {
                        path: 'employee-basic-pay-details',
                        loadComponent: () =>
                            import('./admin/personnel-administration/employee-basic-pay-details/employee-basic-pay-details.component').then(
                                (m) => m.EmployeeBasicPayDetailsComponent
                            ),
                        data: { permission: 'Pages.PersonnelAdministration.EmployeeBasicPayDetails' },
                    },
                    {
                        path: 'employee-funds',
                        loadComponent: () =>
                            import('./admin/personnel-administration/employee-funds-list/employee-funds-list.component').then(
                                (m) => m.EmployeeFundsListComponent
                            ),
                        data: { permission: 'Pages.PersonnelAdministration.EmployeeFunds' },
                    },
                    {
                        path: 'employee-loans',
                        loadComponent: () =>
                            import('./admin/personnel-administration/employee-loans-list/employee-loans-list.component').then(
                                (m) => m.EmployeeLoansListComponent
                            ),
                        data: { permission: 'Pages.PersonnelAdministration.EmployeeLoans' },
                    },
                    {
                        path: 'employee-recurring-payments',
                        loadComponent: () =>
                            import('./admin/personnel-administration/employee-recurring-payments-list/employee-recurring-payments-list.component').then(
                                (m) => m.EmployeeRecurringPaymentsListComponent
                            ),
                        data: { permission: 'Pages.PersonnelAdministration.EmployeeRecurringPayments' },
                    },
                    {
                        path: 'employee-abs-adjustments',
                        loadComponent: () =>
                            import('./admin/personnel-administration/employee-abs-adjustments-list/employee-abs-adjustments-list.component').then(
                                (m) => m.EmployeeAbsAdjustmentsListComponent
                            ),
                        data: { permission: 'Pages.PersonnelAdministration.EmployeeAbsAdjustments' },
                    },
                    {
                        path: 'employee-assets',
                        loadComponent: () =>
                            import('./admin/personnel-administration/employee-assets-list/employee-assets-list.component').then(
                                (m) => m.EmployeeAssetsListComponent
                            ),
                        data: { permission: 'Pages.PersonnelAdministration.EmployeeAssets' },
                    },
                    {
                        path: 'employee-asset-invoices',
                        loadComponent: () =>
                            import(
                                './admin/personnel-administration/employee-asset-invoices-list/employee-asset-invoices-list.component'
                            ).then((m) => m.EmployeeAssetInvoicesListComponent),
                        data: { permission: 'Pages.PersonnelAdministration.EmployeeAssetInvoices' },
                    },
                    {
                        path: 'employee-time-policies',
                        loadComponent: () =>
                            import('./admin/personnel-administration/employee-time-policies-list/employee-time-policies-list.component').then(
                                (m) => m.EmployeeTimePoliciesListComponent
                            ),
                        data: { permission: 'Pages.TimeManagement.EmployeeTimePolicies' },
                    },
                    {
                        path: 'employee-duty-periods',
                        loadComponent: () =>
                            import('./admin/personnel-administration/employee-duty-periods-list/employee-duty-periods-list.component').then(
                                (m) => m.EmployeeDutyPeriodsListComponent
                            ),
                        data: { permission: 'Pages.TimeManagement.EmployeeDutyPeriods' },
                    },
                    {
                        path: 'employee-substitute-duties',
                        loadComponent: () =>
                            import(
                                './admin/personnel-administration/employee-substitute-duties-list/employee-substitute-duties-list.component'
                            ).then((m) => m.EmployeeSubstituteDutiesListComponent),
                        data: { permission: 'Pages.TimeManagement.EmployeeSubstituteDuties' },
                    },
                    {
                        path: 'employee-educations',
                        loadComponent: () =>
                            import('./admin/personnel-administration/employee-educations-list/employee-educations-list.component').then(
                                (m) => m.EmployeeEducationsListComponent
                            ),
                        data: { permission: 'Pages.PersonnelAdministration.EmployeeEducations' },
                    },
                    {
                        path: 'employee-workflow-roles',
                        loadComponent: () =>
                            import(
                                './admin/personnel-administration/employee-workflow-roles-list/employee-workflow-roles-list.component'
                            ).then((m) => m.EmployeeWorkflowRolesListComponent),
                        data: { permission: 'Pages.Workflow.EmployeeWorkflowRoles' },
                    },
                    {
                        path: 'employee-non-payroll-trans',
                        loadComponent: () =>
                            import(
                                './admin/personnel-administration/employee-non-payroll-trans-list/employee-non-payroll-trans-list.component'
                            ).then((m) => m.EmployeeNonPayrollTransListComponent),
                        data: { permission: 'Pages.PersonnelAdministration.EmployeeNonPayrollTrans' },
                    },
                    {
                        path: 'employee-rejoins',
                        loadComponent: () =>
                            import(
                                './admin/personnel-administration/employee-rejoins-list/employee-rejoins-list.component'
                            ).then((m) => m.EmployeeRejoinsListComponent),
                        data: { permission: 'Pages.PersonnelAdministration.EmployeeRejoins' },
                    },
                    {
                        path: 'employee-separations',
                        loadComponent: () =>
                            import(
                                './admin/personnel-administration/employee-separations-list/employee-separations-list.component'
                            ).then((m) => m.EmployeeSeparationsListComponent),
                        data: { permission: 'Pages.PersonnelAdministration.EmployeeSeparations' },
                    },
                    {
                        path: 'employee-fnf-payments',
                        loadComponent: () =>
                            import(
                                './admin/personnel-administration/employee-fnf-payments-list/employee-fnf-payments-list.component'
                            ).then((m) => m.EmployeeFnFPaymentsListComponent),
                        data: { permission: 'Pages.PersonnelAdministration.EmployeeFnFPayments' },
                    },
                    {
                        path: 'employee-visa-infos',
                        loadComponent: () =>
                            import(
                                './admin/personnel-administration/employee-visa-infos-list/employee-visa-infos-list.component'
                            ).then((m) => m.EmployeeVisaInfosListComponent),
                        data: { permission: 'Pages.PersonnelAdministration.EmployeeVisaInfos' },
                    },
                    {
                        path: 'employee-documents',
                        loadComponent: () =>
                            import(
                                './admin/personnel-administration/employee-documents-list/employee-documents-list.component'
                            ).then((m) => m.EmployeeDocumentsListComponent),
                        data: { permission: 'Pages.PersonnelAdministration.EmployeeDocuments' },
                    },
                    {
                        path: 'employee-banks',
                        loadComponent: () =>
                            import(
                                './admin/personnel-administration/employee-banks-list/employee-banks-list.component'
                            ).then((m) => m.EmployeeBanksListComponent),
                        data: { permission: 'Pages.PersonnelAdministration.EmployeeBanks' },
                    },
                    {
                        path: 'employee-certifications',
                        loadComponent: () =>
                            import(
                                './admin/personnel-administration/employee-certifications-list/employee-certifications-list.component'
                            ).then((m) => m.EmployeeCertificationsListComponent),
                        data: { permission: 'Pages.PersonnelAdministration.EmployeeCertifications' },
                    },
                    {
                        path: 'employee-delegations',
                        loadComponent: () =>
                            import(
                                './admin/personnel-administration/employee-delegations-list/employee-delegations-list.component'
                            ).then((m) => m.EmployeeDelegationsListComponent),
                        data: { permission: 'Pages.PersonnelAdministration.EmployeeDelegations' },
                    },
                    {
                        path: 'employee-dotted-line-managers',
                        loadComponent: () =>
                            import(
                                './admin/personnel-administration/employee-dotted-line-managers-list/employee-dotted-line-managers-list.component'
                            ).then((m) => m.EmployeeDottedLineManagersListComponent),
                        data: { permission: 'Pages.PersonnelAdministration.EmployeeDottedLineManagers' },
                    },
                    {
                        path: 'employee-relationships',
                        loadComponent: () =>
                            import(
                                './admin/personnel-administration/employee-relationships-list/employee-relationships-list.component'
                            ).then((m) => m.EmployeeRelationshipsListComponent),
                        data: { permission: 'Pages.PersonnelAdministration.EmployeeRelationships' },
                    },
                    {
                        path: 'employee-work-experiences',
                        loadComponent: () =>
                            import(
                                './admin/personnel-administration/employee-work-experiences-list/employee-work-experiences-list.component'
                            ).then((m) => m.EmployeeWorkExperiencesListComponent),
                        data: { permission: 'Pages.PersonnelAdministration.EmployeeWorkExperiences' },
                    },
                    {
                        path: 'employee-extd-work-locations',
                        loadComponent: () =>
                            import(
                                './admin/personnel-administration/employee-extd-work-locations-list/employee-extd-work-locations-list.component'
                            ).then((m) => m.EmployeeExtdWorkLocationsListComponent),
                        data: { permission: 'Pages.PersonnelAdministration.EmployeeExtdWorkLocations' },
                    },
                    {
                        path: 'employee-benefit-exceptions',
                        loadComponent: () =>
                            import(
                                './admin/personnel-administration/employee-benefit-exceptions-list/employee-benefit-exceptions-list.component'
                            ).then((m) => m.EmployeeBenefitExceptionsListComponent),
                        data: { permission: 'Pages.PersonnelAdministration.EmployeeBenefitExceptions' },
                    },
                    {
                        path: 'employee-on-holds',
                        loadComponent: () =>
                            import(
                                './admin/personnel-administration/employee-on-holds-list/employee-on-holds-list.component'
                            ).then((m) => m.EmployeeOnHoldsListComponent),
                        data: { permission: 'Pages.PersonnelAdministration.EmployeeOnHolds' },
                    },
                    {
                        path: 'employee-attendances',
                        loadComponent: () =>
                            import(
                                './admin/personnel-administration/employee-attendances-list/employee-attendances-list.component'
                            ).then((m) => m.EmployeeAttendancesListComponent),
                        data: { permission: 'Pages.PersonnelAdministration.EmployeeAttendances' },
                    },
                    {
                        path: 'employee-attendance-quotas',
                        loadComponent: () =>
                            import(
                                './admin/personnel-administration/employee-attendance-quotas-list/employee-attendance-quotas-list.component'
                            ).then((m) => m.EmployeeAttendanceQuotasListComponent),
                        data: { permission: 'Pages.PersonnelAdministration.EmployeeAttendanceQuotas' },
                    },
                    {
                        path: 'employee-absence-quotas',
                        loadComponent: () =>
                            import('./admin/personnel-administration/employee-absence-quotas-list/employee-absence-quotas-list.component').then(
                                (m) => m.EmployeeAbsenceQuotasListComponent
                            ),
                        data: { permission: 'Pages.PersonnelAdministration.EmployeeAbsenceQuotas' },
                    },
                    {
                        path: 'employee-social-securities',
                        loadComponent: () =>
                            import('./admin/personnel-administration/employee-social-securities-list/employee-social-securities-list.component').then(
                                (m) => m.EmployeeSocialSecuritiesListComponent
                            ),
                        data: { permission: 'Pages.PersonnelAdministration.EmployeeSocialSecurities' },
                    },
                    {
                        path: 'employee-social-security-claims',
                        loadComponent: () =>
                            import('./admin/personnel-administration/employee-social-security-claims-list/employee-social-security-claims-list.component').then(
                                (m) => m.EmployeeSocialSecurityClaimsListComponent
                            ),
                        data: { permission: 'Pages.PersonnelAdministration.EmployeeSocialSecurityClaims' },
                    },
                    {
                        path: 'employee-payments',
                        loadComponent: () =>
                            import('./admin/personnel-administration/employee-payments-list/employee-payments-list.component').then(
                                (m) => m.EmployeePaymentsListComponent
                            ),
                        data: { permission: 'Pages.PersonnelAdministration.EmployeePayments' },
                    },
                    {
                        path: 'employee-overtimes',
                        loadComponent: () =>
                            import('./admin/personnel-administration/employee-overtimes-list/employee-overtimes-list.component').then(
                                (m) => m.EmployeeOvertimesListComponent
                            ),
                        data: { permission: 'Pages.PersonnelAdministration.EmployeeOvertimes' },
                    },
                    {
                        path: 'employee-remunerations',
                        loadComponent: () =>
                            import('./admin/personnel-administration/employee-remunerations-list/employee-remunerations-list.component').then(
                                (m) => m.EmployeeRemunerationsListComponent
                            ),
                        data: { permission: 'Pages.PersonnelAdministration.EmployeeRemunerations' },
                    },
                    {
                        // Every employee's violations; also on each employee's Employee Violation tab.
                        path: 'employee-disciplinaries',
                        loadComponent: () =>
                            import('./admin/personnel-administration/employee-disciplinaries-list/employee-disciplinaries-list.component').then(
                                (m) => m.EmployeeDisciplinariesListComponent
                            ),
                        data: { permission: 'Pages.PersonnelAdministration.EmployeeDisciplinaries' },
                    },
                    {
                        path: 'employee-tickets',
                        loadComponent: () =>
                            import('./admin/personnel-administration/employee-tickets-list/employee-tickets-list.component').then(
                                (m) => m.EmployeeTicketsListComponent
                            ),
                        data: { permission: 'Pages.PersonnelAdministration.EmployeeTickets' },
                    },
                    {
                        path: 'employee-tkt-adjustments',
                        loadComponent: () =>
                            import('./admin/personnel-administration/employee-tkt-adjustments-list/employee-tkt-adjustments-list.component').then(
                                (m) => m.EmployeeTktAdjustmentsListComponent
                            ),
                        data: { permission: 'Pages.PersonnelAdministration.EmployeeTktAdjustments' },
                    },
                    {
                        path: 'employee-absences',
                        loadComponent: () =>
                            import('./admin/personnel-administration/employee-absences-list/employee-absences-list.component').then(
                                (m) => m.EmployeeAbsencesListComponent
                            ),
                        data: { permission: 'Pages.PersonnelAdministration.EmployeeAbsences' },
                    },
                    {
                        path: 'employee-loan-exemptions',
                        loadComponent: () =>
                            import('./admin/personnel-administration/employee-loan-exemptions/employee-loan-exemptions.component').then(
                                (m) => m.EmployeeLoanExemptionsComponent
                            ),
                        data: { permission: 'Pages.PersonnelAdministration.EmployeeLoanExemptions' },
                    },
                    {
                        path: 'employee-loan-recoveries',
                        loadComponent: () =>
                            import('./admin/personnel-administration/employee-loan-recoveries/employee-loan-recoveries.component').then(
                                (m) => m.EmployeeLoanRecoveriesComponent
                            ),
                        data: { permission: 'Pages.PersonnelAdministration.EmployeeLoanRecoveries' },
                    },
                    {
                        path: 'employee-letter-requests',
                        loadComponent: () =>
                            import(
                                './admin/personnel-administration/employee-letter-requests/employee-letter-requests.component'
                            ).then((m) => m.EmployeeLetterRequestsComponent),
                        data: { permission: 'Pages.PersonnelAdministration.EmployeeLetterRequests' },
                    },
                    {
                        path: 'leave-plans',
                        loadComponent: () =>
                            import('./admin/personnel-administration/leave-plans/leave-plans.component').then(
                                (m) => m.LeavePlansComponent
                            ),
                        data: { permission: 'Pages.PersonnelAdministration.LeavePlans' },
                    },
                    {
                        path: 'leave-planner',
                        loadComponent: () =>
                            import('./admin/personnel-administration/leave-planner/leave-planner.component').then(
                                (m) => m.LeavePlannerComponent
                            ),
                        data: { permission: 'Pages.PersonnelAdministration.LeavePlanner' },
                    },
                    {
                        path: 'overtime-batches',
                        loadComponent: () =>
                            import('./admin/personnel-administration/overtime-batches/overtime-batches.component').then(
                                (m) => m.OvertimeBatchesComponent
                            ),
                        data: { permission: 'Pages.PersonnelAdministration.OvertimeBatches' },
                    },
                    {
                        path: 'loan-installments',
                        loadComponent: () =>
                            import('./admin/personnel-administration/loan-installments/loan-installments.component').then(
                                (m) => m.LoanInstallmentsComponent
                            ),
                        data: { permission: 'Pages.PersonnelAdministration.LoanInstallments' },
                    },
                    {
                        path: 'employee-fund-details',
                        loadComponent: () =>
                            import('./admin/personnel-administration/employee-fund-details/employee-fund-details.component').then(
                                (m) => m.EmployeeFundDetailsComponent
                            ),
                        data: { permission: 'Pages.PersonnelAdministration.EmployeeFundDetails' },
                    },
                    {
                        path: 'employee-fund-exemptions',
                        loadComponent: () =>
                            import('./admin/personnel-administration/employee-fund-exemptions/employee-fund-exemptions.component').then(
                                (m) => m.EmployeeFundExemptionsComponent
                            ),
                        data: { permission: 'Pages.PersonnelAdministration.EmployeeFundExemptions' },
                    },
                    {
                        path: 'employee-dependants',
                        loadComponent: () =>
                            import('./admin/personnel-administration/employee-dependants-list/employee-dependants-list.component').then(
                                (m) => m.EmployeeDependantsListComponent
                            ),
                        data: { permission: 'Pages.PersonnelAdministration.EmployeeDependants' },
                    },
                    {
                        path: 'employee-dependant-exceptions',
                        loadComponent: () =>
                            import('./admin/personnel-administration/employee-dependant-exceptions/employee-dependant-exceptions.component').then(
                                (m) => m.EmployeeDependantExceptionsComponent
                            ),
                        data: { permission: 'Pages.PersonnelAdministration.EmployeeDependantExceptions' },
                    },
                    simpleLookupRoute(
                        'insurance-plans',
                        'InsurancePlans',
                        'InsurancePlans',
                        InsurancePlansServiceProxy,
                        'BenefitsManagement'
                    ),
                    simpleLookupRoute(
                        'insurance-providers',
                        'InsuranceProviders',
                        'InsuranceProviders',
                        InsuranceProvidersServiceProxy,
                        'BenefitsManagement'
                    ),
                    {
                        path: 'employee-insurance-details',
                        loadComponent: () =>
                            import('./admin/benefits-management/employee-insurance-details/employee-insurance-details.component').then(
                                (m) => m.EmployeeInsuranceDetailsComponent
                            ),
                        data: { permission: 'Pages.BenefitsManagement.EmployeeInsuranceDetails' },
                    },
                    {
                        path: 'employee-health-reimburses',
                        loadComponent: () =>
                            import(
                                './admin/benefits-management/employee-health-reimburses-list/employee-health-reimburses-list.component'
                            ).then((m) => m.EmployeeHealthReimbursesListComponent),
                        data: { permission: 'Pages.PersonnelAdministration.EmployeeHealthReimburses' },
                    },
                    {
                        path: 'company-insurance-details',
                        loadComponent: () =>
                            import('./admin/benefits-management/company-insurance-details/company-insurance-details.component').then(
                                (m) => m.CompanyInsuranceDetailsComponent
                            ),
                        data: { permission: 'Pages.BenefitsManagement.CompanyInsuranceDetails' },
                    },
                    simpleLookupRoute(
                        'business-types',
                        'BusinessTypes',
                        'BusinessTypes',
                        BusinessTypesServiceProxy,
                        'GovtRelationsManagement'
                    ),
                    simpleLookupRoute(
                        'govt-job-categories',
                        'GovtJobCategories',
                        'GovtJobCategories',
                        GovtJobCategoriesServiceProxy,
                        'GovtRelationsManagement'
                    ),
                    {
                        path: 'govt-job-titles',
                        loadComponent: () =>
                            import('./admin/govt-relations-management/govt-job-titles/govt-job-titles.component').then(
                                (m) => m.GovtJobTitlesComponent
                            ),
                        data: { permission: 'Pages.GovtRelationsManagement.GovtJobTitles' },
                    },
                    {
                        path: 'signatories',
                        loadComponent: () =>
                            import('./admin/govt-relations-management/signatories/signatories.component').then(
                                (m) => m.SignatoriesComponent
                            ),
                        data: { permission: 'Pages.GovtRelationsManagement.Signatories' },
                    },
                    {
                        path: 'organization-documents',
                        loadComponent: () =>
                            import('./admin/govt-relations-management/organization-documents/organization-documents.component').then(
                                (m) => m.OrganizationDocumentsComponent
                            ),
                        data: { permission: 'Pages.GovtRelationsManagement.OrganizationDocuments' },
                    },
                    {
                        path: 'org-policies',
                        loadComponent: () =>
                            import('./admin/govt-relations-management/org-policies/org-policies.component').then(
                                (m) => m.OrgPoliciesComponent
                            ),
                        data: { permission: 'Pages.GovtRelationsManagement.OrgPolicies' },
                    },
                    {
                        path: 'sponsors',
                        loadComponent: () =>
                            import('./admin/govt-relations-management/sponsors/sponsors.component').then(
                                (m) => m.SponsorsComponent
                            ),
                        data: { permission: 'Pages.GovtRelationsManagement.Sponsors' },
                    },
                    {
                        path: 'sponsors/:id',
                        loadComponent: () =>
                            import('./admin/govt-relations-management/sponsor-detail/sponsor-detail.component').then(
                                (m) => m.SponsorDetailComponent
                            ),
                        data: { permission: 'Pages.GovtRelationsManagement.Sponsors' },
                    },
                    {
                        path: 'applicants',
                        loadComponent: () =>
                            import('./admin/recruitment/applicants/applicants.component').then(
                                (m) => m.ApplicantsComponent
                            ),
                        data: { permission: 'Pages.Recruitment.Applicants' },
                    },
                    {
                        path: 'applicants/:id',
                        loadComponent: () =>
                            import('./admin/recruitment/applicant-detail/applicant-detail.component').then(
                                (m) => m.ApplicantDetailComponent
                            ),
                        data: { permission: 'Pages.Recruitment.Applicants' },
                    },
                    {
                        path: 'vacancies',
                        loadComponent: () =>
                            import('./admin/recruitment/vacancies/vacancies.component').then(
                                (m) => m.VacanciesComponent
                            ),
                        data: { permission: 'Pages.Recruitment.Vacancies' },
                    },
                    {
                        path: 'application-statuses',
                        loadComponent: () =>
                            import('./admin/recruitment/application-statuses/application-statuses.component').then(
                                (m) => m.ApplicationStatusesComponent
                            ),
                        data: { permission: 'Pages.Recruitment.ApplicationStatuses' },
                    },
                    {
                        path: 'application-statuses/:id',
                        loadComponent: () =>
                            import('./admin/recruitment/application-statuses/application-status-detail/application-status-detail.component').then(
                                (m) => m.ApplicationStatusDetailComponent
                            ),
                        data: { permission: 'Pages.Recruitment.ApplicationStatuses' },
                    },
                    {
                        path: 'interview-details',
                        loadComponent: () =>
                            import('./admin/recruitment/interview-details/interview-details.component').then(
                                (m) => m.InterviewDetailsComponent
                            ),
                        data: { permission: 'Pages.Recruitment.InterviewDetails' },
                    },
                    {
                        path: 'onb-groups',
                        loadComponent: () =>
                            import('./admin/recruitment/onb-groups/onb-groups.component').then(
                                (m) => m.OnbGroupsComponent
                            ),
                        data: { permission: 'Pages.Recruitment.OnbGroups' },
                    },
                    {
                        path: 'onb-group-details',
                        loadComponent: () =>
                            import('./admin/recruitment/onb-group-details/onb-group-details.component').then(
                                (m) => m.OnbGroupDetailsComponent
                            ),
                        data: { permission: 'Pages.Recruitment.OnbGroupDetails' },
                    },
                    {
                        path: 'onb-tasks',
                        loadComponent: () =>
                            import('./admin/recruitment/onb-tasks/onb-tasks.component').then(
                                (m) => m.OnbTasksComponent
                            ),
                        data: { permission: 'Pages.Recruitment.OnbTasks' },
                    },
                    {
                        path: 'onb-templates',
                        loadComponent: () =>
                            import('./admin/recruitment/onb-templates/onb-templates.component').then(
                                (m) => m.OnbTemplatesComponent
                            ),
                        data: { permission: 'Pages.Recruitment.OnbTemplates' },
                    },
                    {
                        path: 'onb-template-details',
                        loadComponent: () =>
                            import('./admin/recruitment/onb-template-details/onb-template-details.component').then(
                                (m) => m.OnbTemplateDetailsComponent
                            ),
                        data: { permission: 'Pages.Recruitment.OnbTemplateDetails' },
                    },
                    {
                        path: 'onb-applicant-tasks',
                        loadComponent: () =>
                            import('./admin/recruitment/onb-applicant-tasks/onb-applicant-tasks.component').then(
                                (m) => m.OnbApplicantTasksComponent
                            ),
                        data: { permission: 'Pages.Recruitment.OnbApplicantTasks' },
                    },
                    {
                        path: 'onb-app-task-comments',
                        loadComponent: () =>
                            import('./admin/recruitment/onb-app-task-comments/onb-app-task-comments.component').then(
                                (m) => m.OnbAppTaskCommentsComponent
                            ),
                        data: { permission: 'Pages.Recruitment.OnbAppTaskComments' },
                    },
                    {
                        path: 'onb-video-links',
                        loadComponent: () =>
                            import('./admin/recruitment/onb-video-links/onb-video-links.component').then(
                                (m) => m.OnbVideoLinksComponent
                            ),
                        data: { permission: 'Pages.Recruitment.OnbVideoLinks' },
                    },
                    {
                        path: 'locations',
                        loadComponent: () =>
                            import('./admin/accommodation-management/locations/locations.component').then(
                                (m) => m.LocationsComponent
                            ),
                        data: { permission: 'Pages.AccommodationManagement.Locations' },
                    },
                    {
                        path: 'buildings',
                        loadComponent: () =>
                            import('./admin/accommodation-management/buildings/buildings.component').then(
                                (m) => m.BuildingsComponent
                            ),
                        data: { permission: 'Pages.AccommodationManagement.Buildings' },
                    },
                    {
                        path: 'building-contracts',
                        loadComponent: () =>
                            import('./admin/accommodation-management/building-contracts/building-contracts.component').then(
                                (m) => m.BuildingContractsComponent
                            ),
                        data: { permission: 'Pages.AccommodationManagement.BuildingContracts' },
                    },
                    {
                        path: 'floors',
                        loadComponent: () =>
                            import('./admin/accommodation-management/floors/floors.component').then(
                                (m) => m.FloorsComponent
                            ),
                        data: { permission: 'Pages.AccommodationManagement.Floors' },
                    },
                    {
                        path: 'flats',
                        loadComponent: () =>
                            import('./admin/accommodation-management/flats/flats.component').then(
                                (m) => m.FlatsComponent
                            ),
                        data: { permission: 'Pages.AccommodationManagement.Flats' },
                    },
                    {
                        path: 'rooms',
                        loadComponent: () =>
                            import('./admin/accommodation-management/rooms/rooms.component').then(
                                (m) => m.RoomsComponent
                            ),
                        data: { permission: 'Pages.AccommodationManagement.Rooms' },
                    },
                    {
                        path: 'beds',
                        loadComponent: () =>
                            import('./admin/accommodation-management/beds/beds.component').then((m) => m.BedsComponent),
                        data: { permission: 'Pages.AccommodationManagement.Beds' },
                    },
                    {
                        path: 'accommodation-types',
                        loadComponent: () =>
                            import('./admin/accommodation-management/accommodation-types/accommodation-types.component').then(
                                (m) => m.AccommodationTypesComponent
                            ),
                        data: { permission: 'Pages.AccommodationManagement.AccommodationTypes' },
                    },
                    {
                        path: 'accommodation-service-types',
                        loadComponent: () =>
                            import('./admin/accommodation-management/accommodation-service-types/accommodation-service-types.component').then(
                                (m) => m.AccommodationServiceTypesComponent
                            ),
                        data: { permission: 'Pages.AccommodationManagement.AccommodationServiceTypes' },
                    },
                    {
                        path: 'employee-accommodations',
                        loadComponent: () =>
                            import('./admin/accommodation-management/employee-accommodations/employee-accommodations.component').then(
                                (m) => m.EmployeeAccommodationsComponent
                            ),
                        data: { permission: 'Pages.AccommodationManagement.EmployeeAccommodations' },
                    },
                    {
                        path: 'accommodation-services',
                        loadComponent: () =>
                            import('./admin/accommodation-management/accommodation-services/accommodation-services.component').then(
                                (m) => m.AccommodationServicesComponent
                            ),
                        data: { permission: 'Pages.AccommodationManagement.AccommodationServices' },
                    },
                    {
                        path: 'surveys',
                        loadComponent: () =>
                            import('./admin/survey-management/surveys/surveys.component').then(
                                (m) => m.SurveysComponent
                            ),
                        data: { permission: 'Pages.SurveyManagement.Surveys' },
                    },
                    {
                        path: 'survey-details',
                        loadComponent: () =>
                            import('./admin/survey-management/survey-details/survey-details.component').then(
                                (m) => m.SurveyDetailsComponent
                            ),
                        data: { permission: 'Pages.SurveyManagement.SurveyDetails' },
                    },
                    {
                        path: 'employee-surveys',
                        loadComponent: () =>
                            import('./admin/survey-management/employee-surveys/employee-surveys.component').then(
                                (m) => m.EmployeeSurveysComponent
                            ),
                        data: { permission: 'Pages.SurveyManagement.EmployeeSurveys' },
                    },
                    {
                        path: 'take-survey',
                        loadComponent: () =>
                            import('./admin/survey-management/take-survey/take-survey.component').then(
                                (m) => m.TakeSurveyComponent
                            ),
                        data: { permission: 'Pages.SurveyManagement.EmployeeSurveys' },
                    },
                    {
                        path: 'employee-survey-details',
                        loadComponent: () =>
                            import('./admin/survey-management/employee-survey-details/employee-survey-details.component').then(
                                (m) => m.EmployeeSurveyDetailsComponent
                            ),
                        data: { permission: 'Pages.SurveyManagement.EmployeeSurveyDetails' },
                    },
                    simpleLookupRoute(
                        'project-types',
                        'ProjectTypes',
                        'ProjectTypes',
                        ProjectTypesServiceProxy,
                        'ProjectManagement'
                    ),
                    {
                        path: 'projects',
                        loadComponent: () =>
                            import('./admin/project-management/projects/projects.component').then(
                                (m) => m.ProjectsComponent
                            ),
                        data: { permission: 'Pages.ProjectManagement.Projects' },
                    },
                    {
                        path: 'project-wagetypes',
                        loadComponent: () =>
                            import('./admin/project-management/project-wage-types/project-wage-types.component').then(
                                (m) => m.ProjectWageTypesComponent
                            ),
                        data: { permission: 'Pages.ProjectManagement.ProjectWageTypes' },
                    },
                    {
                        path: 'employee-projects',
                        loadComponent: () =>
                            import('./admin/project-management/employee-projects/employee-projects.component').then(
                                (m) => m.EmployeeProjectsComponent
                            ),
                        data: { permission: 'Pages.ProjectManagement.EmployeeProjects' },
                    },
                    {
                        path: 'employee-project-details',
                        loadComponent: () =>
                            import('./admin/project-management/employee-project-details/employee-project-details.component').then(
                                (m) => m.EmployeeProjectDetailsComponent
                            ),
                        data: { permission: 'Pages.ProjectManagement.EmployeeProjectDetails' },
                    },
                    {
                        path: 'project-registers',
                        loadComponent: () =>
                            import('./admin/project-management/project-registers/project-registers.component').then(
                                (m) => m.ProjectRegistersComponent
                            ),
                        data: { permission: 'Pages.ProjectManagement.ProjectRegisters' },
                    },
                    {
                        path: 'project-register-details',
                        loadComponent: () =>
                            import('./admin/project-management/project-register-details/project-register-details.component').then(
                                (m) => m.ProjectRegisterDetailsComponent
                            ),
                        data: { permission: 'Pages.ProjectManagement.ProjectRegisterDetails' },
                    },
                    {
                        path: 'project-logs',
                        loadComponent: () =>
                            import('./admin/project-management/project-logs/project-logs.component').then(
                                (m) => m.ProjectLogsComponent
                            ),
                        data: { permission: 'Pages.ProjectManagement.ProjectLogs' },
                    },
                    {
                        path: 'project-cost-engine',
                        loadComponent: () =>
                            import('./admin/project-management/project-cost-engine/project-cost-engine.component').then(
                                (m) => m.ProjectCostEngineComponent
                            ),
                        data: { permission: 'Pages.ProjectManagement.ProjectCostEngine' },
                    },
                    withNameArFromNameEn(
                        simpleLookupRoute(
                            'expense-types',
                            'ExpenseTypes',
                            'ExpenseTypes',
                            ExpenseTypesServiceProxy,
                            'TravelManagement'
                        )
                    ),
                    withNameArFromNameEn(
                        simpleLookupRoute('hotels', 'Hotels', 'Hotels', HotelsServiceProxy, 'TravelManagement')
                    ),
                    withNameArFromNameEn(
                        simpleLookupRoute(
                            'travel-airlines',
                            'TravelAirlines',
                            'TravelAirlines',
                            TravelAirlinesServiceProxy,
                            'TravelManagement'
                        )
                    ),
                    withNameArFromNameEn(
                        simpleLookupRoute(
                            'travel-cancel-reasons',
                            'TravelCancelReasons',
                            'TravelCancelReasons',
                            TravelCancelReasonsServiceProxy,
                            'TravelManagement'
                        )
                    ),
                    withNameArFromNameEn(
                        simpleLookupRoute(
                            'travel-destinations',
                            'TravelDestinations',
                            'TravelDestinations',
                            TravelDestinationsServiceProxy,
                            'TravelManagement'
                        )
                    ),
                    {
                        path: 'travel-types',
                        loadComponent: () =>
                            import('./admin/travel-management/travel-types/travel-types.component').then(
                                (m) => m.TravelTypesComponent
                            ),
                        data: { permission: 'Pages.TravelManagement.TravelTypes' },
                    },
                    {
                        path: 'travel-per-diems',
                        loadComponent: () =>
                            import('./admin/travel-management/travel-per-diems/travel-per-diems.component').then(
                                (m) => m.TravelPerDiemsComponent
                            ),
                        data: { permission: 'Pages.TravelManagement.TravelPerDiems' },
                    },
                    {
                        path: 'travels',
                        loadComponent: () =>
                            import('./admin/travel-management/travels/travels.component').then(
                                (m) => m.TravelsComponent
                            ),
                        data: { permission: 'Pages.TravelManagement.Travels' },
                    },
                    {
                        path: 'travel-details',
                        loadComponent: () =>
                            import('./admin/travel-management/travel-details/travel-details.component').then(
                                (m) => m.TravelDetailsComponent
                            ),
                        data: { permission: 'Pages.TravelManagement.TravelDetails' },
                    },
                    {
                        path: 'travel-detail-costs',
                        loadComponent: () =>
                            import('./admin/travel-management/travel-detail-costs/travel-detail-costs.component').then(
                                (m) => m.TravelDetailCostsComponent
                            ),
                        data: { permission: 'Pages.TravelManagement.TravelDetailCosts' },
                    },
                    {
                        path: 'travel-feedbacks',
                        loadComponent: () =>
                            import('./admin/travel-management/travel-feedbacks/travel-feedbacks.component').then(
                                (m) => m.TravelFeedbacksComponent
                            ),
                        data: { permission: 'Pages.TravelManagement.TravelFeedbacks' },
                    },
                    {
                        path: 'travel-cancellation-requests',
                        loadComponent: () =>
                            import(
                                './admin/travel-management/travel-cancellation-requests/travel-cancellation-requests.component'
                            ).then((m) => m.TravelCancellationRequestsComponent),
                        data: { permission: 'Pages.TravelManagement.TravelCancellationRequests' },
                    },
                    {
                        path: 'business-rules',
                        loadComponent: () =>
                            import('./admin/business-rules/business-rules.component').then(
                                (m) => m.BusinessRulesComponent
                            ),
                        data: { permission: 'Pages.BusinessRules' },
                    },
                    {
                        path: 'go-live-workflow-setup',
                        loadComponent: () =>
                            import('./admin/workflow/workflow-setup/workflow-setup.component').then(
                                (m) => m.WorkflowSetupComponent
                            ),
                        data: { permission: 'Pages.Workflow.Setup' },
                    },
                    {
                        path: 'workflow-transaction-types',
                        loadComponent: () =>
                            import(
                                './admin/workflow/workflow-transaction-types/workflow-transaction-types.component'
                            ).then((m) => m.WorkflowTransactionTypesComponent),
                        data: { permission: 'Pages.Workflow.WorkflowTransactionTypes' },
                    },
                    {
                        path: 'workflow-roles',
                        loadComponent: () =>
                            import('./admin/workflow/workflow-roles/workflow-roles.component').then(
                                (m) => m.WorkflowRolesComponent
                            ),
                        data: { permission: 'Pages.Workflow.WorkflowRoles' },
                    },
                    {
                        path: 'workflow-groups',
                        loadComponent: () =>
                            import('./admin/workflow/workflow-groups/workflow-groups.component').then(
                                (m) => m.WorkflowGroupsComponent
                            ),
                        data: { permission: 'Pages.Workflow.WorkflowGroups' },
                    },
                    {
                        path: 'workflow-groups/:id',
                        loadComponent: () =>
                            import('./admin/workflow/workflow-group-detail/workflow-group-detail.component').then(
                                (m) => m.WorkflowGroupDetailComponent
                            ),
                        data: { permission: 'Pages.Workflow.WorkflowGroups' },
                    },
                    {
                        path: 'request-masters',
                        loadComponent: () =>
                            import('./admin/workflow/request-masters/request-masters.component').then(
                                (m) => m.RequestMastersComponent
                            ),
                        data: { permission: 'Pages.Workflow.RequestMasters' },
                    },
                    {
                        path: 'request-masters/:id',
                        loadComponent: () =>
                            import(
                                './admin/workflow/request-master-detail/request-master-detail.component'
                            ).then((m) => m.RequestMasterDetailComponent),
                        data: { permission: 'Pages.Workflow.RequestMasters' },
                    },
                    {
                        path: 'request-detail-parallels',
                        loadComponent: () =>
                            import('./admin/workflow/request-detail-parallels/request-detail-parallels.component').then(
                                (m) => m.RequestDetailParallelsComponent
                            ),
                        data: { permission: 'Pages.Workflow.RequestDetailParallels' },
                    },
                    {
                        path: 'workflow-requests',
                        loadComponent: () =>
                            import('./admin/workflow/workflow-requests/workflow-requests.component').then(
                                (m) => m.WorkflowRequestsComponent
                            ),
                        data: { permission: 'Pages.Workflow.WorkflowRequests' },
                    },
                    {
                        path: 'request-logs',
                        loadComponent: () =>
                            import('./admin/workflow/request-logs/request-logs.component').then(
                                (m) => m.RequestLogsComponent
                            ),
                        data: { permission: 'Pages.Workflow.RequestLogs' },
                    },
                    {
                        path: 'work-flow-approvers',
                        loadComponent: () =>
                            import('./admin/workflow/work-flow-approvers/work-flow-approvers.component').then(
                                (m) => m.WorkFlowApproversComponent
                            ),
                        data: { permission: 'Pages.Workflow.WorkFlowApprovers' },
                    },
                    {
                        path: 'workflow-remarks',
                        loadComponent: () =>
                            import('./admin/workflow/workflow-remarks/workflow-remarks.component').then(
                                (m) => m.WorkflowRemarksComponent
                            ),
                        data: { permission: 'Pages.Workflow.WorkflowRemarks' },
                    },
                    {
                        path: 'wf-read-logs',
                        loadComponent: () =>
                            import('./admin/workflow/wf-read-logs/wf-read-logs.component').then(
                                (m) => m.WFReadLogsComponent
                            ),
                        data: { permission: 'Pages.Workflow.WFReadLogs' },
                    },
                    {
                        path: 'form-types',
                        loadComponent: () =>
                            import('./admin/performance-management/form-types/form-types.component').then(
                                (m) => m.FormTypesComponent
                            ),
                        data: { permission: 'Pages.PerformanceManagement.FormTypes' },
                    },
                    {
                        path: 'kpi-categories',
                        loadComponent: () =>
                            import('./admin/performance-management/kpi-categories/kpi-categories.component').then(
                                (m) => m.KpiCategoriesComponent
                            ),
                        data: { permission: 'Pages.PerformanceManagement.KpiCategories' },
                    },
                    {
                        path: 'kpi-infos',
                        loadComponent: () =>
                            import('./admin/performance-management/kpi-infos/kpi-infos.component').then(
                                (m) => m.KpiInfosComponent
                            ),
                        data: { permission: 'Pages.PerformanceManagement.KpiInfos' },
                    },
                    {
                        path: 'pa-ratings',
                        loadComponent: () =>
                            import('./admin/performance-management/pa-ratings/pa-ratings.component').then(
                                (m) => m.PARatingsComponent
                            ),
                        data: { permission: 'Pages.PerformanceManagement.PARatings' },
                    },
                    {
                        path: 'pa-cycles',
                        loadComponent: () =>
                            import('./admin/performance-management/pa-cycles/pa-cycles.component').then(
                                (m) => m.PACyclesComponent
                            ),
                        data: { permission: 'Pages.PerformanceManagement.PACycles' },
                    },
                    {
                        path: 'pa-periods',
                        loadComponent: () =>
                            import('./admin/performance-management/pa-periods/pa-periods.component').then(
                                (m) => m.PAPeriodsComponent
                            ),
                        data: { permission: 'Pages.PerformanceManagement.PAPeriods' },
                    },
                    {
                        path: 'pa-timelines',
                        loadComponent: () =>
                            import('./admin/performance-management/pa-timelines/pa-timelines.component').then(
                                (m) => m.PATimelinesComponent
                            ),
                        data: { permission: 'Pages.PerformanceManagement.PATimelines' },
                    },
                    {
                        path: 'pa-timeline-exceptions',
                        loadComponent: () =>
                            import('./admin/performance-management/pa-timeline-exceptions/pa-timeline-exceptions.component').then(
                                (m) => m.PATimelineExceptionsComponent
                            ),
                        data: { permission: 'Pages.PerformanceManagement.PATimelineExceptions' },
                    },
                    {
                        path: 'pa-peer-nominees',
                        loadComponent: () =>
                            import('./admin/performance-management/pa-peer-nominees/pa-peer-nominees.component').then(
                                (m) => m.PAPeerNomineesComponent
                            ),
                        data: { permission: 'Pages.PerformanceManagement.PAPeerNominees' },
                    },
                    {
                        path: 'kpi-by-job-titles',
                        loadComponent: () =>
                            import('./admin/performance-management/kpi-by-job-titles/kpi-by-job-titles.component').then(
                                (m) => m.KpiByJobTitlesComponent
                            ),
                        data: { permission: 'Pages.PerformanceManagement.KpiByJobTitles' },
                    },
                    {
                        path: 'kpi-by-job-title-details',
                        loadComponent: () =>
                            import('./admin/performance-management/kpi-by-job-title-details/kpi-by-job-title-details.component').then(
                                (m) => m.KpiByJobTitleDetailsComponent
                            ),
                        data: { permission: 'Pages.PerformanceManagement.KpiByJobTitles' },
                    },
                    {
                        path: 'kpi-by-org-units',
                        loadComponent: () =>
                            import('./admin/performance-management/kpi-by-org-units/kpi-by-org-units.component').then(
                                (m) => m.KpiByOrgUnitsComponent
                            ),
                        data: { permission: 'Pages.PerformanceManagement.KpiByOrgUnits' },
                    },
                    {
                        path: 'kpi-by-org-unit-details',
                        loadComponent: () =>
                            import('./admin/performance-management/kpi-by-org-unit-details/kpi-by-org-unit-details.component').then(
                                (m) => m.KpiByOrgUnitDetailsComponent
                            ),
                        data: { permission: 'Pages.PerformanceManagement.KpiByOrgUnits' },
                    },
                    {
                        path: 'pa-forms',
                        loadComponent: () =>
                            import('./admin/performance-management/pa-forms/pa-forms.component').then(
                                (m) => m.PAFormsComponent
                            ),
                        data: { permission: 'Pages.PerformanceManagement.PAForms' },
                    },
                    {
                        path: 'performance-appraisal-dashboard',
                        loadComponent: () =>
                            import('./admin/performance-management/performance-appraisal-dashboard/performance-appraisal-dashboard.component').then(
                                (m) => m.PerformanceAppraisalDashboardComponent
                            ),
                        data: { permission: 'Pages.PerformanceManagement.PAForms' },
                    },
                    {
                        path: 'leave-dashboard',
                        loadComponent: () =>
                            import('./admin/dashboards/leave-dashboard/leave-dashboard.component').then(
                                (m) => m.LeaveDashboardComponent
                            ),
                        data: { permission: 'Pages.Dashboards.Leave' },
                    },
                    {
                        path: 'workforce-dashboard',
                        loadComponent: () =>
                            import('./admin/dashboards/workforce-dashboard/workforce-dashboard.component').then(
                                (m) => m.WorkforceDashboardComponent
                            ),
                        data: { permission: 'Pages.Dashboards.Workforce' },
                    },
                    {
                        path: 'attendance-dashboard',
                        loadComponent: () =>
                            import('./admin/dashboards/attendance-dashboard/attendance-dashboard.component').then(
                                (m) => m.AttendanceDashboardComponent
                            ),
                        data: { permission: 'Pages.Dashboards.Attendance' },
                    },
                    {
                        path: 'overtime-dashboard',
                        loadComponent: () =>
                            import('./admin/dashboards/overtime-dashboard/overtime-dashboard.component').then(
                                (m) => m.OvertimeDashboardComponent
                            ),
                        data: { permission: 'Pages.Dashboards.Overtime' },
                    },
                    {
                        path: 'payroll-dashboard',
                        loadComponent: () =>
                            import('./admin/dashboards/payroll-dashboard/payroll-dashboard.component').then(
                                (m) => m.PayrollDashboardComponent
                            ),
                        data: { permission: 'Pages.Dashboards.Payroll' },
                    },
                    {
                        path: 'workflow-dashboard',
                        loadComponent: () =>
                            import('./admin/dashboards/workflow-dashboard/workflow-dashboard.component').then(
                                (m) => m.WorkflowDashboardComponent
                            ),
                        data: { permission: 'Pages.Dashboards.Workflow' },
                    },
                    {
                        path: 'copy-workflow-setup',
                        loadComponent: () =>
                            import('./admin/administration/copy-workflow-setup/copy-workflow-setup.component').then(
                                (m) => m.CopyWorkflowSetupComponent
                            ),
                        data: { permission: 'Pages.Administration.Tools.CopyWorkflowSetup' },
                    },
                    {
                        path: 'payroll-admin-tools',
                        loadComponent: () =>
                            import('./admin/administration/payroll-admin-tools/payroll-admin-tools.component').then(
                                (m) => m.PayrollAdminToolsComponent
                            ),
                        data: { permission: 'Pages.Administration.Tools' },
                    },
                    {
                        path: 'system-admin-tools',
                        loadComponent: () =>
                            import('./admin/administration/system-admin-tools/system-admin-tools.component').then(
                                (m) => m.SystemAdminToolsComponent
                            ),
                        data: { permission: 'Pages.Administration.Tools' },
                    },
                    {
                        path: 'transfer-approvals',
                        loadComponent: () =>
                            import('./admin/administration/transfer-approvals/transfer-approvals.component').then(
                                (m) => m.TransferApprovalsComponent
                            ),
                        data: { permission: 'Pages.Administration.Tools.TransferApprovals' },
                    },
                    {
                        path: 'user-credential-reset',
                        loadComponent: () =>
                            import('./admin/administration/user-credential-reset/user-credential-reset.component').then(
                                (m) => m.UserCredentialResetComponent
                            ),
                        data: { permission: 'Pages.Administration.Tools.ResetUserCredentials' },
                    },
                    {
                        path: 'licence-assignment',
                        loadComponent: () =>
                            import('./admin/administration/licence-assignment/licence-assignment.component').then(
                                (m) => m.LicenceAssignmentComponent
                            ),
                        data: { permission: 'Pages.Administration.Tools.LicenceAssignment' },
                    },
                    {
                        path: 'tenant-version-check',
                        loadComponent: () =>
                            import('./admin/administration/tenant-version-check/tenant-version-check.component').then(
                                (m) => m.TenantVersionCheckComponent
                            ),
                        data: { permission: 'Pages.Administration.TenantVersionCheck' },
                    },
                    {
                        path: 'pa-forms/:id',
                        loadComponent: () =>
                            import('./admin/performance-management/pa-form-detail/pa-form-detail.component').then(
                                (m) => m.PAFormDetailComponent
                            ),
                        data: { permission: 'Pages.PerformanceManagement.PAForms' },
                    },
                    {
                        path: 'pa-employees',
                        loadComponent: () =>
                            import('./admin/performance-management/pa-employees/pa-employees.component').then(
                                (m) => m.PAEmployeesComponent
                            ),
                        data: { permission: 'Pages.PerformanceManagement.PAEmployees' },
                    },
                    {
                        path: 'appraisal-step-settings',
                        loadComponent: () =>
                            import('./admin/performance-management/appraisal-step-settings/appraisal-step-settings.component').then(
                                (m) => m.AppraisalStepSettingsComponent
                            ),
                        data: { permission: 'Pages.PerformanceManagement.AppraisalStepSettings' },
                    },
                    {
                        path: 'pa-employees/:id',
                        loadComponent: () =>
                            import('./admin/performance-management/pa-employee-detail/pa-employee-detail.component').then(
                                (m) => m.PAEmployeeDetailComponent
                            ),
                        data: { permission: 'Pages.PerformanceManagement.PAEmployees' },
                    },
                    {
                        path: 'competency-types',
                        loadComponent: () =>
                            import('./admin/competency-development/competency-types/competency-types.component').then(
                                (m) => m.CompetencyTypesComponent
                            ),
                        data: { permission: 'Pages.CompetencyDevelopment.CompetencyTypes' },
                    },
                    {
                        path: 'competencies',
                        loadComponent: () =>
                            import('./admin/competency-development/competencies/competencies.component').then(
                                (m) => m.CompetenciesComponent
                            ),
                        data: { permission: 'Pages.CompetencyDevelopment.Competencies' },
                    },
                    {
                        path: 'competency-by-job-titles',
                        loadComponent: () =>
                            import('./admin/competency-development/competency-by-job-titles/competency-by-job-titles.component').then(
                                (m) => m.CompetencyByJobTitlesComponent
                            ),
                        data: { permission: 'Pages.CompetencyDevelopment.CompetencyByJobTitles' },
                    },
                    {
                        path: 'competency-by-job-title-details',
                        loadComponent: () =>
                            import('./admin/competency-development/competency-by-job-title-details/competency-by-job-title-details.component').then(
                                (m) => m.CompetencyByJobTitleDetailsComponent
                            ),
                        data: { permission: 'Pages.CompetencyDevelopment.CompetencyByJobTitles' },
                    },
                    {
                        path: 'cd-periods',
                        loadComponent: () =>
                            import('./admin/competency-development/cd-periods/cd-periods.component').then(
                                (m) => m.CDPeriodsComponent
                            ),
                        data: { permission: 'Pages.CompetencyDevelopment.CDPeriods' },
                    },
                    {
                        path: 'cd-ratings',
                        loadComponent: () =>
                            import('./admin/competency-development/cd-ratings/cd-ratings.component').then(
                                (m) => m.CDRatingsComponent
                            ),
                        data: { permission: 'Pages.CompetencyDevelopment.CDRatings' },
                    },
                    {
                        path: 'cd-forms',
                        loadComponent: () =>
                            import('./admin/competency-development/cd-forms/cd-forms.component').then(
                                (m) => m.CDFormsComponent
                            ),
                        data: { permission: 'Pages.CompetencyDevelopment.CDForms' },
                    },
                    {
                        path: 'cd-forms/:id',
                        loadComponent: () =>
                            import('./admin/competency-development/cd-form-detail/cd-form-detail.component').then(
                                (m) => m.CDFormDetailComponent
                            ),
                        data: { permission: 'Pages.CompetencyDevelopment.CDForms' },
                    },
                    {
                        path: 'domain-types',
                        loadComponent: () =>
                            import('./admin/report-management/domain-types/domain-types.component').then(
                                (m) => m.DomainTypesComponent
                            ),
                        data: { permission: 'Pages.ReportManagement.DomainTypes' },
                    },
                    {
                        path: 'report-types',
                        loadComponent: () =>
                            import('./admin/report-management/report-types/report-types.component').then(
                                (m) => m.ReportTypesComponent
                            ),
                        data: { permission: 'Pages.ReportManagement.ReportTypes' },
                    },
                    {
                        path: 'print-reports',
                        loadComponent: () =>
                            import('./admin/report-management/print-reports/print-reports.component').then(
                                (m) => m.PrintReportsComponent
                            ),
                        data: { permission: 'Pages.ReportManagement.PrintReports' },
                    },
                    {
                        path: 'print-report-permissions',
                        loadComponent: () =>
                            import('./admin/report-management/print-report-permissions/print-report-permissions.component').then(
                                (m) => m.PrintReportPermissionsComponent
                            ),
                        data: { permission: 'Pages.ReportManagement.PrintReportPermissions' },
                    },
                    {
                        path: 'print-report-permission-details',
                        loadComponent: () =>
                            import('./admin/report-management/print-report-permission-details/print-report-permission-details.component').then(
                                (m) => m.PrintReportPermissionDetailsComponent
                            ),
                        data: { permission: 'Pages.ReportManagement.PrintReportPermissionDetails' },
                    },
                    {
                        path: 'report-masters',
                        loadComponent: () =>
                            import('./admin/report-management/report-masters/report-masters.component').then(
                                (m) => m.ReportMastersComponent
                            ),
                        data: { permission: 'Pages.ReportManagement.ReportMasters' },
                    },
                    {
                        path: 'report-details',
                        loadComponent: () =>
                            import('./admin/report-management/report-details/report-details.component').then(
                                (m) => m.ReportDetailsComponent
                            ),
                        data: { permission: 'Pages.ReportManagement.ReportDetails' },
                    },
                    {
                        path: 'report-settings',
                        loadComponent: () =>
                            import('./admin/report-management/report-settings/report-settings.component').then(
                                (m) => m.ReportSettingsComponent
                            ),
                        data: { permission: 'Pages.ReportManagement.ReportSettings' },
                    },
                    {
                        path: 'report-setting-details',
                        loadComponent: () =>
                            import('./admin/report-management/report-setting-details/report-setting-details.component').then(
                                (m) => m.ReportSettingDetailsComponent
                            ),
                        data: { permission: 'Pages.ReportManagement.ReportSettingDetails' },
                    },
                    {
                        path: 'report-infos',
                        loadComponent: () =>
                            import('./admin/report-management/report-infos/report-infos.component').then(
                                (m) => m.ReportInfosComponent
                            ),
                        data: { permission: 'Pages.ReportManagement.ReportInfos' },
                    },
                    {
                        path: 'report-info-details',
                        loadComponent: () =>
                            import('./admin/report-management/report-info-details/report-info-details.component').then(
                                (m) => m.ReportInfoDetailsComponent
                            ),
                        data: { permission: 'Pages.ReportManagement.ReportInfoDetails' },
                    },
                    {
                        path: 'organization-units',
                        loadComponent: () =>
                            import('./admin/organization-units/organization-units.component').then(
                                (m) => m.OrganizationUnitsComponent
                            ),
                        data: { permission: 'Pages.Administration.OrganizationUnits' },
                    },
                    {
                        path: 'subscription-management',
                        loadComponent: () =>
                            import('./admin/subscription-management/subscription-management.component').then(
                                (m) => m.SubscriptionManagementComponent
                            ),
                        data: { permission: 'Pages.Administration.Tenant.SubscriptionManagement' },
                    },
                    {
                        path: 'invoice/:paymentId',
                        loadComponent: () =>
                            import('./admin/subscription-management/invoice/invoice.component').then(
                                (m) => m.InvoiceComponent
                            ),
                        data: { permission: 'Pages.Administration.Tenant.SubscriptionManagement' },
                    },
                    {
                        path: 'tenantSettings',
                        loadComponent: () =>
                            import('./admin/settings/tenant-settings.component').then((m) => m.TenantSettingsComponent),
                        data: { permission: 'Pages.Administration.Tenant.Settings' },
                    },
                    {
                        path: 'hostDashboard',
                        loadComponent: () =>
                            import('./admin/dashboard/host-dashboard.component').then((m) => m.HostDashboardComponent),
                        data: { permission: 'Pages.Administration.Host.Dashboard' },
                    },
                    {
                        // Go-Live Payroll Setup -- built backwards from Run payroll.
                        path: 'go-live-payroll-setup',
                        loadComponent: () =>
                            import('./admin/go-live-setup/go-live-setup.component').then((m) => m.GoLiveSetupComponent),
                        data: { permission: 'Pages.GoLiveSetup' },
                    },
                    {
                        path: 'screen-codes',
                        loadComponent: () =>
                            import('./admin/navigation/screen-codes/screen-codes.component').then(
                                (m) => m.ScreenCodesComponent
                            ),
                        data: { permission: 'Pages.Administration.Navigation.ManageScreenCodes' },
                    },
                    {
                        path: 'quick-links',
                        loadComponent: () =>
                            import('./admin/navigation/quick-links-admin/quick-links-admin.component').then(
                                (m) => m.QuickLinksAdminComponent
                            ),
                        data: { permission: 'Pages.Administration.Navigation.ManageQuickLinks' },
                    },
                    {
                        path: 'api-dictionary',
                        loadComponent: () =>
                            import('./admin/api-dictionary/api-dictionary.component').then(
                                (m) => m.ApiDictionaryComponent
                            ),
                        data: { permission: 'Pages.Administration.ApiDictionary' },
                    },
                    {
                        path: 'background-jobs',
                        loadComponent: () =>
                            import('./admin/background-jobs/background-jobs.component').then(
                                (m) => m.BackgroundJobsComponent
                            ),
                        data: { permission: 'Pages.Administration.BackgroundJobs' },
                    },
                    {
                        path: 'ui-customization',
                        loadComponent: () =>
                            import('./admin/ui-customization/ui-customization.component').then(
                                (m) => m.UiCustomizationComponent
                            ),
                        data: {},
                    },
                    {
                        path: 'integrations',
                        loadComponent: () =>
                            import('./admin/integrations/integration-center.component').then(
                                (m) => m.IntegrationCenterComponent
                            ),
                        data: {},
                    },
                    {
                        path: 'webhook-subscriptions',
                        loadComponent: () =>
                            import('./admin/webhook-subscription/webhook-subscription.component').then(
                                (m) => m.WebhookSubscriptionComponent
                            ),
                        data: { permission: 'Pages.Administration.WebhookSubscription' },
                    },
                    {
                        path: 'webhook-subscriptions-detail',
                        loadComponent: () =>
                            import('./admin/webhook-subscription/webhook-subscription-detail.component').then(
                                (m) => m.WebhookSubscriptionDetailComponent
                            ),
                        data: { permission: 'Pages.Administration.WebhookSubscription.Detail' },
                    },
                    {
                        path: 'webhook-event-detail',
                        loadComponent: () =>
                            import('./admin/webhook-subscription/webhook-event-detail.component').then(
                                (m) => m.WebhookEventDetailComponent
                            ),
                        data: { permission: 'Pages.Administration.WebhookSubscription.Detail' },
                    },
                    {
                        path: 'dynamic-property',
                        loadComponent: () =>
                            import('./admin/dynamic-properties/dynamic-property.component').then(
                                (m) => m.DynamicPropertyComponent
                            ),
                        data: { permission: 'Pages.Administration.DynamicEntityProperties' },
                    },
                    {
                        path: 'dynamic-entity-property/:entityFullName',
                        loadComponent: () =>
                            import('./admin/dynamic-properties/dynamic-entity-properties/dynamic-entity-property-list.component').then(
                                (m) => m.DynamicEntityPropertyListComponent
                            ),
                        data: { permission: 'Pages.Administration.DynamicEntityProperties' },
                    },
                    {
                        path: 'dynamic-entity-property-value/manage-all/:entityFullName/:rowId',
                        loadComponent: () =>
                            import('./admin/dynamic-properties/dynamic-entity-properties/value/dynamic-entity-property-value.component').then(
                                (m) => m.DynamicEntityPropertyValueComponent
                            ),
                        data: { permission: 'Pages.Administration.DynamicEntityProperties' },
                    },
                    {
                        path: 'login-attempts',
                        loadComponent: () =>
                            import('./admin/login-attempts/login-attempts.component').then(
                                (m) => m.LoginAttemptsComponent
                            ),
                        data: {},
                    },
                    {
                        path: 'mass-notifications',
                        loadComponent: () =>
                            import('./admin/mass-notifications/mass-notifications.component').then(
                                (m) => m.MassNotificationsComponent
                            ),
                        data: { permission: 'Pages.Administration.MassNotification' },
                    },
                    {
                        path: 'manpower-planning-periods',
                        loadComponent: () =>
                            import('./admin/manpower-planning-management/manpower-planning-periods/manpower-planning-periods.component').then(
                                (m) => m.ManpowerPlanningPeriodsComponent
                            ),
                        data: { permission: 'Pages.ManpowerPlanningManagement.ManpowerPlanningPeriods' },
                    },
                    {
                        path: 'positions',
                        loadComponent: () =>
                            import('./admin/manpower-planning-management/positions/positions.component').then(
                                (m) => m.PositionsComponent
                            ),
                        data: { permission: 'Pages.ManpowerPlanningManagement.Positions' },
                    },
                    {
                        path: 'position-relationships',
                        loadComponent: () =>
                            import('./admin/manpower-planning-management/position-relationships/position-relationships.component').then(
                                (m) => m.PositionRelationshipsComponent
                            ),
                        data: { permission: 'Pages.ManpowerPlanningManagement.PositionRelationships' },
                    },
                    {
                        path: 'manpower-plannings',
                        loadComponent: () =>
                            import('./admin/manpower-planning-management/manpower-plannings/manpower-plannings.component').then(
                                (m) => m.ManpowerPlanningsComponent
                            ),
                        data: { permission: 'Pages.ManpowerPlanningManagement.ManpowerPlannings' },
                    },
                    {
                        path: 'manpower-plannings/:id/details',
                        loadComponent: () =>
                            import('./admin/manpower-planning-management/manpower-planning-detail/manpower-planning-detail.component').then(
                                (m) => m.ManpowerPlanningDetailComponent
                            ),
                        data: { permission: 'Pages.ManpowerPlanningManagement.ManpowerPlanningDetails' },
                    },
                    {
                        path: 'training-courses',
                        loadComponent: () =>
                            import('./admin/training-management/training-courses/training-courses.component').then(
                                (m) => m.TrainingCoursesComponent
                            ),
                        data: { permission: 'Pages.TrainingManagement.TrainingCourses' },
                    },
                    {
                        path: 'training-schedules',
                        loadComponent: () =>
                            import('./admin/training-management/training-schedules/training-schedules.component').then(
                                (m) => m.TrainingSchedulesComponent
                            ),
                        data: { permission: 'Pages.TrainingManagement.TrainingSchedules' },
                    },
                    {
                        path: 'employee-trainings',
                        loadComponent: () =>
                            import('./admin/training-management/employee-trainings/employee-trainings.component').then(
                                (m) => m.EmployeeTrainingsComponent
                            ),
                        data: { permission: 'Pages.TrainingManagement.EmployeeTrainings' },
                    },
                    {
                        path: 'training-attendances',
                        loadComponent: () =>
                            import('./admin/training-management/training-attendances/training-attendances.component').then(
                                (m) => m.TrainingAttendancesComponent
                            ),
                        data: { permission: 'Pages.TrainingManagement.TrainingAttendances' },
                    },
                    {
                        path: 'manage-appraisal-settings',
                        loadComponent: () =>
                            import('./admin/system-settings/manage-appraisal-settings/manage-appraisal-settings.component').then(
                                (m) => m.ManageAppraisalSettingsComponent
                            ),
                        data: { permission: 'Pages.SystemSettings.AppraisalSettings' },
                    },
                    {
                        path: 'manage-document-settings',
                        loadComponent: () =>
                            import('./admin/system-settings/manage-document-settings/manage-document-settings.component').then(
                                (m) => m.ManageDocumentSettingsComponent
                            ),
                        data: { permission: 'Pages.SystemSettings.DocumentSettings' },
                    },
                    {
                        path: 'manage-fi-posting-settings',
                        loadComponent: () =>
                            import('./admin/system-settings/manage-fi-posting-settings/manage-fi-posting-settings.component').then(
                                (m) => m.ManageFIPostingSettingsComponent
                            ),
                        data: { permission: 'Pages.SystemSettings.FIPostingSettings' },
                    },
                    {
                        path: 'manage-general-settings',
                        loadComponent: () =>
                            import('./admin/system-settings/manage-general-settings/manage-general-settings.component').then(
                                (m) => m.ManageGeneralSettingsComponent
                            ),
                        data: { permission: 'Pages.SystemSettings.GeneralSettings' },
                    },
                    {
                        path: 'manage-notification-settings',
                        loadComponent: () =>
                            import('./admin/system-settings/manage-notification-settings/manage-notification-settings.component').then(
                                (m) => m.ManageNotificationSettingsComponent
                            ),
                        data: { permission: 'Pages.SystemSettings.NotificationSettings' },
                    },
                    {
                        path: 'manage-org-settings',
                        loadComponent: () =>
                            import('./admin/system-settings/manage-org-settings/manage-org-settings.component').then(
                                (m) => m.ManageOrgSettingsComponent
                            ),
                        data: { permission: 'Pages.SystemSettings.OrgSettings' },
                    },
                    {
                        path: 'manage-payroll-settings',
                        loadComponent: () =>
                            import('./admin/system-settings/manage-payroll-settings/manage-payroll-settings.component').then(
                                (m) => m.ManagePayrollSettingsComponent
                            ),
                        data: { permission: 'Pages.SystemSettings.PayrollSettings' },
                    },
                    {
                        path: 'manage-personnel-settings',
                        loadComponent: () =>
                            import('./admin/system-settings/manage-personnel-settings/manage-personnel-settings.component').then(
                                (m) => m.ManagePersonnelSettingsComponent
                            ),
                        data: { permission: 'Pages.SystemSettings.PersonnelSettings' },
                    },
                    {
                        path: 'manage-project-costing-settings',
                        loadComponent: () =>
                            import('./admin/system-settings/manage-project-costing-settings/manage-project-costing-settings.component').then(
                                (m) => m.ManageProjectCostingSettingsComponent
                            ),
                        data: { permission: 'Pages.SystemSettings.ProjectCostingSettings' },
                    },
                    {
                        path: 'manage-report-settings',
                        loadComponent: () =>
                            import('./admin/system-settings/manage-report-settings/manage-report-settings.component').then(
                                (m) => m.ManageReportSettingsComponent
                            ),
                        data: { permission: 'Pages.SystemSettings.ReportSettings' },
                    },
                    {
                        path: 'manage-security-settings',
                        loadComponent: () =>
                            import('./admin/system-settings/manage-security-settings/manage-security-settings.component').then(
                                (m) => m.ManageSecuritySettingsComponent
                            ),
                        data: { permission: 'Pages.SystemSettings.SecuritySettings' },
                    },
                    {
                        path: 'manage-self-service-settings',
                        loadComponent: () =>
                            import('./admin/system-settings/manage-self-service-settings/manage-self-service-settings.component').then(
                                (m) => m.ManageSelfServiceSettingsComponent
                            ),
                        data: { permission: 'Pages.SystemSettings.SelfServiceSettings' },
                    },
                    {
                        path: 'manage-time-settings',
                        loadComponent: () =>
                            import('./admin/system-settings/manage-time-settings/manage-time-settings.component').then(
                                (m) => m.ManageTimeSettingsComponent
                            ),
                        data: { permission: 'Pages.SystemSettings.TimeSettings' },
                    },
                    {
                        path: 'manage-workflow-settings',
                        loadComponent: () =>
                            import('./admin/system-settings/manage-workflow-settings/manage-workflow-settings.component').then(
                                (m) => m.ManageWorkflowSettingsComponent
                            ),
                        data: { permission: 'Pages.SystemSettings.WorkflowSettings' },
                    },
                    {
                        path: 'payroll-drivers',
                        loadComponent: () =>
                            import('./admin/system-settings/payroll-drivers/payroll-drivers.component').then(
                                (m) => m.PayrollDriversComponent
                            ),
                        data: { permission: 'Pages.SystemSettings.PayrollDrivers' },
                    },
                    {
                        path: 'sys-user-org-unit-datas',
                        loadComponent: () =>
                            import('./admin/system-security/sys-user-org-unit-datas/sys-user-org-unit-datas.component').then(
                                (m) => m.SysUserOrgUnitDatasComponent
                            ),
                        data: { permission: 'Pages.SystemSecurity.SysUserOrgUnitData' },
                    },
                    {
                        path: 'email-templates',
                        loadComponent: () =>
                            import('./admin/system-security/email-templates/email-templates.component').then(
                                (m) => m.EmailTemplatesComponent
                            ),
                        data: { permission: 'Pages.SystemSecurity.EmailTemplates' },
                    },
                    {
                        path: 'email-tokens',
                        loadComponent: () =>
                            import('./admin/system-security/email-tokens/email-tokens.component').then(
                                (m) => m.EmailTokensComponent
                            ),
                        data: { permission: 'Pages.SystemSecurity.EmailTokens' },
                    },
                    {
                        path: 'payslip-configs',
                        loadComponent: () =>
                            import('./admin/system-security/payslip-configs/payslip-configs.component').then(
                                (m) => m.PayslipConfigsComponent
                            ),
                        data: { permission: 'Pages.SystemSecurity.PayslipConfigs' },
                    },
                    {
                        path: 'notification-masters',
                        loadComponent: () =>
                            import('./admin/system-security/notification-masters/notification-masters.component').then(
                                (m) => m.NotificationMastersComponent
                            ),
                        data: { permission: 'Pages.SystemSecurity.NotificationMasters' },
                    },
                    {
                        path: 'system-notifications',
                        loadComponent: () =>
                            import('./admin/system-security/system-notifications/system-notifications.component').then(
                                (m) => m.SystemNotificationsComponent
                            ),
                        data: { permission: 'Pages.SystemSecurity.SystemNotifications' },
                    },
                    {
                        path: 'sys-objects',
                        loadComponent: () =>
                            import('./admin/system-security/sys-objects/sys-objects.component').then(
                                (m) => m.SysObjectsComponent
                            ),
                        data: { permission: 'Pages.SystemSecurity.SysObjects' },
                    },
                    {
                        path: 'retro-reason-logs',
                        loadComponent: () =>
                            import('./admin/system-security/retro-reason-logs/retro-reason-logs.component').then(
                                (m) => m.RetroReasonLogsComponent
                            ),
                        data: { permission: 'Pages.SystemSecurity.RetroReasonLogs' },
                    },
                    {
                        path: 'punch-notification-logs',
                        loadComponent: () =>
                            import('./admin/system-security/punch-notification-logs/punch-notification-logs.component').then(
                                (m) => m.PunchNotificationLogsComponent
                            ),
                        data: { permission: 'Pages.SystemSecurity.PunchNotificationLogs' },
                    },
                    {
                        path: 'bulk-upload-logs',
                        loadComponent: () =>
                            import('./admin/system-security/bulk-upload-logs/bulk-upload-logs.component').then(
                                (m) => m.BulkUploadLogsComponent
                            ),
                        data: { permission: 'Pages.SystemSecurity.BulkUploadLogs' },
                    },
                    {
                        path: 'execution-logs',
                        loadComponent: () =>
                            import('./admin/system-security/execution-logs/execution-logs.component').then(
                                (m) => m.ExecutionLogsComponent
                            ),
                        data: { permission: 'Pages.SystemSecurity.ExecutionLogs' },
                    },
                    {
                        path: 'email-notification-logs',
                        loadComponent: () =>
                            import('./admin/system-security/email-notification-logs/email-notification-logs.component').then(
                                (m) => m.EmailNotificationLogsComponent
                            ),
                        data: { permission: 'Pages.SystemSecurity.EmailNotificationLogs' },
                    },
                    {
                        path: 'sys-tenant-configs',
                        loadComponent: () =>
                            import('./admin/system-security/sys-tenant-configs/sys-tenant-configs.component').then(
                                (m) => m.SysTenantConfigsComponent
                            ),
                        data: { permission: 'Pages.SystemSecurity.SysTenantConfigs' },
                    },
                    simpleLookupRoute(
                        'job-families',
                        'JobFamilies',
                        'JobFamilies',
                        JobFamiliesServiceProxy,
                        'JobProfileManagement'
                    ),
                    simpleLookupRoute(
                        'job-functions',
                        'JobFunctions',
                        'JobFunctions',
                        JobFunctionsServiceProxy,
                        'JobProfileManagement'
                    ),
                    simpleLookupRoute(
                        'job-responsibilities',
                        'JobResponsibilities',
                        'JobResponsibilities',
                        JobResponsibilitiesServiceProxy,
                        'JobProfileManagement'
                    ),
                    simpleLookupRoute(
                        'education-certificates',
                        'EducationCertificates',
                        'EducationCertificates',
                        EducationCertificatesServiceProxy,
                        'JobProfileManagement'
                    ),
                    simpleLookupRoute(
                        'education-degrees',
                        'EducationDegrees',
                        'EducationDegrees',
                        EducationDegreesServiceProxy,
                        'JobProfileManagement'
                    ),
                    simpleLookupRoute(
                        'interview-questions',
                        'InterviewQuestions',
                        'InterviewQuestions',
                        InterviewQuestionsServiceProxy,
                        'JobProfileManagement'
                    ),
                    simpleLookupRoute('skills', 'Skills', 'Skills', SkillsServiceProxy, 'JobProfileManagement'),
                    {
                        path: 'job-descriptions',
                        loadComponent: () =>
                            import('./admin/job-profile-management/job-descriptions/job-descriptions.component').then(
                                (m) => m.JobDescriptionsComponent
                            ),
                        data: { permission: 'Pages.JobProfileManagement.JobDescriptions' },
                    },
                    {
                        path: 'job-descriptions/:id',
                        loadComponent: () =>
                            import('./admin/job-profile-management/job-description-detail/job-description-detail.component').then(
                                (m) => m.JobDescriptionDetailComponent
                            ),
                        data: { permission: 'Pages.JobProfileManagement.JobDescriptions' },
                    },
                    {
                        path: 'job-description-acknowledgements',
                        loadComponent: () =>
                            import('./admin/job-profile-management/job-description-acknowledgements/job-description-acknowledgements.component').then(
                                (m) => m.JobDescriptionAcknowledgementsComponent
                            ),
                        data: { permission: 'Pages.JobProfileManagement.JobDescriptionAcknowledgements' },
                    },
                    simpleLookupRoute(
                        'gate-pass-types',
                        'GatePassTypes',
                        'GatePassTypes',
                        GatePassTypesServiceProxy,
                        'GatePassManagement'
                    ),
                    simpleLookupRoute(
                        'gate-pass-movements',
                        'GatePassMovements',
                        'GatePassMovements',
                        GatePassMovementsServiceProxy,
                        'GatePassManagement'
                    ),
                    simpleLookupRoute(
                        'gate-pass-statuses',
                        'GatePassStatuses',
                        'GatePassStatuses',
                        GatePassStatusesServiceProxy,
                        'GatePassManagement'
                    ),
                    simpleLookupRoute(
                        'person-types',
                        'PersonTypes',
                        'PersonTypes',
                        PersonTypesServiceProxy,
                        'GatePassManagement'
                    ),
                    simpleLookupRoute(
                        'vehicle-types',
                        'VehicleTypes',
                        'VehicleTypes',
                        VehicleTypesServiceProxy,
                        'GatePassManagement'
                    ),
                    simpleLookupRoute(
                        'vehicle-brands',
                        'VehicleBrands',
                        'VehicleBrands',
                        VehicleBrandsServiceProxy,
                        'GatePassManagement'
                    ),
                    simpleLookupRoute(
                        'vehicle-models',
                        'VehicleModels',
                        'VehicleModels',
                        VehicleModelsServiceProxy,
                        'GatePassManagement'
                    ),
                    {
                        path: 'gate-pass-vendors',
                        loadComponent: () =>
                            import('./admin/gate-pass-management/gate-pass-vendors/gate-pass-vendors.component').then(
                                (m) => m.GatePassVendorsComponent
                            ),
                        data: { permission: 'Pages.GatePassManagement.GatePassVendors' },
                    },
                    {
                        path: 'gate-passes',
                        loadComponent: () =>
                            import('./admin/gate-pass-management/gate-passes/gate-passes.component').then(
                                (m) => m.GatePassesComponent
                            ),
                        data: { permission: 'Pages.GatePassManagement.GatePasses' },
                    },
                    {
                        path: 'gate-passes/:id',
                        loadComponent: () =>
                            import('./admin/gate-pass-management/gate-pass-detail/gate-pass-detail.component').then(
                                (m) => m.GatePassDetailComponent
                            ),
                        data: { permission: 'Pages.GatePassManagement.GatePasses' },
                    },
                    {
                        path: 'pool-cars',
                        loadComponent: () =>
                            import('./admin/gate-pass-management/pool-cars/pool-cars.component').then(
                                (m) => m.PoolCarsComponent
                            ),
                        data: { permission: 'Pages.GatePassManagement.PoolCars' },
                    },
                    {
                        path: 'employee-pool-cars',
                        loadComponent: () =>
                            import('./admin/gate-pass-management/employee-pool-cars/employee-pool-cars.component').then(
                                (m) => m.EmployeePoolCarsComponent
                            ),
                        data: { permission: 'Pages.GatePassManagement.EmployeePoolCars' },
                    },
                    simpleLookupRoute(
                        'impact-of-losses',
                        'ImpactOfLosses',
                        'ImpactOfLosses',
                        ImpactOfLossesServiceProxy,
                        'SuccessionManagement'
                    ),
                    simpleLookupRoute(
                        'nine-box-ratings',
                        'NineBoxRatings',
                        'NineBoxRatings',
                        NineBoxRatingsServiceProxy,
                        'SuccessionManagement'
                    ),
                    simpleLookupRoute('rankings', 'Rankings', 'Rankings', RankingsServiceProxy, 'SuccessionManagement'),
                    simpleLookupRoute(
                        'readinesses',
                        'Readinesses',
                        'Readinesses',
                        ReadinessesServiceProxy,
                        'SuccessionManagement'
                    ),
                    simpleLookupRoute(
                        'reason-for-leavings',
                        'ReasonForLeavings',
                        'ReasonForLeavings',
                        ReasonForLeavingsServiceProxy,
                        'SuccessionManagement'
                    ),
                    simpleLookupRoute(
                        'risk-of-losses',
                        'RiskOfLosses',
                        'RiskOfLosses',
                        RiskOfLossesServiceProxy,
                        'SuccessionManagement'
                    ),
                    simpleLookupRoute(
                        'succession-ratings',
                        'SuccessionRatings',
                        'SuccessionRatings',
                        SuccessionRatingsServiceProxy,
                        'SuccessionManagement'
                    ),
                    simpleLookupRoute(
                        'talent-pools',
                        'TalentPools',
                        'TalentPools',
                        TalentPoolsServiceProxy,
                        'SuccessionManagement'
                    ),
                    {
                        path: 'nine-box-mappings',
                        loadComponent: () =>
                            import('./admin/succession-management/nine-box-mappings/nine-box-mappings.component').then(
                                (m) => m.NineBoxMappingsComponent
                            ),
                        data: { permission: 'Pages.SuccessionManagement.NineBoxMappings' },
                    },
                    {
                        path: 'successor-nominees',
                        loadComponent: () =>
                            import('./admin/succession-management/successor-nominees/successor-nominees.component').then(
                                (m) => m.SuccessorNomineesComponent
                            ),
                        data: { permission: 'Pages.SuccessionManagement.SuccessorNominees' },
                    },
                    simpleLookupRoute(
                        'action-statuses',
                        'ActionStatuses',
                        'ActionStatuses',
                        ActionStatusesServiceProxy,
                        'HealthAndSafetyManagement'
                    ),
                    simpleLookupRoute(
                        'first-aid-medicines',
                        'FirstAidMedicines',
                        'FirstAidMedicines',
                        FirstAidMedicinesServiceProxy,
                        'HealthAndSafetyManagement'
                    ),
                    simpleLookupRoute(
                        'incident-claim-statuses',
                        'IncidentClaimStatuses',
                        'IncidentClaimStatuses',
                        IncidentClaimStatusesServiceProxy,
                        'HealthAndSafetyManagement'
                    ),
                    simpleLookupRoute(
                        'incident-natures',
                        'IncidentNatures',
                        'IncidentNatures',
                        IncidentNaturesServiceProxy,
                        'HealthAndSafetyManagement'
                    ),
                    simpleLookupRoute(
                        'incident-severities',
                        'IncidentSeverities',
                        'IncidentSeverities',
                        IncidentSeveritiesServiceProxy,
                        'HealthAndSafetyManagement'
                    ),
                    simpleLookupRoute(
                        'incident-statuses',
                        'IncidentStatuses',
                        'IncidentStatuses',
                        IncidentStatusesServiceProxy,
                        'HealthAndSafetyManagement'
                    ),
                    simpleLookupRoute(
                        'incident-types',
                        'IncidentTypes',
                        'IncidentTypes',
                        IncidentTypesServiceProxy,
                        'HealthAndSafetyManagement'
                    ),
                    simpleLookupRoute(
                        'investigation-root-causes',
                        'InvestigationRootCauses',
                        'InvestigationRootCauses',
                        InvestigationRootCausesServiceProxy,
                        'HealthAndSafetyManagement'
                    ),
                    simpleLookupRoute(
                        'risk-actions',
                        'RiskActions',
                        'RiskActions',
                        RiskActionsServiceProxy,
                        'HealthAndSafetyManagement'
                    ),
                    simpleLookupRoute(
                        'risk-impacts',
                        'RiskImpacts',
                        'RiskImpacts',
                        RiskImpactsServiceProxy,
                        'HealthAndSafetyManagement'
                    ),
                    simpleLookupRoute(
                        'risk-possibilities',
                        'RiskPossibilities',
                        'RiskPossibilities',
                        RiskPossibilitiesServiceProxy,
                        'HealthAndSafetyManagement'
                    ),
                    simpleLookupRoute(
                        'risk-statuses',
                        'RiskStatuses',
                        'RiskStatuses',
                        RiskStatusesServiceProxy,
                        'HealthAndSafetyManagement'
                    ),
                    simpleLookupRoute(
                        'risk-types',
                        'RiskTypes',
                        'RiskTypes',
                        RiskTypesServiceProxy,
                        'HealthAndSafetyManagement'
                    ),
                    simpleLookupRoute(
                        'safety-area-assets',
                        'SafetyAreaAssets',
                        'SafetyAreaAssets',
                        SafetyAreaAssetsServiceProxy,
                        'HealthAndSafetyManagement'
                    ),
                    {
                        path: 'action-registers',
                        loadComponent: () =>
                            import('./admin/health-and-safety-management/action-registers/action-registers.component').then(
                                (m) => m.ActionRegistersComponent
                            ),
                        data: { permission: 'Pages.HealthAndSafetyManagement.ActionRegisters' },
                    },
                    {
                        path: 'incident-claims',
                        loadComponent: () =>
                            import('./admin/health-and-safety-management/incident-claims/incident-claims.component').then(
                                (m) => m.IncidentClaimsComponent
                            ),
                        data: { permission: 'Pages.HealthAndSafetyManagement.IncidentClaims' },
                    },
                    {
                        path: 'incident-investigations',
                        loadComponent: () =>
                            import('./admin/health-and-safety-management/incident-investigations/incident-investigations.component').then(
                                (m) => m.IncidentInvestigationsComponent
                            ),
                        data: { permission: 'Pages.HealthAndSafetyManagement.IncidentInvestigations' },
                    },
                    {
                        path: 'incident-registers',
                        loadComponent: () =>
                            import('./admin/health-and-safety-management/incident-registers/incident-registers.component').then(
                                (m) => m.IncidentRegistersComponent
                            ),
                        data: { permission: 'Pages.HealthAndSafetyManagement.IncidentRegisters' },
                    },
                    {
                        path: 'risk-registers',
                        loadComponent: () =>
                            import('./admin/health-and-safety-management/risk-registers/risk-registers.component').then(
                                (m) => m.RiskRegistersComponent
                            ),
                        data: { permission: 'Pages.HealthAndSafetyManagement.RiskRegisters' },
                    },
                    {
                        path: 'safety-checklists',
                        loadComponent: () =>
                            import('./admin/health-and-safety-management/safety-checklists/safety-checklists.component').then(
                                (m) => m.SafetyChecklistsComponent
                            ),
                        data: { permission: 'Pages.HealthAndSafetyManagement.SafetyChecklists' },
                    },
                    {
                        path: 'first-aid-boxes',
                        loadComponent: () =>
                            import('./admin/health-and-safety-management/first-aid-boxes/first-aid-boxes.component').then(
                                (m) => m.FirstAidBoxesComponent
                            ),
                        data: { permission: 'Pages.HealthAndSafetyManagement.FirstAidBoxes' },
                    },
                    {
                        path: 'first-aid-boxes/:id',
                        loadComponent: () =>
                            import('./admin/health-and-safety-management/first-aid-box-detail/first-aid-box-detail.component').then(
                                (m) => m.FirstAidBoxDetailComponent
                            ),
                        data: { permission: 'Pages.HealthAndSafetyManagement.FirstAidBoxes' },
                    },
                    {
                        path: 'site-audits',
                        loadComponent: () =>
                            import('./admin/health-and-safety-management/site-audits/site-audits.component').then(
                                (m) => m.SiteAuditsComponent
                            ),
                        data: { permission: 'Pages.HealthAndSafetyManagement.SiteAudits' },
                    },
                    {
                        path: 'site-audits/:id',
                        loadComponent: () =>
                            import('./admin/health-and-safety-management/site-audit-detail/site-audit-detail.component').then(
                                (m) => m.SiteAuditDetailComponent
                            ),
                        data: { permission: 'Pages.HealthAndSafetyManagement.SiteAudits' },
                    },
                    { path: '', redirectTo: 'hostDashboard', pathMatch: 'full' },
                    { path: '**', redirectTo: 'hostDashboard' },
                ],
            },
            {
                path: '**',
                redirectTo: 'notifications',
            },
        ],
    },
];
