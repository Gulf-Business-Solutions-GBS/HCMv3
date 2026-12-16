import { TestBed } from '@angular/core/testing';
import { NavigationEnd, Router } from '@angular/router';
import { Subject } from 'rxjs';
import { AppMenuItem } from './app-menu-item';
import { AppNavigationService } from './app-navigation.service';
import { ModuleNavigationService } from './module-navigation.service';

describe('ModuleNavigationService', () => {
    const screen = (name: string, route: string, templates: string[] = []) => new AppMenuItem(name, '', '', route, templates);
    const group = (name: string, ...items: AppMenuItem[]) => new AppMenuItem(name, '', '', '', [], items);

    const menu = [
        screen('Home', '/app/main/home'),
        screen('WorkflowSetup', '/app/admin/go-live-workflow-setup'),
        screen('PrintReports', '/app/admin/print-reports-launcher', ['/app/admin/print/view/{name}']),
        group('AnalysisReports', group('EmployeeReports', screen('EmployeeBankReport', '/app/admin/reports/bank'))),
        group('GatePassManagement', screen('GatePasses', '/app/admin/gate-passes'), screen('Cars', '/app/admin/cars')),
        group('TimeManagement', screen('TimeEvents', '/app/admin/time-events'), screen('Duties', '/app/admin/duties')),
        group('PayrollManagement', screen('LeaveTypes', '/app/admin/leave-types'), screen('Cars', '/app/admin/cars')),
        group('ProjectManagement', screen('Projects', '/app/admin/projects')),
        group('Saas', screen('Tenants', '/app/admin/tenants')),
    ];

    let events: Subject<any>;
    let navigate: jasmine.Spy;

    function build(url = '/app/main/home', hidden: string[] = []): ModuleNavigationService {
        events = new Subject();
        navigate = jasmine.createSpy('navigate');
        const isShown = (item: AppMenuItem): boolean =>
            !hidden.includes(item.name) && (!item.items.length || item.items.some(isShown));

        TestBed.resetTestingModule();
        TestBed.configureTestingModule({
            providers: [
                { provide: AppNavigationService, useValue: { getMenu: () => ({ items: menu }), showMenuItem: isShown } },
                { provide: Router, useValue: { url, events, navigate } },
            ],
        });

        return TestBed.inject(ModuleNavigationService);
    }

    const go = (url: string) => events.next(new NavigationEnd(1, url, url));
    const named = (service: ModuleNavigationService, name: string) => service.modules().find((m) => m.name === name);

    it('makes one module of each menu group, everyday ones first', () => {
        expect(build().modules().map((m) => m.name)).toEqual([
            'Home',
            'TimeManagement',
            'PayrollManagement',
            'AnalysisReports',
            'GatePassManagement',
            'ProjectManagement',
            'Saas',
        ]);
    });

    it('keeps the screens of a group as they are in the menu', () => {
        expect(named(build(), 'PayrollManagement').items).toEqual(menu[6].items);
    });

    it('loses no screen: single screens go to Home or to their own module', () => {
        const service = build();

        expect(named(service, 'Home').items.map((i) => i.name)).toEqual(['Home', 'WorkflowSetup']);
        expect(named(service, 'AnalysisReports').items.map((i) => i.name)).toEqual(['EmployeeReports', 'PrintReports']);
    });

    it('hides a module the user can open nothing in', () => {
        expect(named(build('/', ['Tenants']), 'Saas')).toBeUndefined();
    });

    it('opens the module of the current page', () => {
        expect(build('/app/admin/leave-types?x=1').activeModule().name).toBe('PayrollManagement');
    });

    it('follows navigation, including record pages and route templates', () => {
        const service = build();

        go('/app/admin/time-events/15');
        expect(service.activeModule().name).toBe('TimeManagement');

        go('/app/admin/print/view/Payslip');
        expect(service.activeModule().name).toBe('AnalysisReports');
    });

    it('keeps the open module for a page that is in no menu, or in two', () => {
        const service = build('/app/admin/leave-types');

        go('/app/admin/somewhere-else');
        expect(service.activeModule().name).toBe('PayrollManagement');

        go('/app/admin/cars');
        expect(service.activeModule().name).toBe('PayrollManagement');
    });

    it('changes the left menu without leaving the page', () => {
        const service = build();

        service.select(named(service, 'TimeManagement'));

        expect(service.activeModule().name).toBe('TimeManagement');
        expect(navigate).not.toHaveBeenCalled();
    });

    it('opens the page for Home and for a module with a single screen', () => {
        const service = build('/app/admin/duties');

        service.select(named(service, 'Home'));
        expect(navigate.calls.mostRecent().args[0]).toEqual(['/app/main/home']);

        service.select(named(service, 'ProjectManagement'));
        expect(navigate.calls.mostRecent().args[0]).toEqual(['/app/admin/projects']);
    });
});
