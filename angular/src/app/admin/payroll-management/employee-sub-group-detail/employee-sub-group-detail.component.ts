import { Component, OnInit, computed, inject, signal, viewChild } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { appModuleAnimation } from '@shared/animations/routerTransition';
import { AppComponentBase } from '@shared/common/app-component-base';
import {
    AirTicketPayType,
    CreateOrEditEmployeeGroupDto,
    CreateOrEditEmployeeSubGroupDto,
    CustomStartMonth,
    EmployeeGroupsServiceProxy,
    EmployeeSubGroupsServiceProxy,
    GetAllSimpleLookupsInput,
    TicketClassesServiceProxy,
} from '@shared/service-proxies/service-proxies';
import { CreateOrEditEmployeeSubGroupModalComponent } from '../employee-sub-groups/create-or-edit-employee-sub-group-modal.component';
import { CopyEmployeeSubGroupModalComponent } from '../employee-sub-groups/copy-employee-sub-group-modal.component';
import { SubHeaderComponent } from '@app/shared/common/sub-header/sub-header.component';
import { BreadcrumbStep, RecordBreadcrumbComponent } from '@app/shared/common/breadcrumb/record-breadcrumb.component';
import { LocalizePipe } from '@shared/common/pipes/localize.pipe';
import { EmployeeSubGroupAbsenceTypesComponent } from './absence-types/employee-sub-group-absence-types.component';
import { EmployeeSubGroupAbsencesComponent } from './absences/employee-sub-group-absences.component';
import { EmployeeSubGroupAssetAllowancesComponent } from './asset-allowances/employee-sub-group-asset-allowances.component';
import { EmployeeSubGroupBenefitsComponent } from './benefits/employee-sub-group-benefits.component';
import { EmployeeSubGroupBonusesComponent } from './bonuses/employee-sub-group-bonuses.component';
import { EmployeeSubGroupCommissionsComponent } from './commissions/employee-sub-group-commissions.component';
import { EmployeeSubGroupFundsComponent } from './funds/employee-sub-group-funds.component';
import { EmployeeSubGroupGratuitiesComponent } from './gratuities/employee-sub-group-gratuities.component';
import { EmployeeSubGroupHealthReimbursesComponent } from './health-reimburses/employee-sub-group-health-reimburses.component';
import { EmployeeSubGroupPaymentsComponent } from './payments/employee-sub-group-payments.component';
import { EmployeeSubGroupTicketsComponent } from './tickets/employee-sub-group-tickets.component';
import { EmployeeSubGroupWageTypesComponent } from './wage-types/employee-sub-group-wage-types.component';
import { HelpPageDirective } from '@app/shared/help/help-page.directive';

interface SubGroupSection {
    /** Goes in the URL fragment, so a refresh or a shared link lands on the same list. */
    id: string;
    labelKey: string;
}

/** Legacy Grade tab order and captions. */
const SUB_GROUP_SECTIONS: SubGroupSection[] = [
    { id: 'absences', labelKey: 'Leave' },
    { id: 'gratuities', labelKey: 'Indemnity' },
    { id: 'tickets', labelKey: 'Ticket' },
    { id: 'payments', labelKey: 'Payment' },
    { id: 'funds', labelKey: 'Fund' },
    { id: 'benefits', labelKey: 'Benefit' },
    { id: 'health-reimburses', labelKey: 'HealthReimburse' },
    { id: 'asset-allowances', labelKey: 'AssetAllowance' },
    { id: 'commissions', labelKey: 'Commission' },
    { id: 'absence-types', labelKey: 'LeaveType' },
    { id: 'bonuses', labelKey: 'Bonus' },
    { id: 'wage-types', labelKey: 'WageType' },
];

/**
 * One employee sub group and the twelve lists that hang off it.
 *
 * The lists are down the left, as on the employee profile, rather than as tabs across the top: twelve long
 * names wrapped onto three rows of tabs, and it was hard to see which one was open. Only the open list is
 * built. Reached from its employee group's page; the breadcrumb and Back lead there.
 */
@Component({
    templateUrl: './employee-sub-group-detail.component.html',
    styleUrl: './employee-sub-group-detail.component.css',
    animations: [appModuleAnimation()],
    imports: [
        HelpPageDirective,
        SubHeaderComponent,
        RecordBreadcrumbComponent,
        LocalizePipe,
        CreateOrEditEmployeeSubGroupModalComponent,
        CopyEmployeeSubGroupModalComponent,
        EmployeeSubGroupAbsenceTypesComponent,
        EmployeeSubGroupAbsencesComponent,
        EmployeeSubGroupAssetAllowancesComponent,
        EmployeeSubGroupBenefitsComponent,
        EmployeeSubGroupBonusesComponent,
        EmployeeSubGroupCommissionsComponent,
        EmployeeSubGroupFundsComponent,
        EmployeeSubGroupGratuitiesComponent,
        EmployeeSubGroupHealthReimbursesComponent,
        EmployeeSubGroupPaymentsComponent,
        EmployeeSubGroupTicketsComponent,
        EmployeeSubGroupWageTypesComponent,
    ],
})
export class EmployeeSubGroupDetailComponent extends AppComponentBase implements OnInit {
    private _route = inject(ActivatedRoute);
    private _router = inject(Router);
    private _employeeSubGroupsService = inject(EmployeeSubGroupsServiceProxy);
    private _employeeGroupsService = inject(EmployeeGroupsServiceProxy);
    private _ticketClassesService = inject(TicketClassesServiceProxy);

    readonly editModal = viewChild<CreateOrEditEmployeeSubGroupModalComponent>('editModal');
    readonly copyModal = viewChild<CopyEmployeeSubGroupModalComponent>('copyModal');

    readonly canEdit = this.permission.isGranted('Pages.PayrollManagement.EmployeeSubGroups.Edit');
    readonly canCopy = this.permission.isGranted('Pages.PayrollManagement.EmployeeSubGroups.Create');
    readonly ticketClassName = signal<string>('');

    readonly sections = SUB_GROUP_SECTIONS;

    readonly employeeSubGroupId = signal<number | undefined>(undefined);
    readonly employeeSubGroup = signal<CreateOrEditEmployeeSubGroupDto | undefined>(undefined);
    readonly employeeGroup = signal<CreateOrEditEmployeeGroupDto | undefined>(undefined);
    readonly activeSectionId = signal<string>(SUB_GROUP_SECTIONS[0].id);

    readonly title = computed(() => {
        const subGroup = this.employeeSubGroup();
        return subGroup ? `${subGroup.code} - ${subGroup.nameEn}` : '';
    });

    readonly activeSection = computed(() => this.sections.find((s) => s.id === this.activeSectionId()));

    /** Employee Groups > the group > this sub group > the open list. */
    readonly breadcrumb = computed<BreadcrumbStep[]>(() => {
        const steps: BreadcrumbStep[] = [{ label: 'EmployeeGroups', isKey: true, route: '/app/admin/employee-groups' }];

        const group = this.employeeGroup();
        if (group) {
            steps.push({ label: `${group.code} - ${group.nameEn}`, route: `/app/admin/employee-groups/${group.id}` });
        }

        if (this.title()) {
            steps.push({ label: this.title() });
        }

        const section = this.activeSection();
        if (section) {
            steps.push({ label: section.labelKey, isKey: true });
        }

        return steps;
    });

    ngOnInit(): void {
        this._route.paramMap.subscribe((params) => {
            const id = Number(params.get('id'));
            if (id) {
                this.employeeSubGroupId.set(id);
                this.loadEmployeeSubGroup(id);
            }
        });

        this._route.fragment.subscribe((fragment) => {
            const requested = this.sections.find((s) => s.id === fragment);
            this.activeSectionId.set((requested ?? this.sections[0]).id);
        });
    }

    selectSection(section: SubGroupSection): void {
        if (this.activeSectionId() === section.id) {
            return;
        }

        this.activeSectionId.set(section.id);
        // replaceUrl: moving between lists of one record is not a place for the back button to revisit.
        this._router.navigate([], { relativeTo: this._route, fragment: section.id, replaceUrl: true });
    }

    airTicketPayTypeName(value: AirTicketPayType | undefined): string {
        return value === undefined ? '' : (AirTicketPayType[value] ?? '');
    }

    monthName(value: CustomStartMonth | undefined): string {
        return value === undefined ? '' : (CustomStartMonth[value] ?? '');
    }

    edit(): void {
        this.editModal().show(this.employeeSubGroupId());
    }

    /** Copy this grade into its own profile; opens the new grade afterwards. */
    copy(): void {
        const grade = this.employeeSubGroup();
        if (grade) {
            this.copyModal().show(grade.employeeGroupId, grade.employeeGroupId, grade.id);
        }
    }

    openGrade(id: number): void {
        this._router.navigate(['/app/admin/employee-sub-groups', id]);
    }

    reload(): void {
        const id = this.employeeSubGroupId();
        if (id) {
            this.loadEmployeeSubGroup(id);
        }
    }

    /** Back to the group this sub group belongs to; the group list if that is not known yet. */
    goBack(): void {
        const groupId = this.employeeSubGroup()?.employeeGroupId;
        this._router.navigate(groupId ? ['/app/admin/employee-groups', groupId] : ['/app/admin/employee-groups']);
    }

    private loadTicketClassName(ticketClassId: number | undefined): void {
        this.ticketClassName.set('');
        if (!ticketClassId) {
            return;
        }

        this._ticketClassesService
            .getAll(new GetAllSimpleLookupsInput({ maxResultCount: 1000, skipCount: 0, sorting: undefined, filter: undefined }))
            .subscribe((result) => this.ticketClassName.set(result.items.find((t) => t.id === ticketClassId)?.nameEn ?? ''));
    }

    private loadEmployeeSubGroup(id: number): void {
        this._employeeSubGroupsService.getEmployeeSubGroupForEdit(id).subscribe((result) => {
            this.employeeSubGroup.set(result.employeeSubGroup);
            this.loadTicketClassName(result.employeeSubGroup?.ticketClassId);

            const groupId = result.employeeSubGroup?.employeeGroupId;
            if (groupId) {
                this._employeeGroupsService
                    .getEmployeeGroupForEdit(groupId)
                    .subscribe((group) => this.employeeGroup.set(group.employeeGroup));
            }
        });
    }
}
