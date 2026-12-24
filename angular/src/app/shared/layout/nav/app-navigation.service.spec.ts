import { TestBed } from '@angular/core/testing';
import { PermissionCheckerService } from 'abp-ng2-module';
import { AppSessionService } from '@shared/common/session/app-session.service';
import { AppMenuItem } from './app-menu-item';
import { AppNavigationService } from './app-navigation.service';
import { EssMenuCatalogService } from './ess-menu-catalog.service';

/**
 * A self-service group is only worth showing while something under it is. These cover the case that put
 * a "Leave" heading on screen with nothing beneath it: the entries were hidden by the catalog, but the
 * group was kept because the user held their permissions.
 */
describe('AppNavigationService', () => {
    function build(enabled: string[]): AppNavigationService {
        TestBed.resetTestingModule();
        TestBed.configureTestingModule({
            providers: [
                { provide: PermissionCheckerService, useValue: { isGranted: () => true } },
                { provide: AppSessionService, useValue: { user: {}, tenant: { edition: {} } } },
                {
                    provide: EssMenuCatalogService,
                    useValue: { ensureLoaded: () => undefined, isEnabled: (type: string) => enabled.includes(type) },
                },
            ],
        });

        return TestBed.inject(AppNavigationService);
    }

    const leaveGroup = () =>
        new AppMenuItem('Leave', '', '', '', [], [
            new AppMenuItem('EssMyLeave', 'Ess.MyLeave', '', '/app/main/ess/leave').governedBy('EmployeeAbsence'),
            new AppMenuItem('EssMyLeavePlans', 'Ess.MyLeavePlans', '', '/app/main/ess/leave-plan').governedBy('LeavePlan'),
        ]);

    it('hides a group when every entry under it is switched off', () => {
        expect(build([]).showMenuItem(leaveGroup())).toBe(false);
    });

    it('shows a group while one entry under it is switched on', () => {
        expect(build(['EmployeeAbsence']).showMenuItem(leaveGroup())).toBe(true);
    });

    it('hides a group of groups when nothing beneath any of them is switched on', () => {
        const workflow = new AppMenuItem('Workflow', '', '', '', [], [leaveGroup()]);

        expect(build([]).showMenuItem(workflow)).toBe(false);
    });

    it('keeps a group alive through an entry the catalog does not govern', () => {
        const workflow = new AppMenuItem('Workflow', '', '', '', [], [
            leaveGroup(),
            new AppMenuItem('EssMyAppraisals', 'Ess.MyAppraisals', '', '/app/main/ess/appraisal'),
        ]);

        expect(build([]).showMenuItem(workflow)).toBe(true);
    });

    it('offers Leave Request under Leave in the real menu', () => {
        const service = build(['EmployeeAbsence']);
        const selfService = service.getMenu().items.find((item) => item.name === 'EmployeeSelfService');
        const leave = selfService.items.find((item) => item.name === 'Workflow').items.find((item) => item.name === 'Leave');

        expect(leave.items.filter((item) => service.showMenuItem(item)).map((item) => item.name)).toEqual(['EssMyLeave']);
    });
});
