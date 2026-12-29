import { Component, computed, inject, output, signal, viewChild } from '@angular/core';
import { AppComponentBase } from '@shared/common/app-component-base';
import {
    CreateOrEditEmployeeActionDto,
    EmployeeActionDataDto,
    EmployeeActionsServiceProxy,
    GetAllPersonalActionReasonsInput,
    GetAllPersonalActionsInput,
    PersonalActionDto,
    PersonalActionReasonDto,
    PersonalActionReasonsServiceProxy,
    PersonalActionsServiceProxy,
} from '@shared/service-proxies/service-proxies';
import { ModalDirective } from 'ngx-bootstrap/modal';
import { finalize } from 'rxjs/operators';
import { AppBsModalDirective } from '@shared/common/appBsModal/app-bs-modal.directive';
import { FormsModule } from '@angular/forms';
import { ValidationMessagesComponent } from '@shared/utils/validation-messages.component';
import { ButtonBusyDirective } from '@shared/utils/button-busy.directive';
import { LocalizePipe } from '@shared/common/pipes/localize.pipe';
import { DateTime } from 'luxon';
import { DateInputDirective } from '@shared/common/dates/date-input.directive';
import { EmployeeActionContext } from './employee-action-context';
import { CreateOrEditEmployeeOrgAssignmentModalComponent } from '../org-assignments/create-or-edit-employee-org-assignment-modal.component';
import { CreateOrEditEmployeeBasicPayModalComponent } from '../basic-pays/create-or-edit-employee-basic-pay-modal.component';
import { CreateOrEditEmployeeContractModalComponent } from '../contracts/create-or-edit-employee-contract-modal.component';
import { CreateOrEditEmployeeManagerModalComponent } from '../managers/create-or-edit-employee-manager-modal.component';
import { CreateOrEditEmployeeOnHoldModalComponent } from '../on-holds/create-or-edit-employee-on-hold-modal.component';
import { CreateOrEditEmployeeSeparationModalComponent } from '../separations/create-or-edit-employee-separation-modal.component';
import { CreateOrEditEmployeeFnFPaymentModalComponent } from '../fnf-payments/create-or-edit-employee-fnf-payment-modal.component';

/** The seven kinds of record an Employee Action can carry (legacy "Action Data"). */
type ActionDataKind = 'orgAssignment' | 'basicPay' | 'contract' | 'manager' | 'onHold' | 'separation' | 'fnfPayment';

interface ActionDataButton {
    kind: ActionDataKind;
    /** Localization key of the button caption. */
    label: string;
    /** The chosen personal action asks for this record (legacy Req* flag): the button is enabled. */
    required: boolean;
    /** The record of this kind already entered from the action, if any. */
    enteredId: number | undefined;
    /** The user may open it: Edit for an entered record, Create for a new one. */
    allowed: boolean;
}

/** Caption, Req* flag on the personal action, id field on the action data, and permission root of each kind. */
const ACTION_DATA: {
    kind: ActionDataKind;
    label: string;
    flag: keyof PersonalActionDto;
    idField: keyof EmployeeActionDataDto;
    permission: string;
}[] = [
    {
        kind: 'orgAssignment',
        label: 'OrgAssignment',
        flag: 'reqOrgAssignment',
        idField: 'orgAssignmentId',
        permission: 'Pages.PersonnelAdministration.EmployeeOrgAssignments',
    },
    {
        kind: 'basicPay',
        label: 'BasicPay',
        flag: 'reqBasicPay',
        idField: 'basicPayId',
        permission: 'Pages.PersonnelAdministration.EmployeeBasicPays',
    },
    {
        kind: 'contract',
        label: 'Contract',
        flag: 'reqContract',
        idField: 'contractId',
        permission: 'Pages.PersonnelAdministration.EmployeeContracts',
    },
    {
        kind: 'manager',
        label: 'Manager',
        flag: 'reqManager',
        idField: 'managerId',
        permission: 'Pages.PersonnelAdministration.EmployeeManagers',
    },
    {
        kind: 'onHold',
        label: 'OnHold',
        flag: 'reqOnHold',
        idField: 'onHoldId',
        permission: 'Pages.PersonnelAdministration.EmployeeOnHolds',
    },
    {
        kind: 'separation',
        label: 'Separation',
        flag: 'reqSeparation',
        idField: 'separationId',
        permission: 'Pages.PersonnelAdministration.EmployeeSeparations',
    },
    {
        kind: 'fnfPayment',
        label: 'FullAndFinalPayment',
        flag: 'reqFnFPayment',
        idField: 'fnFPaymentId',
        permission: 'Pages.PersonnelAdministration.EmployeeFnFPayments',
    },
];

/**
 * One Employee Action, laid out as legacy (LHRMS) EmployeeAction_DetailView: Personal Action and Action Reason
 * beside Effective Date and Recommended By, then Comments, then the "Action Data" group -- one button for each
 * record the personal action asks for (legacy EmployeeActionPopupController).
 *
 * A button saves the action first, as legacy did, then opens that record's own dialog linked to the action and
 * starting on its effective date; a record already entered from the action is opened for editing instead.
 */
@Component({
    selector: 'createOrEditEmployeeActionModal',
    templateUrl: './create-or-edit-employee-action-modal.component.html',
    imports: [
        DateInputDirective,
        AppBsModalDirective,
        FormsModule,
        ValidationMessagesComponent,
        ButtonBusyDirective,
        LocalizePipe,
        CreateOrEditEmployeeOrgAssignmentModalComponent,
        CreateOrEditEmployeeBasicPayModalComponent,
        CreateOrEditEmployeeContractModalComponent,
        CreateOrEditEmployeeManagerModalComponent,
        CreateOrEditEmployeeOnHoldModalComponent,
        CreateOrEditEmployeeSeparationModalComponent,
        CreateOrEditEmployeeFnFPaymentModalComponent,
    ],
})
export class CreateOrEditEmployeeActionModalComponent extends AppComponentBase {
    private _service = inject(EmployeeActionsServiceProxy);
    private _personalActionsService = inject(PersonalActionsServiceProxy);
    private _personalActionReasonsService = inject(PersonalActionReasonsServiceProxy);

    readonly modal = viewChild<ModalDirective>('createOrEditModal');
    readonly orgAssignmentModal = viewChild<CreateOrEditEmployeeOrgAssignmentModalComponent>('orgAssignmentModal');
    readonly basicPayModal = viewChild<CreateOrEditEmployeeBasicPayModalComponent>('basicPayModal');
    readonly contractModal = viewChild<CreateOrEditEmployeeContractModalComponent>('contractModal');
    readonly managerModal = viewChild<CreateOrEditEmployeeManagerModalComponent>('managerModal');
    readonly onHoldModal = viewChild<CreateOrEditEmployeeOnHoldModalComponent>('onHoldModal');
    readonly separationModal = viewChild<CreateOrEditEmployeeSeparationModalComponent>('separationModal');
    readonly fnfPaymentModal = viewChild<CreateOrEditEmployeeFnFPaymentModalComponent>('fnfPaymentModal');
    readonly modalSave = output<void>();

    readonly active = signal<boolean>(false);
    readonly saving = signal<boolean>(false);
    readonly record = signal<CreateOrEditEmployeeActionDto>(new CreateOrEditEmployeeActionDto());
    readonly personalActions = signal<PersonalActionDto[]>([]);
    readonly personalActionReasons = signal<PersonalActionReasonDto[]>([]);

    /** What has been entered from the saved action; undefined until the action is saved. */
    readonly actionData = signal<EmployeeActionDataDto | undefined>(undefined);

    /** Legacy ActionReasonList: only the reasons of the chosen personal action. */
    readonly reasonsOfAction = computed(() => {
        const personalActionId = this.record().personalActionId;
        return personalActionId
            ? this.personalActionReasons().filter((reason) => reason.personalActionId === personalActionId)
            : [];
    });

    /** Legacy ShowHideActionButton: a button is enabled when the chosen personal action asks for its record. */
    readonly dataButtons = computed<ActionDataButton[]>(() => {
        const personalAction = this.personalActions().find((item) => item.id === this.record().personalActionId);
        const data = this.actionData();

        return ACTION_DATA.map((item) => {
            const enteredId = data ? (data[item.idField] as number | undefined) : undefined;
            return {
                kind: item.kind,
                label: item.label,
                required: !!personalAction && !!personalAction[item.flag],
                enteredId: enteredId ?? undefined,
                allowed: this.permission.isGranted(item.permission + (enteredId ? '.Edit' : '.Create')),
            };
        });
    });

    /** Fields changed since the action was last saved: a button saves them before opening its record. */
    private _dirty = false;

    /** The action was saved by a button, so the list behind has to be reloaded when the dialog closes. */
    private _savedWhileOpen = false;

    show(employeeId: number, id?: number): void {
        this.active.set(true);
        this.actionData.set(undefined);
        this._dirty = false;
        this._savedWhileOpen = false;

        this._personalActionsService
            .getAll(
                new GetAllPersonalActionsInput({
                    maxResultCount: 1000,
                    skipCount: 0,
                    sorting: undefined,
                    filter: undefined,
                })
            )
            .subscribe((result) => this.personalActions.set(result.items));

        this._personalActionReasonsService
            .getAll(
                new GetAllPersonalActionReasonsInput({
                    maxResultCount: 1000,
                    skipCount: 0,
                    sorting: undefined,
                    filter: undefined,
                })
            )
            .subscribe((result) => this.personalActionReasons.set(result.items));

        if (!id) {
            // Legacy AfterConstruction: the effective date starts as today.
            const record = new CreateOrEditEmployeeActionDto();
            record.employeeId = employeeId;
            record.startDate = DateTime.local().startOf('day');
            this.record.set(record);
            this.modal().show();
        } else {
            this._service.getEmployeeActionForEdit(id).subscribe((result) => {
                this.record.set(result.employeeAction);
                this.modal().show();
            });
            this.refreshActionData(id);
        }
    }

    onShown(): void {
        document.getElementById('EmployeeAction_PersonalActionId')?.focus();
    }

    save(): void {
        this.saving.set(true);
        this._service
            .createOrEdit(this.record())
            .pipe(finalize(() => this.saving.set(false)))
            .subscribe(() => {
                this.notify.info(this.l('SavedSuccessfully'));
                this._savedWhileOpen = true;
                this.close();
            });
    }

    /**
     * Legacy btnOpen…_Execute: validate and save the action, find the record already entered from it or start a
     * new one on the action's date, and show it in its own dialog.
     */
    openData(button: ActionDataButton): void {
        if (!button.required || !button.allowed || this.saving()) {
            return;
        }

        const record = this.record();
        if (record.id && !this._dirty) {
            this.loadAndOpen(record.id, button.kind);
            return;
        }

        this.saving.set(true);
        this._service
            .createOrEdit(record)
            .pipe(finalize(() => this.saving.set(false)))
            .subscribe((saved) => {
                this._savedWhileOpen = true;

                // Sent for approval: the action is not in force yet, so nothing may be built on it.
                if (saved.isPendingApproval) {
                    this.notify.info(this.l('EmployeeActionSentForApproval'));
                    this.close();
                    return;
                }

                this._dirty = false;
                this.updateField('id', saved.id, false);
                this.loadAndOpen(saved.id, button.kind);
            });
    }

    /** A record was saved in its own dialog: show it as entered. */
    onDataSaved(): void {
        const id = this.record().id;
        if (id) {
            this.refreshActionData(id);
        }
    }

    close(): void {
        this.active.set(false);
        this.modal().hide();
        if (this._savedWhileOpen) {
            this._savedWhileOpen = false;
            this.modalSave.emit();
        }
    }

    updateField(field: keyof CreateOrEditEmployeeActionDto, value: any, markDirty = true): void {
        const current = this.record();
        (current as any)[field] = value;
        const next = new CreateOrEditEmployeeActionDto();
        Object.assign(next, current);
        this.record.set(next);
        if (markDirty) {
            this._dirty = true;
        }
    }

    /** A reason belongs to one personal action, so changing the action clears a reason of another. */
    updatePersonalAction(personalActionId: number | undefined): void {
        this.updateField('personalActionId', personalActionId);

        const reason = this.personalActionReasons().find((item) => item.id === this.record().actionReasonId);
        if (reason && reason.personalActionId !== personalActionId) {
            this.updateField('actionReasonId', undefined);
        }
    }

    updateStartDate(value: string): void {
        this.updateField('startDate', value ? DateTime.fromISO(value) : (undefined as any));
    }

    private refreshActionData(id: number): void {
        this._service.getEmployeeActionData(id).subscribe((data) => this.actionData.set(data));
    }

    private loadAndOpen(id: number, kind: ActionDataKind): void {
        this._service.getEmployeeActionData(id).subscribe((data) => {
            this.actionData.set(data);

            const action: EmployeeActionContext = {
                employeeActionId: data.employeeActionId,
                startDate: data.startDate,
            };

            switch (kind) {
                case 'orgAssignment':
                    this.orgAssignmentModal().show(data.employeeId, data.orgAssignmentId, action);
                    break;
                case 'basicPay':
                    this.basicPayModal().show(data.employeeId, data.basicPayId, action);
                    break;
                case 'contract':
                    this.contractModal().show(data.employeeId, data.contractId, action);
                    break;
                case 'manager':
                    this.managerModal().show(data.employeeId, data.managerId, action);
                    break;
                case 'onHold':
                    this.onHoldModal().show(data.employeeId, data.onHoldId, action);
                    break;
                case 'separation':
                    this.separationModal().show(data.employeeId, data.separationId, action);
                    break;
                case 'fnfPayment':
                    this.fnfPaymentModal().show(data.employeeId, data.fnFPaymentId, action);
                    break;
            }
        });
    }
}
