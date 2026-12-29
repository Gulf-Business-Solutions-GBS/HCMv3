import { Component, computed, inject, output, signal, viewChild } from '@angular/core';
import { AppComponentBase } from '@shared/common/app-component-base';
import {
    BudgetingGroupsServiceProxy,
    CostCenterDto,
    CostCentersServiceProxy,
    CreateOrEditEmployeeOrgAssignmentDto,
    EmployeeGroupDto,
    EmployeeGroupsServiceProxy,
    EmployeeOrgAssignmentFieldSettingsDto,
    EmployeeOrgAssignmentsServiceProxy,
    EmployeeSubGroupDto,
    EmployeeSubGroupsServiceProxy,
    GetAllCostCentersInput,
    GetAllEmployeeGroupsInput,
    GetAllEmployeeSubGroupsInput,
    GetAllPayrollAreasInput,
    GetAllSimpleLookupsInput,
    GetAllWorkflowGroupsInput,
    GetAllWorkLocationsInput,
    GetPositionsForOrgAssignmentInput,
    JobTitlesServiceProxy,
    OrgAssignmentOrgUnitDto,
    PayrollAreaDto,
    PayrollAreasServiceProxy,
    PositionForOrgAssignmentDto,
    PostingGroupsServiceProxy,
    SimpleLookupDto,
    WorkflowGroupDto,
    WorkflowGroupsServiceProxy,
    WorkLocationDto,
    WorkLocationsServiceProxy,
} from '@shared/service-proxies/service-proxies';
import { ModalDirective } from 'ngx-bootstrap/modal';
import { finalize } from 'rxjs/operators';
import { AppBsModalDirective } from '@shared/common/appBsModal/app-bs-modal.directive';
import { FormsModule } from '@angular/forms';
import { ValidationMessagesComponent } from '@shared/utils/validation-messages.component';
import { ButtonBusyDirective } from '@shared/utils/button-busy.directive';
import { LocalizePipe } from '@shared/common/pipes/localize.pipe';
import { DateTime } from 'luxon';
import { EmployeeActionContext } from '../actions/employee-action-context';
import { attachEffectiveDatedPrefill } from '@app/shared/common/effective-dated/attach-effective-dated-prefill';
import { DateInputDirective } from '@shared/common/dates/date-input.directive';
import { injectOrgLevelCaptions } from '@app/admin/reports/analysis/shared/org-level-captions';
import { isUnderOrgUnit, orgLevelPath } from './org-level-path';
import { resolveTenantDateFormat } from '@shared/utils/tenant-date-format';

const ORG_LEVELS = [1, 2, 3, 4, 5, 6, 7];

@Component({
    selector: 'createOrEditEmployeeOrgAssignmentModal',
    templateUrl: './create-or-edit-employee-org-assignment-modal.component.html',
    imports: [
        DateInputDirective,
        AppBsModalDirective,
        FormsModule,
        ValidationMessagesComponent,
        ButtonBusyDirective,
        LocalizePipe,
    ],
})
export class CreateOrEditEmployeeOrgAssignmentModalComponent extends AppComponentBase {
    private _service = inject(EmployeeOrgAssignmentsServiceProxy);
    private _jobTitlesService = inject(JobTitlesServiceProxy);
    private _costCentersService = inject(CostCentersServiceProxy);
    private _workLocationsService = inject(WorkLocationsServiceProxy);
    private _postingGroupsService = inject(PostingGroupsServiceProxy);
    private _budgetingGroupsService = inject(BudgetingGroupsServiceProxy);
    private _employeeGroupsService = inject(EmployeeGroupsServiceProxy);
    private _employeeSubGroupsService = inject(EmployeeSubGroupsServiceProxy);
    private _payrollAreasService = inject(PayrollAreasServiceProxy);
    private _workflowGroupsService = inject(WorkflowGroupsServiceProxy);

    readonly modal = viewChild<ModalDirective>('createOrEditModal');
    readonly modalSave = output<void>();

    readonly active = signal<boolean>(false);
    readonly saving = signal<boolean>(false);
    readonly record = signal<CreateOrEditEmployeeOrgAssignmentDto>(new CreateOrEditEmployeeOrgAssignmentDto());

    /** Adding, not editing: only a new record is filled in from the one in force on the date typed. */
    readonly isNew = signal<boolean>(false);

    constructor() {
        super();

        attachEffectiveDatedPrefill({
            recordType: 'EmployeeOrgAssignment',
            record: this.record,
            isNew: this.isNew,
            keys: () => ({ EmployeeId: this.record().employeeId }),
            onPrefilled: (sourceDate) => this.notify.info(this.l('PrefilledFrom', sourceDate.toFormat(resolveTenantDateFormat('date')))),
        });
    }

    readonly jobTitles = signal<SimpleLookupDto[]>([]);
    readonly costCenters = signal<CostCenterDto[]>([]);
    readonly workLocations = signal<WorkLocationDto[]>([]);
    readonly postingGroups = signal<SimpleLookupDto[]>([]);
    readonly budgetingGroups = signal<SimpleLookupDto[]>([]);
    readonly employeeGroups = signal<EmployeeGroupDto[]>([]);
    readonly employeeSubGroups = signal<EmployeeSubGroupDto[]>([]);
    readonly payrollAreas = signal<PayrollAreaDto[]>([]);
    readonly workflowGroups = signal<WorkflowGroupDto[]>([]);

    /** Legacy EmpPosition: active, vacant positions, plus the one this assignment already holds. */
    readonly positions = signal<PositionForOrgAssignmentDto[]>([]);

    /** Legacy OrgUnitCustomizeController: Position, Posting Group and Budgeting Group show only when Org Settings switch them on. */
    readonly fieldSettings = signal<EmployeeOrgAssignmentFieldSettingsDto>(new EmployeeOrgAssignmentFieldSettingsDto());

    /**
     * Legacy OrgLevel1..OrgLevel7: one picker per level the tenant defines, captioned with its Organization Unit
     * Type name. HCMv3 stores only the deepest unit chosen; the levels above it are read from its parents.
     */
    readonly orgLevels = injectOrgLevelCaptions((key, ...args) => this.l(key, ...args));
    readonly orgUnits = signal<OrgAssignmentOrgUnitDto[]>([]);
    private readonly orgUnitById = computed(() => new Map(this.orgUnits().map((u) => [u.id, u] as const)));
    readonly shownOrgLevels = computed(() => ORG_LEVELS.filter((level) => this.orgLevels.isShown(level)));

    /** Level -> unit chosen at that level, from the stored unit and its parents. */
    readonly selectedOrgLevels = computed(() => orgLevelPath(this.record().organizationUnitId, this.orgUnitById()));

    /** Legacy OrgLevelNList: units of that level under the unit chosen at the level above; none until it is chosen. */
    readonly orgLevelOptions = computed(() => {
        const byId = this.orgUnitById();
        const selected = this.selectedOrgLevels();
        const options = new Map<number, OrgAssignmentOrgUnitDto[]>();
        let parentId: number | undefined;
        let hasLevelAbove = false;

        for (const level of this.shownOrgLevels()) {
            const units = this.orgUnits().filter((u) => u.level === level);
            options.set(
                level,
                !hasLevelAbove ? units : parentId === undefined ? [] : units.filter((u) => isUnderOrgUnit(u, parentId, byId))
            );
            hasLevelAbove = true;
            parentId = selected.get(level)?.id;
        }

        return options;
    });

    /** Choosing a level keeps it as the assignment's unit (clearing the levels below); clearing falls back to the level above. */
    updateOrgLevel(level: number, unitId: number | undefined): void {
        if (unitId) {
            this.updateField('organizationUnitId', unitId);
            return;
        }

        const selected = this.selectedOrgLevels();
        const above = this.shownOrgLevels()
            .filter((l) => l < level)
            .reverse()
            .map((l) => selected.get(l))
            .find((u) => u);
        this.updateField('organizationUnitId', above?.id);
    }

    /** Only the chosen group's sub groups; the server rejects a sub group from another group. */
    readonly filteredEmployeeSubGroups = computed(() => {
        const groupId = this.record().employeeGroupId;
        const all = this.employeeSubGroups();
        return groupId ? all.filter((item) => item.employeeGroupId === groupId) : all;
    });

    /** `action` is given when the record is opened from an Employee Action: a new record is linked to it and starts on its date. */
    show(employeeId: number, id?: number, action?: EmployeeActionContext): void {
        this.isNew.set(!id);
        this.active.set(true);

        this.loadLookups();

        if (!id) {
            const record = new CreateOrEditEmployeeOrgAssignmentDto();
            record.employeeId = employeeId;
            if (action) {
                record.employeeActionId = action.employeeActionId;
                record.startDate = action.startDate;
            }
            this.record.set(record);
            this.loadPositions(undefined);
            this.modal().show();
        } else {
            this._service.getEmployeeOrgAssignmentForEdit(id).subscribe((result) => {
                this.record.set(result.employeeOrgAssignment);
                this.loadPositions(result.employeeOrgAssignment.positionId);
                this.modal().show();
            });
        }
    }

    private loadPositions(currentPositionId: number | undefined): void {
        this._service
            .getPositionsForOrgAssignment(new GetPositionsForOrgAssignmentInput({ currentPositionId }))
            .subscribe((result) => this.positions.set(result.items));
    }

    /**
     * Legacy OnChanged("Position"): choosing a position fills the job title, groups, payroll area, work location,
     * cost centre and org unit from it. Only values the position has are copied; the server applies the same rule.
     */
    updatePosition(positionId: number | undefined): void {
        const next = new CreateOrEditEmployeeOrgAssignmentDto();
        Object.assign(next, this.record());
        next.positionId = positionId;

        const position = this.positions().find((p) => p.id === positionId);
        if (position) {
            if (position.employeeGroupId && position.employeeGroupId !== next.employeeGroupId && !position.employeeSubGroupId) {
                next.employeeSubGroupId = undefined;
            }
            next.jobTitleId = position.jobTitleId ?? next.jobTitleId;
            next.employeeGroupId = position.employeeGroupId ?? next.employeeGroupId;
            next.employeeSubGroupId = position.employeeSubGroupId ?? next.employeeSubGroupId;
            next.payrollAreaId = position.payrollAreaId ?? next.payrollAreaId;
            next.workLocationId = position.workLocationId ?? next.workLocationId;
            next.costCenterId = position.costCenterId ?? next.costCenterId;
            next.organizationUnitId = position.organizationUnitId ?? next.organizationUnitId;
        }

        this.record.set(next);
    }

    private loadLookups(): void {
        this._service.getFieldSettings().subscribe((result) => this.fieldSettings.set(result));

        this._jobTitlesService
            .getAll(
                new GetAllSimpleLookupsInput({
                    maxResultCount: 1000,
                    skipCount: 0,
                    sorting: undefined,
                    filter: undefined,
                })
            )
            .subscribe((result) => this.jobTitles.set(result.items));

        this._costCentersService
            .getAll(
                new GetAllCostCentersInput({
                    maxResultCount: 1000,
                    skipCount: 0,
                    sorting: undefined,
                    filter: undefined,
                })
            )
            .subscribe((result) => this.costCenters.set(result.items));

        this._workLocationsService
            .getAll(
                new GetAllWorkLocationsInput({
                    maxResultCount: 1000,
                    skipCount: 0,
                    sorting: undefined,
                    filter: undefined,
                })
            )
            .subscribe((result) => this.workLocations.set(result.items));

        this._postingGroupsService
            .getAll(
                new GetAllSimpleLookupsInput({
                    maxResultCount: 1000,
                    skipCount: 0,
                    sorting: undefined,
                    filter: undefined,
                })
            )
            .subscribe((result) => this.postingGroups.set(result.items));

        this._budgetingGroupsService
            .getAll(
                new GetAllSimpleLookupsInput({
                    maxResultCount: 1000,
                    skipCount: 0,
                    sorting: undefined,
                    filter: undefined,
                })
            )
            .subscribe((result) => this.budgetingGroups.set(result.items));

        this._service.getOrgUnitsByLevel().subscribe((result) => this.orgUnits.set(result.items ?? []));

        this._employeeGroupsService
            .getAll(
                new GetAllEmployeeGroupsInput({
                    maxResultCount: 1000,
                    skipCount: 0,
                    sorting: undefined,
                    filter: undefined,
                })
            )
            .subscribe((result) => this.employeeGroups.set(result.items));

        this._employeeSubGroupsService
            .getAll(
                new GetAllEmployeeSubGroupsInput({
                    maxResultCount: 1000,
                    skipCount: 0,
                    sorting: undefined,
                    employeeGroupId: undefined,
                    filter: undefined,
                })
            )
            .subscribe((result) => this.employeeSubGroups.set(result.items));

        this._payrollAreasService
            .getAll(
                new GetAllPayrollAreasInput({
                    maxResultCount: 1000,
                    skipCount: 0,
                    sorting: undefined,
                    filter: undefined,
                })
            )
            .subscribe((result) => this.payrollAreas.set(result.items));

        this._workflowGroupsService
            .getAll(
                new GetAllWorkflowGroupsInput({
                    maxResultCount: 1000,
                    skipCount: 0,
                    sorting: undefined,
                    filter: undefined,
                })
            )
            .subscribe((result) => this.workflowGroups.set(result.items));
    }

    onShown(): void {
        document.getElementById('EmployeeOrgAssignment_StartDate')?.focus();
    }

    save(): void {
        this.saving.set(true);
        this._service
            .createOrEdit(this.record())
            .pipe(finalize(() => this.saving.set(false)))
            .subscribe(() => {
                this.notify.info(this.l('SavedSuccessfully'));
                this.close();
                this.modalSave.emit();
            });
    }

    close(): void {
        this.active.set(false);
        this.modal().hide();
    }

    updateField(field: keyof CreateOrEditEmployeeOrgAssignmentDto, value: any): void {
        const current = this.record();
        (current as any)[field] = value;
        const next = new CreateOrEditEmployeeOrgAssignmentDto();
        Object.assign(next, current);
        this.record.set(next);
    }

    /** Changing the group clears a sub group that belongs to a different group. */
    updateEmployeeGroup(value: number | undefined): void {
        const subGroup = this.employeeSubGroups().find((item) => item.id === this.record().employeeSubGroupId);
        this.updateField('employeeGroupId', value);
        if (value && subGroup && subGroup.employeeGroupId !== value) {
            this.updateField('employeeSubGroupId', undefined);
        }
    }

    updateStartDate(value: string): void {
        this.updateField('startDate', value ? DateTime.fromISO(value) : (undefined as any));
    }
}
