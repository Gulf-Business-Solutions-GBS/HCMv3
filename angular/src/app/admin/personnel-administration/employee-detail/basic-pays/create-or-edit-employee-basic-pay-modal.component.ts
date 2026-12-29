import { Component, computed, effect, inject, output, signal, untracked, viewChild } from '@angular/core';
import { EmployeeActionContext } from '../actions/employee-action-context';
import { FormsModule } from '@angular/forms';
import { AppComponentBase } from '@shared/common/app-component-base';
import {
    BasicPayWageTypeLookupDto,
    CreateOrEditEmployeeBasicPayDto,
    CurrenciesServiceProxy,
    CurrencyDto,
    EmployeeBasicPayDetailsServiceProxy,
    EmployeeBasicPayLineDto,
    EmployeeBasicPaysServiceProxy,
    GetAllCurrenciesInput,
    GetSelectableBasicPayWageTypesInput,
    PayInterval,
    PayType,
} from '@shared/service-proxies/service-proxies';
import { ModalDirective } from 'ngx-bootstrap/modal';
import { forkJoin, of } from 'rxjs';
import { finalize, map } from 'rxjs/operators';
import { AppBsModalDirective } from '@shared/common/appBsModal/app-bs-modal.directive';
import { ButtonBusyDirective } from '@shared/utils/button-busy.directive';
import { LocalizePipe } from '@shared/common/pipes/localize.pipe';
import { EmployeeBasicPayFormComponent } from './employee-basic-pay-form.component';
import { attachEffectiveDatedPrefill } from '@app/shared/common/effective-dated/attach-effective-dated-prefill';
import { resolveTenantDateFormat } from '@shared/utils/tenant-date-format';

/** A Basic Pay Detail line being edited; the key identifies it on screen, as a new line has no id yet. */
interface BasicPayLineRow {
    key: number;
    id?: number;
    wageTypeId?: number;
    amount?: number;
    currencyId?: number;
}

/**
 * One basic pay with its Basic Pay Detail lines, added or edited together and saved in one go, as in the
 * legacy HRMS. Opens read-only for a user who may see the basic pay but not edit it.
 */
@Component({
    selector: 'createOrEditEmployeeBasicPayModal',
    templateUrl: './create-or-edit-employee-basic-pay-modal.component.html',
    imports: [AppBsModalDirective, FormsModule, ButtonBusyDirective, LocalizePipe, EmployeeBasicPayFormComponent],
})
export class CreateOrEditEmployeeBasicPayModalComponent extends AppComponentBase {
    private _service = inject(EmployeeBasicPaysServiceProxy);
    private _detailsService = inject(EmployeeBasicPayDetailsServiceProxy);
    private _currenciesService = inject(CurrenciesServiceProxy);

    readonly modal = viewChild<ModalDirective>('createOrEditModal');
    readonly modalSave = output<void>();

    readonly active = signal<boolean>(false);
    readonly loading = signal<boolean>(false);
    readonly saving = signal<boolean>(false);
    readonly employeeId = signal<number | undefined>(undefined);
    readonly record = signal<CreateOrEditEmployeeBasicPayDto>(new CreateOrEditEmployeeBasicPayDto());

    /** Adding, not editing: only a new record is filled in from the one in force on the date typed. */
    readonly isNew = signal<boolean>(false);

    readonly lines = signal<BasicPayLineRow[]>([]);
    readonly wageTypes = signal<BasicPayWageTypeLookupDto[]>([]);
    readonly currencies = signal<CurrencyDto[]>([]);

    /** On an existing basic pay, only when the server sent its lines: saving an empty list would delete them. */
    readonly showLines = computed(() => this.canSeeLines && (this.isNew() || !!this.record().details));

    /** Follows the lines as they are typed; blank for a user who may not see them. */
    readonly totalAmount = computed(() =>
        this.showLines()
            ? Math.round(this.lines().reduce((total, line) => total + (line.amount || 0), 0) * 1000) / 1000
            : undefined
    );

    readonly canEdit = this.permission.isGranted('Pages.PersonnelAdministration.EmployeeBasicPays.Edit');
    readonly canSeeLines = this.permission.isGranted('Pages.PersonnelAdministration.EmployeeBasicPayDetails');
    readonly canAddLines = this.permission.isGranted('Pages.PersonnelAdministration.EmployeeBasicPayDetails.Create');
    readonly canEditLines = this.permission.isGranted('Pages.PersonnelAdministration.EmployeeBasicPayDetails.Edit');
    readonly canDeleteLines = this.permission.isGranted('Pages.PersonnelAdministration.EmployeeBasicPayDetails.Delete');

    readonly readOnly = computed(() => !this.isNew() && !this.canEdit);

    private _defaultCurrencyId: number | undefined;
    private _nextKey = 1;

    constructor() {
        super();

        attachEffectiveDatedPrefill({
            recordType: 'EmployeeBasicPay',
            record: this.record,
            isNew: this.isNew,
            keys: () => ({ EmployeeId: this.employeeId() }),
            onPrefilled: (sourceDate) => this.notify.info(this.l('PrefilledFrom', sourceDate.toFormat(resolveTenantDateFormat('date')))),
        });

        // Legacy EmpWageType: once the employee and effective date are known, only the wage types the employee's
        // sub group allows on that date are offered. A wage type already on a line stays in the list.
        let lastNarrowed: string | null = null;
        effect(() => {
            const employeeId = this.employeeId();
            const startDate = this.record().startDate;
            if (!this.active() || !this.canSeeLines || !employeeId || !startDate || !startDate.isValid) {
                lastNarrowed = null;
                return;
            }

            const stamp = employeeId + '|' + startDate.toISODate();
            if (stamp === lastNarrowed) {
                return;
            }
            lastNarrowed = stamp;

            untracked(() => {
                this._detailsService
                    .getSelectableWageTypes(
                        new GetSelectableBasicPayWageTypesInput({ currentWageTypeId: undefined, employeeId, startDate })
                    )
                    .subscribe((selectable) => {
                        const known = this.wageTypes();
                        const onLines = this.lines()
                            .map((line) => known.find((type) => type.id === line.wageTypeId))
                            .filter((type) => !!type && !selectable.some((s) => s.id === type.id));
                        this.wageTypes.set([...selectable, ...onLines]);
                    });
            });
        });
    }

    /** Opens only once the record and its dropdown lists have all arrived, so no field shows blank meanwhile. */
    /** `action` is given when opened from an Employee Action: a new basic pay is linked to it and starts on its date. */
    show(employeeId: number, id?: number, action?: EmployeeActionContext): void {
        if (this.loading()) {
            return;
        }

        this.loading.set(true);
        forkJoin({
            record: id
                ? this._service.getEmployeeBasicPayForEdit(id).pipe(map((result) => result.employeeBasicPay))
                : of(this.newRecord(employeeId, action)),
            lookups: this.canSeeLines ? this.loadLineLookups() : of(undefined),
        })
            .pipe(finalize(() => this.loading.set(false)))
            .subscribe(({ record, lookups }) => {
                const details = record.details ?? [];

                this.employeeId.set(employeeId);
                this.isNew.set(!id);
                this.record.set(record);
                this.lines.set(
                    details.map((line) => ({
                        key: this._nextKey++,
                        id: line.id,
                        wageTypeId: line.wageTypeId,
                        amount: line.amount,
                        currencyId: line.currencyId,
                    }))
                );

                if (lookups) {
                    this.wageTypes.set(this.withSavedWageTypes(lookups.wageTypes, details));
                    this.currencies.set(lookups.currencies);
                    this._defaultCurrencyId = lookups.defaultCurrencyId ?? undefined;
                }

                this.active.set(true);
                this.modal().show();
            });
    }

    onShown(): void {
        document.getElementById('EmployeeBasicPay_StartDate')?.focus();
    }

    canEditLine(line: BasicPayLineRow): boolean {
        return !this.readOnly() && (!line.id || this.canEditLines);
    }

    /** A line not saved yet can always be taken out again. */
    canRemoveLine(line: BasicPayLineRow): boolean {
        return !this.readOnly() && (!line.id || this.canDeleteLines);
    }

    addLine(): void {
        this.lines.update((lines) => [
            ...lines,
            { key: this._nextKey++, amount: undefined, currencyId: this._defaultCurrencyId },
        ]);
    }

    updateLine(key: number, changes: Partial<BasicPayLineRow>): void {
        this.lines.update((lines) => lines.map((line) => (line.key === key ? { ...line, ...changes } : line)));
    }

    removeLine(key: number): void {
        this.lines.update((lines) => lines.filter((line) => line.key !== key));
    }

    save(): void {
        if (this.readOnly() || this.saving()) {
            return;
        }

        const input = new CreateOrEditEmployeeBasicPayDto(this.record());
        // Left out, not empty, for a user who may not see the lines, so the server leaves them as they are.
        input.details = this.showLines()
            ? this.lines().map(
                  (line) =>
                      new EmployeeBasicPayLineDto({
                          id: line.id,
                          wageTypeId: line.wageTypeId,
                          wageTypeName: undefined,
                          amount: line.amount,
                          currencyId: line.currencyId,
                      })
              )
            : undefined;

        this.saving.set(true);
        this._service
            .createOrEdit(input)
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

    private newRecord(employeeId: number, action?: EmployeeActionContext): CreateOrEditEmployeeBasicPayDto {
        const record = new CreateOrEditEmployeeBasicPayDto();
        record.employeeId = employeeId;
        if (action) {
            record.employeeActionId = action.employeeActionId;
            record.startDate = action.startDate;
        }
        record.payType = PayType.Regular;
        record.payInterval = PayInterval.Monthly;
        return record;
    }

    private loadLineLookups() {
        return forkJoin({
            wageTypes: this._detailsService.getSelectableWageTypes(
                new GetSelectableBasicPayWageTypesInput({
                    currentWageTypeId: undefined,
                    employeeId: undefined,
                    startDate: undefined,
                })
            ),
            currencies: this._currenciesService
                .getAll(
                    new GetAllCurrenciesInput({
                        maxResultCount: 1000,
                        skipCount: 0,
                        sorting: undefined,
                        filter: undefined,
                    })
                )
                .pipe(map((result) => result.items)),
            defaultCurrencyId: this._detailsService.getDefaultCurrencyId(),
        });
    }

    /** Keeps a saved line's wage type in the list even if it can no longer be picked, so it does not show blank. */
    private withSavedWageTypes(
        selectable: BasicPayWageTypeLookupDto[],
        details: EmployeeBasicPayLineDto[]
    ): BasicPayWageTypeLookupDto[] {
        const missing = details
            .filter((line) => !selectable.some((type) => type.id === line.wageTypeId))
            .map(
                (line) =>
                    new BasicPayWageTypeLookupDto({
                        id: line.wageTypeId,
                        code: undefined,
                        nameEn: line.wageTypeName,
                        nameAr: undefined,
                    })
            );
        return [...selectable, ...missing];
    }
}
