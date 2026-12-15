import { DecimalPipe } from '@angular/common';
import { Component, computed, inject, signal, viewChild } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { LazyLoadEvent } from 'primeng/api';
import { Paginator, PaginatorModule } from 'primeng/paginator';
import { MultiSelect } from 'primeng/multiselect';
import { Select } from 'primeng/select';
import { Table, TableModule } from 'primeng/table';
import { Tooltip } from 'primeng/tooltip';
import { finalize } from 'rxjs/operators';
import { appModuleAnimation } from '@shared/animations/routerTransition';
import { AppComponentBase } from '@shared/common/app-component-base';
import { LocalizePipe } from '@shared/common/pipes/localize.pipe';
import { SubHeaderComponent } from '@app/shared/common/sub-header/sub-header.component';
import { BusyIfDirective } from '@shared/utils/busy-if.directive';
import { LuxonFormatPipe } from '@shared/utils/luxon-format.pipe';
import { FileDownloadService } from '@shared/utils/file-download.service';
import {
    GetPayrollSheetReportInput,
    PayrollRunType,
    PayrollSheetReportRowDto,
    PayrollSheetReportServiceProxy,
} from '@shared/service-proxies/service-proxies';
import { GridReportFilterComponent } from '../shared/grid-report-filter.component';
import { injectOrgLevelCaptions } from '../shared/org-level-captions';

/**
 * One grid column. `localize` distinguishes the fixed columns (whose header is a localization key)
 * from the data-driven wage-type columns (whose header is already-resolved master data and must NOT be
 * passed through the localize pipe -- it would render as "[Basic Salary]").
 */
interface PayrollSheetColumn {
    field: string;
    header: string;
    localize: boolean;
    /** Right-aligned, shown with the report decimals and summed in the footer. */
    amount?: boolean;
    /** Centred, dd/MM/yyyy. */
    date?: boolean;
}

/**
 * Payroll Sheet analysis grid report.
 *
 * Ported legacy screen: HCM10.Web/UserControls/Reports/Analysis/PayrollReport/uscRptPayrollSheet.ascx(.cs),
 * generic branch.
 *
 * DATA-DRIVEN COLUMN SET: the sheet has ~28 fixed columns followed by one column per wage type actually
 * present in the filtered period (plus a " Days" column for leave wage types). The server returns those
 * lists alongside the rows, so the grid and the exported xlsx are driven by ONE server-side column list
 * and can never drift apart.
 *
 * As on the legacy grid: every column sorts and has a "contains" filter box, the footer sums every amount
 * column over ALL matching rows (the server does the sums), SrNo and Code stay in view while scrolling
 * sideways, and each user picks which columns to see (remembered in the browser).
 *
 * The OrgLevel columns are captioned with the tenant's Organization Unit Type names, and levels the tenant
 * has not defined are hidden (see `injectOrgLevelCaptions`); the exported xlsx does the same.
 *
 * ATYPICAL FILTER PANEL vs the reference screen (employee-contract-report): legacy's panel is
 * Payroll Area, Run Type (opens on Regular), Reason Type, Month/Year, To-Month/To-Year (only when Manage
 * Report Settings turns the period range on) and an employee-code box -- there is
 * no date range and no employee-status combo, so those are switched off on <grid-report-filter> rather
 * than by forking it.
 *
 * NOT PORTED (DevExpress/WebForms UI plumbing with no data meaning): the drill-down/drill-up stack and the
 * PDF export button.
 */
@Component({
    templateUrl: './payroll-sheet-report.component.html',
    styleUrl: './payroll-sheet-report.component.css',
    animations: [appModuleAnimation()],
    imports: [
        SubHeaderComponent,
        BusyIfDirective,
        FormsModule,
        TableModule,
        PaginatorModule,
        Select,
        MultiSelect,
        Tooltip,
        DecimalPipe,
        LuxonFormatPipe,
        GridReportFilterComponent,
        LocalizePipe,
    ],
})
export class PayrollSheetReportComponent extends AppComponentBase {
    private readonly _reportService = inject(PayrollSheetReportServiceProxy);
    private readonly _fileDownloadService = inject(FileDownloadService);

    readonly dataTable = viewChild<Table>('dataTable');
    readonly paginator = viewChild<Paginator>('paginator');

    // --- shared filter state: this screen keeps the employee-code box only ---
    readonly employeeCode = signal<string>('');

    // --- report-specific filters (legacy txtMonth/txtYear/txtMonthTo/txtYearTo/cmbRunType/...) ---
    readonly month = signal<number | undefined>(new Date().getMonth() + 1);
    readonly year = signal<number | undefined>(new Date().getFullYear());
    readonly toMonth = signal<number | undefined>(new Date().getMonth() + 1);
    readonly toYear = signal<number | undefined>(new Date().getFullYear());
    readonly payrollRunType = signal<PayrollRunType | undefined>(PayrollRunType.Regular);
    readonly payrollAreaId = signal<number | undefined>(undefined);
    readonly payrollReasonTypeId = signal<number | undefined>(undefined);

    readonly runTypeOptions = [
        { label: this.l('Regular'), value: PayrollRunType.Regular },
        { label: this.l('OffCycle'), value: PayrollRunType.OffCycle },
    ];

    readonly exporting = signal<boolean>(false);

    readonly payrollAreaOptions = signal<{ name: string; value: number }[]>([]);
    readonly reasonTypeOptions = signal<{ name: string; value: number }[]>([]);

    /** Manage Report Settings: whether the sheet may cover a range of months. */
    readonly showPeriod = signal<boolean>(false);

    /** Angular number format for the report decimals of Manage Report Settings, e.g. "1.3-3". */
    readonly amountFormat = signal<string>('1.3-3');

    /** Footer sums by column field, over every matching row. */
    readonly totals = signal<Record<string, number>>({});

    /** Filter-row text by column field. */
    readonly columnFilters = signal<Record<string, string>>({});

    /** Legacy fixed column order, mirroring the server's export list. */
    private static readonly FIXED_COLUMNS: PayrollSheetColumn[] = [
        { field: 'serialNumber', header: 'SrNo', localize: true },
        { field: 'employeeCode', header: 'Code', localize: true },
        { field: 'employeeName', header: 'Employee', localize: true },
        { field: 'payrollAreaName', header: 'PayrollArea', localize: true },
        { field: 'monthYear', header: 'MonthYear', localize: true },
        { field: 'payrollRunType', header: 'RunType', localize: true },
        { field: 'payrollReasonType', header: 'ReasonType', localize: true },
        { field: 'offCyclePaymentDate', header: 'OffCyclePaymentDate', localize: true, date: true },
        { field: 'jobTitle', header: 'JobTitle', localize: true },
        { field: 'orgLevel1', header: 'OrgLevel1', localize: true },
        { field: 'orgLevel2', header: 'OrgLevel2', localize: true },
        { field: 'orgLevel3', header: 'OrgLevel3', localize: true },
        { field: 'orgLevel4', header: 'OrgLevel4', localize: true },
        { field: 'orgLevel5', header: 'OrgLevel5', localize: true },
        { field: 'orgLevel6', header: 'OrgLevel6', localize: true },
        { field: 'orgLevel7', header: 'OrgLevel7', localize: true },
        { field: 'workLocation', header: 'WorkLocation', localize: true },
        { field: 'salaryVia', header: 'SalaryVia', localize: true },
        { field: 'currency', header: 'Currency', localize: true },
        { field: 'mosalId', header: 'MOSALID', localize: true },
        { field: 'nameOfSponsor', header: 'NameOfSponsor', localize: true },
        { field: 'ibanNumber', header: 'IBANNumber', localize: true },
        { field: 'civilId', header: 'CivilId', localize: true },
        { field: 'costCenterCode', header: 'CostCenterCode', localize: true },
        { field: 'costCenterName', header: 'CostCenter', localize: true },
        { field: 'paymentType', header: 'PaymentType', localize: true },
        { field: 'accountNo', header: 'AccountNo', localize: true },
        { field: 'payerBank', header: 'PayerBank', localize: true },
    ];

    readonly columns = signal<PayrollSheetColumn[]>(PayrollSheetReportComponent.FIXED_COLUMNS);

    /** OrgLevel1..7 are captioned with the tenant's Organization Unit Type names; undefined levels are hidden. */
    readonly orgLevels = injectOrgLevelCaptions((key, ...args) => this.l(key, ...args));
    readonly availableColumns = this.orgLevels.columns(() => this.columns());

    /** SrNo and Code stay pinned to the side, so they are always shown. */
    private static readonly PINNED = ['serialNumber', 'employeeCode'];

    /**
     * What the user HID, not what they chose to see: a wage type that appears for the first time next month
     * must show up.
     */
    readonly hiddenFields = signal<string[]>(this.readHiddenFields());

    readonly displayColumns = computed(() => {
        const hidden = new Set(this.hiddenFields());
        return this.availableColumns().filter((c) => !hidden.has(c.field));
    });

    readonly columnOptions = computed(() =>
        this.availableColumns()
            .filter((c) => !PayrollSheetReportComponent.PINNED.includes(c.field))
            .map((c) => ({ label: c.localize ? this.l(c.header) : c.header, value: c.field }))
    );

    readonly visibleFields = computed(() => {
        const hidden = new Set(this.hiddenFields());
        return this.columnOptions()
            .map((o) => o.value)
            .filter((f) => !hidden.has(f));
    });

    constructor() {
        super();

        this._reportService.getPayrollSheetFilters().subscribe((filters) => {
            this.showPeriod.set(filters.showPeriod);
            this.amountFormat.set(`1.${filters.decimalPlaces}-${filters.decimalPlaces}`);
            this.payrollAreaOptions.set((filters.payrollAreas ?? []).map((a) => ({ name: a.name, value: a.value })));
            this.reasonTypeOptions.set(
                (filters.payrollReasonTypes ?? []).map((t) => ({ name: t.name, value: t.value }))
            );
        });
    }

    // No ngOnInit fetch on purpose: the table's (onLazyLoad) fires the first getRecords().

    getRecords(event?: LazyLoadEvent): void {
        if (this.primengTableHelper.shouldResetPaging(event)) {
            this.paginator().changePage(0);
            return;
        }

        this.primengTableHelper.showLoadingIndicator();

        this._reportService
            .getPayrollSheetReport(
                this.buildInput(
                    this.primengTableHelper.getSorting(this.dataTable()),
                    this.primengTableHelper.getMaxResultCount(this.paginator(), event),
                    this.primengTableHelper.getSkipCount(this.paginator(), event)
                )
            )
            .pipe(finalize(() => this.primengTableHelper.hideLoadingIndicator()))
            .subscribe((result) => {
                const basicPay = result.actualBasicPayColumns || [];
                const earningDeduction = result.earningDeductionColumns || [];
                const leaveDays = result.leaveDaysColumns || [];

                this.columns.set(this.buildColumns(basicPay, earningDeduction, leaveDays));

                this.totals.set(result.totals ?? {});

                this.primengTableHelper.totalRecordsCount.set(result.totalCount);
                this.primengTableHelper.records.set(
                    (result.items || []).map((item) => this.flatten(item, basicPay, earningDeduction, leaveDays))
                );
                this.primengTableHelper.hideLoadingIndicator();
            });
    }

    /** Get Data, or a changed column filter: the result is a new list, so it opens on its first page. */
    reloadPage(): void {
        const paginator = this.paginator();
        if (paginator.getPageCount() > 0) {
            paginator.changePage(0);
            return;
        }

        // The paginator of an empty list ignores changePage.
        const rows = paginator.rows || this.primengTableHelper.defaultRecordsCountPerPage;
        this.getRecords({ first: 0, rows } as LazyLoadEvent);
    }

    setColumnFilter(field: string, text: string): void {
        const value = text.trim();
        if ((this.columnFilters()[field] ?? '') === value) {
            return;
        }

        this.columnFilters.update((filters) => {
            const next = { ...filters };
            if (value) {
                next[field] = value;
            } else {
                delete next[field];
            }
            return next;
        });
        this.reloadPage();
    }

    setVisibleFields(fields: string[]): void {
        const visible = new Set(fields);
        const offered = this.columnOptions().map((o) => o.value);

        // A hidden wage type that is not in this month's sheet stays hidden.
        const hidden = [
            ...this.hiddenFields().filter((f) => !offered.includes(f)),
            ...offered.filter((f) => !visible.has(f)),
        ];
        this.hiddenFields.set(hidden);

        // A filter on a column that is no longer shown would narrow the sheet with nothing to show for it.
        const filters = this.columnFilters();
        const kept = Object.keys(filters).filter((f) => !hidden.includes(f));
        if (kept.length !== Object.keys(filters).length) {
            this.columnFilters.set(Object.fromEntries(kept.map((f) => [f, filters[f]])));
            this.reloadPage();
        }

        try {
            localStorage.setItem(this.hiddenFieldsKey, JSON.stringify(hidden));
        } catch {
            // The choice then lasts until the screen is left.
        }
    }

    private get hiddenFieldsKey(): string {
        return `payrollSheet.hiddenColumns.${this.appSession.tenantId ?? 0}.${this.appSession.userId}`;
    }

    private readHiddenFields(): string[] {
        try {
            const stored = JSON.parse(localStorage.getItem(this.hiddenFieldsKey) ?? '[]');
            return Array.isArray(stored) ? stored.filter((f) => typeof f === 'string') : [];
        } catch {
            return [];
        }
    }

    /**
     * Export honours the CURRENT FILTERS and returns EVERY matching row, not just the visible page.
     */
    exportToExcel(): void {
        this.exporting.set(true);

        this._reportService
            .getPayrollSheetReportToExcel(
                this.buildInput(
                    this.primengTableHelper.getSorting(this.dataTable()),
                    this.paginator()?.rows || this.primengTableHelper.defaultRecordsCountPerPage,
                    0
                )
            )
            .pipe(finalize(() => this.exporting.set(false)))
            .subscribe((result) => {
                this._fileDownloadService.downloadTempFile(result);
            });
    }

    /**
     * Legacy column order: the fixed columns, then the "Act ..." basic-pay columns, then Total Salary and
     * Working Days, then per wage type its " Days" column (leave wage types only, BEFORE the amount --
     * legacy line 2841) and its amount column, and finally Difference.
     */
    private buildColumns(basicPay: string[], earningDeduction: string[], leaveDays: string[]): PayrollSheetColumn[] {
        const columns: PayrollSheetColumn[] = [...PayrollSheetReportComponent.FIXED_COLUMNS];

        for (const name of basicPay) {
            columns.push({ field: 'act::' + name, header: 'Act ' + name, localize: false, amount: true });
        }

        columns.push({ field: 'totalSalary', header: 'TotalSalary', localize: true, amount: true });
        columns.push({ field: 'workingDays', header: 'WorkingDays', localize: true, amount: true });

        for (const name of earningDeduction) {
            if (leaveDays.indexOf(name) !== -1) {
                columns.push({ field: 'days::' + name, header: name + ' Days', localize: false, amount: true });
            }
            columns.push({ field: 'amt::' + name, header: name, localize: false, amount: true });
        }

        columns.push({ field: 'difference', header: 'Difference', localize: true, amount: true });

        return columns;
    }

    /** Flattens the row's dictionaries into the prefixed field names buildColumns declared. */
    private flatten(
        row: PayrollSheetReportRowDto,
        basicPay: string[],
        earningDeduction: string[],
        leaveDays: string[]
    ): Record<string, unknown> {
        const flat: Record<string, unknown> = { ...(row as unknown as Record<string, unknown>) };

        // A regular run has no off-cycle payment date: it arrives as 01/01/0001.
        if (!row.offCyclePaymentDate || row.offCyclePaymentDate.year < 1900) {
            flat['offCyclePaymentDate'] = undefined;
        }

        for (const name of basicPay) {
            flat['act::' + name] = row.actualBasicPayAmounts?.[name] ?? 0;
        }

        for (const name of earningDeduction) {
            if (leaveDays.indexOf(name) !== -1) {
                flat['days::' + name] = row.wageDays?.[name] ?? 0;
            }
            flat['amt::' + name] = row.wageAmounts?.[name] ?? 0;
        }

        return flat;
    }

    private buildInput(sorting: string, maxResultCount: number, skipCount: number): GetPayrollSheetReportInput {
        return new GetPayrollSheetReportInput({
            // Present-but-undefined on purpose: NSwag types these as `T | undefined`, not optional, so
            // they must still be listed even though this screen has no date range and no status combo.
            fromDate: undefined,
            toDate: undefined,
            employeeCode: this.employeeCode(),
            employeeStatus: undefined,
            month: this.month(),
            year: this.year(),
            toMonth: this.showPeriod() ? this.toMonth() : undefined,
            toYear: this.showPeriod() ? this.toYear() : undefined,
            payrollRunType: this.payrollRunType(),
            payrollReasonTypeId: this.payrollReasonTypeId(),
            payrollAreaId: this.payrollAreaId(),
            columnFilters: this.columnFilters(),
            includeTotals: true,
            sorting: sorting,
            maxResultCount: maxResultCount,
            skipCount: skipCount,
        });
    }
}
