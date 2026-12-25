import { TestBed } from '@angular/core/testing';
import { NavigationEnd, Router } from '@angular/router';
import { PermissionCheckerService } from 'abp-ng2-module';
import { Subject } from 'rxjs';
import { AppSessionService } from '@shared/common/session/app-session.service';
import { AppNavigationService } from './app-navigation.service';
import { EssMenuCatalogService } from './ess-menu-catalog.service';
import { MENU_LAYOUT } from './menu-layout';
import { ModuleNavigationService } from './module-navigation.service';

/** Runs against the real menu and the real layout: what matters here is that the two agree. */
describe('ModuleNavigationService', () => {
    let events: Subject<any>;
    let navigate: jasmine.Spy;

    function build(url = '/app/main/home', isGranted: (permission: string) => boolean = () => true) {
        events = new Subject();
        navigate = jasmine.createSpy('navigate');

        TestBed.resetTestingModule();
        TestBed.configureTestingModule({
            providers: [
                { provide: PermissionCheckerService, useValue: { isGranted } },
                {
                    provide: AppSessionService,
                    useValue: { user: {}, tenant: { edition: {} }, isSessionManagementEnabled: true },
                },
                { provide: EssMenuCatalogService, useValue: { ensureLoaded: () => undefined, isEnabled: () => true } },
                { provide: Router, useValue: { url, events, navigate } },
            ],
        });

        return TestBed.inject(ModuleNavigationService);
    }

    const go = (url: string) => events.next(new NavigationEnd(1, url, url));
    const named = (service: ModuleNavigationService, name: string) => service.modules().find((m) => m.name === name);
    const groups = (service: ModuleNavigationService, name: string) => named(service, name).items.map((i) => i.name);

    it('has the modules of the approved sheet in its order, the twelve legacy menus, then self service', () => {
        expect(build().modules().map((m) => m.name)).toEqual([
            'Home',
            'PeopleManagement',
            'OrganizationManagement',
            'LeaveAndAbsence',
            'TimeAndAttendance',
            'PayrollAndBenefits',
            'Recruitment',
            'PerformanceManagement',
            'ReportsAndAnalytics',
            'Administration',
            'AccommodationManagement',
            'TrainingManagement',
            'CompetencyDevelopment',
            'TravelManagement',
            'ProjectManagement',
            'SuccessionManagement',
            'ManpowerPlanningManagement',
            'HealthAndSafetyManagement',
            'GatePassManagement',
            'SurveyManagement',
            'JobProfileManagement',
            'FinancePostingManagement',
            'EmployeeSelfService',
        ]);
    });

    it('has the sub-menus of the approved sheet in its order', () => {
        expect(groups(build(), 'PayrollAndBenefits')).toEqual([
            'Compensation',
            'PayrollTransactions',
            'PayrollControls',
            'PayrollProcessing',
            'PayrollResults',
            'Disbursement',
            'FinancialPosting',
            'BenefitsAndProvisions',
            'Settings',
        ]);
    });

    it('places every screen of the menu exactly once', () => {
        build();
        const menu = TestBed.inject(AppNavigationService).getMenu().items;
        const routes = (items: any[]): string[] => items.flatMap((i) => [...(i.route ? [i.route] : []), ...routes(i.items)]);
        const placed = MENU_LAYOUT.flatMap((m) => m.groups.flatMap((g) => g.screens));
        const toPlace = routes(menu.filter((i) => i.name !== 'EmployeeSelfService'));

        expect(toPlace.filter((route) => !placed.includes(route))).withContext('add these to menu-layout.ts').toEqual([]);
        expect(placed.filter((route) => !routes(menu).includes(route))).withContext('no longer in the menu').toEqual([]);
        expect(placed.filter((route, i) => placed.indexOf(route) !== i)).withContext('placed twice').toEqual([]);
    });

    it('shows only what the user may open, and no empty sub-menu or module', () => {
        const visible = new Set(['Pages.Tenant.Dashboard']);
        const service = build('/app/main/home', (permission) => visible.has(permission));

        expect(service.modules().some((m) => m.name === 'PayrollAndBenefits')).toBeFalse();
        expect(service.modules().every((m) => m.items.length > 0)).toBeTrue();
    });

    it('keeps a screen hidden when the menu group it came from is hidden', () => {
        const service = build();
        const navigation = TestBed.inject(AppNavigationService);
        const expected = new Set(navigation.getVisibleScreens().map((s) => s.item.route));

        expect(service.screens().every((s) => expected.has(s.item.route))).toBeTrue();
        expect(service.screens().length).toBe(expected.size);
    });

    it('tells the search where a screen stands', () => {
        const screen = build().screens().find((s) => s.item.name === 'PayrollEngine');

        expect(screen.path).toEqual(['PayrollAndBenefits', 'PayrollProcessing']);
    });

    it('shows approvals under My Tasks as well as in self service', () => {
        const service = build();

        expect(named(service, 'Home').items.find((i) => i.name === 'MyTasks').items.map((i) => i.name)).toEqual(['EssInbox']);
        expect(groups(service, 'EmployeeSelfService')).toContain('EssInbox');
    });

    it('opens the module of the current page and follows navigation, record pages included', () => {
        const service = build('/app/admin/payroll-engine?x=1');
        expect(service.activeModule().name).toBe('PayrollAndBenefits');

        go('/app/admin/time-events/15');
        expect(service.activeModule().name).toBe('TimeAndAttendance');
    });

    it('keeps the open module for a page that is in no menu, or in two', () => {
        const service = build('/app/main/ess/requests');
        expect(service.activeModule().name).toBe('EmployeeSelfService');

        go('/app/admin/somewhere-else');
        go('/app/main/ess/inbox');
        expect(service.activeModule().name).toBe('EmployeeSelfService');
    });

    it('opens the overview of a module, and the page itself for Home', () => {
        const service = build('/app/admin/time-events');

        service.select(named(service, 'PayrollAndBenefits'));
        expect(service.activeModule().name).toBe('PayrollAndBenefits');
        expect(navigate.calls.mostRecent().args[0]).toEqual(['/app/main/module/PayrollAndBenefits']);

        service.select(named(service, 'Home'));
        expect(navigate.calls.mostRecent().args[0]).toEqual(['/app/main/home']);
    });

    it('shows a module in the left menu without leaving the page', () => {
        const service = build('/app/admin/time-events');
        navigate.calls.reset();

        service.show(named(service, 'Recruitment'));

        expect(service.activeModule().name).toBe('Recruitment');
        expect(navigate).not.toHaveBeenCalled();
    });

    it('tells an overview from a screen', () => {
        const service = build();

        expect(service.isOverview('/app/main/module/Recruitment')).toBeTrue();
        expect(service.isOverview('/app/admin/users')).toBeFalse();
    });

    it('opens the module an overview belongs to', () => {
        expect(build('/app/main/module/Recruitment').activeModule().name).toBe('Recruitment');
    });

    it('shows a legacy menu as a module of its own, its screens directly under it', () => {
        const service = build();

        expect(named(service, 'GatePassManagement').items.map((i) => i.route).slice(0, 2)).toEqual([
            '/app/admin/employee-pool-cars',
            '/app/admin/gate-passes',
        ]);
        expect(groups(service, 'PeopleManagement')).not.toContain('GatePassManagement');
    });

    it('keeps Finance Posting Management a menu of its own, in legacy order', () => {
        const items = named(build(), 'FinancePostingManagement').items;

        expect(items.map((i) => i.route)).toEqual([
            '/app/admin/employee-wage-accounts',
            '/app/admin/cost-elements',
            '/app/admin/cost-element-types',
            '/app/admin/account-infos',
            '/app/admin/account-types',
        ]);
    });

    it('lists the screens of one module with their sub-menu', () => {
        const service = build();
        const screens = service.screensOf(named(service, 'Recruitment'));

        expect(screens[0].path).toEqual(['Recruitment', 'VacancyManagement']);
        expect(screens.length).toBe(MENU_LAYOUT.find((m) => m.name === 'Recruitment').groups.flatMap((g) => g.screens).length);
    });
});
