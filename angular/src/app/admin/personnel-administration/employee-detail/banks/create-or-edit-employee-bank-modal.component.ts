import { Component, computed, inject, output, signal, viewChild } from '@angular/core';
import { AppComponentBase } from '@shared/common/app-component-base';
import {
    BankDto,
    BanksServiceProxy,
    CreateOrEditEmployeeBankDto,
    CurrenciesServiceProxy,
    CurrencyDto,
    CountriesServiceProxy,
    EmployeeBanksServiceProxy,
    EmployeesServiceProxy,
    GetAllBanksInput,
    GetAllCurrenciesInput,
    GetAllSimpleLookupsInput,
    GetEmployeeBankEmployeesInput,
    PaymentType,
    SimpleLookupDto,
} from '@shared/service-proxies/service-proxies';
import { ModalDirective } from 'ngx-bootstrap/modal';
import { finalize } from 'rxjs/operators';
import { AppBsModalDirective } from '@shared/common/appBsModal/app-bs-modal.directive';
import { FormsModule } from '@angular/forms';
import { ValidationMessagesComponent } from '@shared/utils/validation-messages.component';
import { ButtonBusyDirective } from '@shared/utils/button-busy.directive';
import { LocalizePipe } from '@shared/common/pipes/localize.pipe';
import { DateTime } from 'luxon';
import { attachEffectiveDatedPrefill } from '@app/shared/common/effective-dated/attach-effective-dated-prefill';
import { DateInputDirective } from '@shared/common/dates/date-input.directive';
import { RecordDirectlyCheckComponent } from '@app/shared/common/record-directly/record-directly-check.component';
import { SelectModule } from 'primeng/select';
import { AttachmentsComponent } from '@app/shared/common/attachments/attachments.component';
import { resolveTenantDateFormat } from '@shared/utils/tenant-date-format';

/** Legacy CurrencyService.GetDefaultCurrency, which the server's CurrencyService also uses. */
const DefaultCurrencyCode = 'KWD';

/**
 * One bank record of an employee, laid out as legacy (LHRMS) EmployeeBank_DetailView.
 *
 * <p>Opened two ways: from inside an employee's record (employee given, shown read-only) or from the Personnel
 * Administration "Bank Details" list (no employee given, chosen here from every employee, as legacy's lookup).</p>
 */
@Component({
    selector: 'createOrEditEmployeeBankModal',
    templateUrl: './create-or-edit-employee-bank-modal.component.html',
    imports: [
        AttachmentsComponent,
        RecordDirectlyCheckComponent,
        DateInputDirective,
        AppBsModalDirective,
        FormsModule,
        ValidationMessagesComponent,
        ButtonBusyDirective,
        LocalizePipe,
        SelectModule,
    ],
})
export class CreateOrEditEmployeeBankModalComponent extends AppComponentBase {
    private _service = inject(EmployeeBanksServiceProxy);
    private _banksService = inject(BanksServiceProxy);
    private _countriesService = inject(CountriesServiceProxy);
    private _currenciesService = inject(CurrenciesServiceProxy);
    private _employeesService = inject(EmployeesServiceProxy);

    readonly modal = viewChild<ModalDirective>('createOrEditModal');
    readonly modalSave = output<void>();

    readonly active = signal<boolean>(false);
    readonly saving = signal<boolean>(false);
    readonly record = signal<CreateOrEditEmployeeBankDto>(new CreateOrEditEmployeeBankDto());

    /** Adding, not editing: only a new record is filled in from the one in force on the date typed. */
    readonly isNew = signal<boolean>(false);

    constructor() {
        super();

        attachEffectiveDatedPrefill({
            recordType: 'EmployeeBank',
            record: this.record,
            isNew: this.isNew,
            keys: () => ({ EmployeeId: this.record().employeeId }),
            onPrefilled: (sourceDate) => {
                const filled = this.record() as any;
                if (filled.iBAN !== undefined) {
                    this.updateField('iban', filled.iBAN);
                }
                // The prefill writes a copy taken before the lookups landed, so the default may need setting again.
                this.applyDefaultCurrency();
                this.notify.info(this.l('PrefilledFrom', sourceDate.toFormat(resolveTenantDateFormat('date'))));
            },
        });
    }

    /** True when opened from the list, so the employee is chosen (or changed) in the dialog. */
    readonly choosesEmployee = signal<boolean>(false);
    readonly employees = signal<SimpleLookupDto[]>([]);
    readonly employeeOptions = computed(() =>
        this.employees().map((e) => ({ id: e.id, label: [e.code, e.nameEn].filter((part) => !!part).join(' - ') }))
    );

    /** "Code - Name", shown read-only: the record belongs to the employee whose page this is. */
    readonly employeeLabel = signal<string>('');

    /** Legacy rule: a Bank is required only when the salary is paid into one. */
    readonly isBankPayment = computed(() => this.record().paymentType === PaymentType.Bank);

    readonly banks = signal<BankDto[]>([]);
    readonly countries = signal<SimpleLookupDto[]>([]);
    readonly currencies = signal<CurrencyDto[]>([]);

    readonly paymentTypes = [
        { value: PaymentType.Bank, name: 'Bank' },
        { value: PaymentType.Cash, name: 'Cash' },
        { value: PaymentType.Na, name: 'Na' },
    ];

    /**
     * @param employeeId whose record this is, or undefined to choose the employee in the dialog.
     * @param id the record to edit, or omitted to add one.
     */
    show(employeeId: number | undefined, id?: number): void {
        this.isNew.set(!id);
        this.choosesEmployee.set(!employeeId);
        this.active.set(true);

        this.loadLookups();
        if (employeeId) {
            this.loadEmployeeLabel(employeeId);
        } else {
            this.loadEmployees();
        }

        if (!id) {
            // Legacy EmployeeBank.AfterConstruction: effective today, paid in the default currency.
            // Every field named, even if empty: the effective-dated prefill fills only fields the record has.
            const record = new CreateOrEditEmployeeBankDto({
                bankId: undefined,
                bankCountryId: undefined,
                accountNum: undefined,
                paymentCurrencyId: undefined,
                iban: undefined,
                bankBranch: undefined,
                payerBankId: undefined,
                // The prefill names IBAN "iBAN" (camel-cased from the entity); taken across in onPrefilled.
                iBAN: undefined,
            } as any);
            record.employeeId = employeeId;
            record.paymentType = PaymentType.Bank;
            record.startDate = DateTime.now().startOf('day');
            this.record.set(record);
            this.modal().show();
        } else {
            this._service.getEmployeeBankForEdit(id).subscribe((result) => {
                this.record.set(result.employeeBank);
                this.employees.set(
                    this.withEmployee(
                        this.employees(),
                        new SimpleLookupDto({
                            id: result.employeeBank.employeeId,
                            code: result.employeeCode,
                            nameEn: result.employeeFullNameEn,
                            nameAr: undefined,
                        })
                    )
                );
                this.modal().show();
            });
        }
    }

    /** Legacy's Employee lookup has no criteria: every employee is offered. */
    private loadEmployees(): void {
        this._service
            .getEmployeesForLookup(new GetEmployeeBankEmployeesInput({ filter: undefined }))
            .subscribe((result) => {
                const current = this.employees().find((e) => e.id === this.record().employeeId);
                this.employees.set(current ? this.withEmployee(result.items, current) : result.items);
            });
    }

    /** The record's own employee stays selectable even if the lookup has not come back yet. */
    private withEmployee(items: SimpleLookupDto[], employee: SimpleLookupDto): SimpleLookupDto[] {
        return items.some((e) => e.id === employee.id) ? items : [employee, ...items];
    }

    private loadLookups(): void {
        this._banksService
            .getAll(new GetAllBanksInput({ maxResultCount: 1000, skipCount: 0, sorting: undefined, filter: undefined }))
            .subscribe((result) => this.banks.set(result.items));

        this._countriesService
            .getAll(
                new GetAllSimpleLookupsInput({
                    maxResultCount: 1000,
                    skipCount: 0,
                    sorting: undefined,
                    filter: undefined,
                })
            )
            .subscribe((result) => this.countries.set(result.items));

        this._currenciesService
            .getAll(
                new GetAllCurrenciesInput({ maxResultCount: 1000, skipCount: 0, sorting: undefined, filter: undefined })
            )
            .subscribe((result) => {
                this.currencies.set(result.items);
                this.applyDefaultCurrency();
            });
    }

    /** Legacy EmployeeBank.AfterConstruction: a new record is paid in the default currency unless one is chosen. */
    private applyDefaultCurrency(): void {
        if (!this.isNew() || this.record().paymentCurrencyId) {
            return;
        }

        const defaultCurrency = this.currencies().find((c) => c.code === DefaultCurrencyCode);
        if (defaultCurrency) {
            this.updateField('paymentCurrencyId', defaultCurrency.id);
        }
    }

    private loadEmployeeLabel(employeeId: number): void {
        this.employeeLabel.set('');
        this._employeesService.getEmployeeForEdit(employeeId).subscribe((result) => {
            const employee = result.employee;
            const name = [employee.firstNameEn, employee.secondNameEn, employee.thirdNameEn, employee.lastNameEn]
                .filter((part) => !!part)
                .join(' ');
            this.employeeLabel.set(`${employee.code} - ${name}`);
        });
    }

    onShown(): void {
        document.getElementById(this.choosesEmployee() ? 'EmployeeBank_EmployeeId' : 'EmployeeBank_BankId')?.focus();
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

    updateField(field: keyof CreateOrEditEmployeeBankDto, value: any): void {
        const current = this.record();
        (current as any)[field] = value;
        const next = new CreateOrEditEmployeeBankDto();
        Object.assign(next, current);
        this.record.set(next);
    }

    updateDateField(field: keyof CreateOrEditEmployeeBankDto, value: string): void {
        this.updateField(field, value ? DateTime.fromISO(value) : (undefined as any));
    }
}
