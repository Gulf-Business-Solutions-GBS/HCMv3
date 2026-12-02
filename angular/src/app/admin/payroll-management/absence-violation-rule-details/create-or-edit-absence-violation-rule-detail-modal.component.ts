import { Component, inject, output, signal, viewChild } from '@angular/core';
import { AppComponentBase } from '@shared/common/app-component-base';
import {
    AbsenceViolationAction,
    AbsenceViolationRuleDetailsServiceProxy,
    AbsenceViolationRulesServiceProxy,
    CreateOrEditAbsenceViolationRuleDetailDto,
    GetActionTypeOptionsInput,
    GetAllNotificationConfigsInput,
    GetAllSimpleLookupsInput,
    NotificationConfigDto,
    NotificationConfigsServiceProxy,
    SimpleLookupDto,
} from '@shared/service-proxies/service-proxies';
import { ModalDirective } from 'ngx-bootstrap/modal';
import { finalize } from 'rxjs/operators';
import { AppBsModalDirective } from '../../../../shared/common/appBsModal/app-bs-modal.directive';
import { FormsModule } from '@angular/forms';
import { ValidationMessagesComponent } from '../../../../shared/utils/validation-messages.component';
import { ButtonBusyDirective } from '../../../../shared/utils/button-busy.directive';
import { LocalizePipe } from '@shared/common/pipes/localize.pipe';

@Component({
    selector: 'createOrEditAbsenceViolationRuleDetailModal',
    templateUrl: './create-or-edit-absence-violation-rule-detail-modal.component.html',
    imports: [AppBsModalDirective, FormsModule, ValidationMessagesComponent, ButtonBusyDirective, LocalizePipe],
})
export class CreateOrEditAbsenceViolationRuleDetailModalComponent extends AppComponentBase {
    private _absenceViolationRuleDetailsService = inject(AbsenceViolationRuleDetailsServiceProxy);
    private _absenceViolationRulesService = inject(AbsenceViolationRulesServiceProxy);
    private _notificationConfigsService = inject(NotificationConfigsServiceProxy);

    readonly modal = viewChild<ModalDirective>('createOrEditModal');
    readonly modalSave = output<void>();

    readonly active = signal<boolean>(false);
    readonly saving = signal<boolean>(false);
    readonly absenceViolationRuleDetail = signal<CreateOrEditAbsenceViolationRuleDetailDto>(
        new CreateOrEditAbsenceViolationRuleDetailDto()
    );
    readonly absenceViolationRules = signal<SimpleLookupDto[]>([]);

    /** Set when the pop-up is opened from a rule page: the step belongs to that rule and the rule picker is hidden. */
    readonly fixedRuleId = signal<number | undefined>(undefined);

    /** Absence types (Action = Leave) or disciplinary types (Action = Violation) to pick the Action Type from. */
    readonly actionTypeOptions = signal<SimpleLookupDto[]>([]);

    /** Who is told when this step fires. A step with none set takes its action and tells nobody. */
    readonly notificationConfigs = signal<NotificationConfigDto[]>([]);

    readonly actions = [
        { value: AbsenceViolationAction.Notification, name: 'Notification' },
        { value: AbsenceViolationAction.Violation, name: 'Violation' },
        { value: AbsenceViolationAction.Leave, name: 'Leave' },
    ];

    show(absenceViolationRuleDetailId?: number, absenceViolationRuleId?: number): void {
        this.fixedRuleId.set(absenceViolationRuleId);
        this.actionTypeOptions.set([]);
        this.active.set(true);

        if (!absenceViolationRuleId) {
            this._absenceViolationRulesService
                .getAll(
                    new GetAllSimpleLookupsInput({
                        maxResultCount: 1000,
                        skipCount: 0,
                        sorting: undefined,
                        filter: undefined,
                    })
                )
                .subscribe((result) => this.absenceViolationRules.set(result.items));
        }

        this._notificationConfigsService
            .getAll(
                new GetAllNotificationConfigsInput({
                    maxResultCount: 1000,
                    skipCount: 0,
                    sorting: undefined,
                    filter: undefined,
                })
            )
            .subscribe((result) => this.notificationConfigs.set(result.items));

        if (!absenceViolationRuleDetailId) {
            const detail = new CreateOrEditAbsenceViolationRuleDetailDto();
            detail.absenceViolationRuleId = absenceViolationRuleId;
            detail.action = AbsenceViolationAction.Notification;
            this.absenceViolationRuleDetail.set(detail);
            this.modal().show();
        } else {
            this._absenceViolationRuleDetailsService
                .getAbsenceViolationRuleDetailForEdit(absenceViolationRuleDetailId)
                .subscribe((result) => {
                    this.absenceViolationRuleDetail.set(result.absenceViolationRuleDetail);
                    this.loadActionTypeOptions(result.absenceViolationRuleDetail.action);
                    this.modal().show();
                });
        }
    }

    onShown(): void {
        document
            .getElementById(
                this.fixedRuleId() ? 'AbsenceViolationRuleDetail_Step' : 'AbsenceViolationRuleDetail_AbsenceViolationRuleId'
            )
            ?.focus();
    }

    save(): void {
        this.saving.set(true);
        this._absenceViolationRuleDetailsService
            .createOrEdit(this.absenceViolationRuleDetail())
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

    /** A new Action points the step at a different list (absence types or disciplinary types), so the old pick goes. */
    changeAction(action: AbsenceViolationAction): void {
        this.updateField('action', action);
        this.updateField('actionTypeId', undefined);
        this.loadActionTypeOptions(action);
    }

    /** Notification steps have no Action Type, as in LHRMS. */
    hasActionType(): boolean {
        const action = this.absenceViolationRuleDetail().action;
        return action === AbsenceViolationAction.Leave || action === AbsenceViolationAction.Violation;
    }

    updateField(field: keyof CreateOrEditAbsenceViolationRuleDetailDto, value: any): void {
        const current = this.absenceViolationRuleDetail();
        (current as any)[field] = value;
        const next = new CreateOrEditAbsenceViolationRuleDetailDto();
        Object.assign(next, current);
        this.absenceViolationRuleDetail.set(next);
    }

    private loadActionTypeOptions(action: AbsenceViolationAction | undefined): void {
        this.actionTypeOptions.set([]);
        if (action !== AbsenceViolationAction.Leave && action !== AbsenceViolationAction.Violation) {
            return;
        }

        this._absenceViolationRuleDetailsService
            .getActionTypeOptions(new GetActionTypeOptionsInput({ action }))
            .subscribe((result) => this.actionTypeOptions.set(result));
    }
}
