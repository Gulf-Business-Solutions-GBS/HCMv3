using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Abp.Application.Services.Dto;
using Abp.Authorization;
using Abp.Domain.Repositories;
using Abp.Linq.Extensions;
using Abp.UI;
using HCMv3.Authorization;
using HCMv3.Dto;
using HCMv3.GridReports.Employees;
using HCMv3.GridReports.Exporting;
using HCMv3.GridReports.PayrollReport.Dto;
using HCMv3.PayrollManagement;
using HCMv3.PersonnelAdministration;
using HCMv3.SystemSecurity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HCMv3.GridReports.PayrollReport;

/// <summary>
/// Payroll Sheet grid report -- port of legacy
/// <c>HCM10.Web/UserControls/Reports/Analysis/PayrollReport/uscRptPayrollSheet.ascx(.cs)</c>,
/// <c>Table1()</c>'s generic ("For ALL") branch, lines 2675-3348.
///
/// SCOPE: legacy <c>Table1()</c> is seven sheets in one method, switched on
/// <c>ManagePayrollSettings.ClientId</c> ("004", "007", "008", "019", "024", "026", else). Only the
/// <c>else</c> branch -- the sheet every client without a fork gets -- is ported here; see
/// <see cref="PayrollSheetReportRowDto"/> remarks for why the six customer forks are separate work.
///
/// SHAPE: one row per (employee, month-end period), with a DATA-DRIVEN column set -- one
/// <c>"Act {wage type}"</c> column per basic-pay wage type and one column (plus an optional
/// <c>"{wage type} Days"</c>) per earning/deduction wage type present in the filtered registers
/// (lines 2830-2846). The column lists travel with the rows in
/// <see cref="PayrollSheetReportOutput"/>.
///
/// MONTH RANGE: <c>ManageReportSettings.ShowPeriodInPayrollSheet</c> decides whether the TO Month/Year
/// half of the panel counts at all; when it does, <c>PeriodMonthLimitInPayrollSheet</c> caps the range
/// (lines 541-559).
///
/// TOTALS, FILTER ROW AND SORTING: legacy's grid summed every amount column in its footer, filtered per
/// column and sorted on any column. Most columns are not in the database query (they are stamped on
/// afterwards), so the whole sheet is built first and filtered, totalled, sorted and paged in memory -- one
/// row per employee and month, which the export always loaded in full anyway.
///
/// NOT PORTED -- DevExpress/WebForms plumbing with no data meaning: the (single-level, therefore dead)
/// drill-down stack, the callback-panel state machine and the PDF export button. The column chooser lives
/// in the Angular screen.
/// </summary>
[AbpAuthorize(AppPermissions.Pages_Reports_Analysis_PayrollSheet)]
public class PayrollSheetReportAppService : GridReportAppServiceBase, IPayrollSheetReportAppService
{
    /// <summary>Legacy line 2891: "WorkingDays" is the <c>Number</c> of the basic-salary line.</summary>
    private const string BasicSalaryWageTypeCode = "1000";

    /// <summary>
    /// Legacy line 2848: <c>string netPay = dt.Columns.Contains("Net Pay") ? "Net Pay" : "";</c> -- the
    /// Difference column is driven by a wage type whose NAME is literally this.
    /// </summary>
    private const string NetPayColumnName = "Net Pay";

    /// <summary>Legacy line 2926: the fallback when the employee is not paid through a bank.</summary>
    private const string ChequeSalaryVia = "Cheque";

    private readonly IRepository<SalaryRegister> _salaryRegisterRepository;
    private readonly IRepository<SalaryRegisterDetail> _salaryRegisterDetailRepository;
    private readonly IRepository<EmployeeOrgAssignment> _orgAssignmentRepository;
    private readonly IRepository<EmployeeBasicPay> _basicPayRepository;
    private readonly IRepository<EmployeeBasicPayDetail> _basicPayDetailRepository;
    private readonly IRepository<EmployeeBank> _employeeBankRepository;
    private readonly IRepository<EmployeeSponsor> _employeeSponsorRepository;
    private readonly IRepository<AbsenceType> _absenceTypeRepository;
    private readonly IRepository<PayrollArea> _payrollAreaRepository;
    private readonly IRepository<PayrollReasonType> _payrollReasonTypeRepository;
    private readonly EmployeeOrgLevelNameResolver _orgLevelNameResolver;
    private readonly IGridReportOrgLevelsAppService _orgLevels;

    public PayrollSheetReportAppService(
        IRepository<SalaryRegister> salaryRegisterRepository,
        IRepository<SalaryRegisterDetail> salaryRegisterDetailRepository,
        IRepository<EmployeeOrgAssignment> orgAssignmentRepository,
        IRepository<EmployeeBasicPay> basicPayRepository,
        IRepository<EmployeeBasicPayDetail> basicPayDetailRepository,
        IRepository<EmployeeBank> employeeBankRepository,
        IRepository<EmployeeSponsor> employeeSponsorRepository,
        IRepository<AbsenceType> absenceTypeRepository,
        IRepository<PayrollArea> payrollAreaRepository,
        IRepository<PayrollReasonType> payrollReasonTypeRepository,
        EmployeeOrgLevelNameResolver orgLevelNameResolver,
        IGridReportOrgLevelsAppService orgLevels)
    {
        _salaryRegisterRepository = salaryRegisterRepository;
        _salaryRegisterDetailRepository = salaryRegisterDetailRepository;
        _orgAssignmentRepository = orgAssignmentRepository;
        _basicPayRepository = basicPayRepository;
        _basicPayDetailRepository = basicPayDetailRepository;
        _employeeBankRepository = employeeBankRepository;
        _employeeSponsorRepository = employeeSponsorRepository;
        _absenceTypeRepository = absenceTypeRepository;
        _payrollAreaRepository = payrollAreaRepository;
        _payrollReasonTypeRepository = payrollReasonTypeRepository;
        _orgLevelNameResolver = orgLevelNameResolver;
        _orgLevels = orgLevels;
    }

    protected override string LegacyScreenName => "uscRptPayrollSheet";

    protected override string ScreenCaption => "Payroll Sheet";

    public async Task<PayrollSheetFiltersDto> GetPayrollSheetFilters()
    {
        var useArabicNames = UseArabicNames;
        var reportSettings = await SysSettingsAccessor.GetReportSettingsAsync();

        return new PayrollSheetFiltersDto
        {
            ShowPeriod = reportSettings?.ShowPeriodInPayrollSheet == true,
            DecimalPlaces = ResolveDecimalPlaces(reportSettings?.DecimalInReports ?? 0),
            PayrollAreas = await _payrollAreaRepository.GetAll()
                .OrderBy(a => a.Name)
                .Select(a => new NameValueDto<int> { Name = a.Name, Value = a.Id })
                .ToListAsync(),
            PayrollReasonTypes = await _payrollReasonTypeRepository.GetAll()
                .OrderBy(t => t.NameEn)
                .Select(t => new NameValueDto<int>
                {
                    Name = useArabicNames ? (t.NameAr ?? t.NameEn) : t.NameEn,
                    Value = t.Id
                })
                .ToListAsync()
        };
    }

    [HttpPost]
    public async Task<PayrollSheetReportOutput> GetPayrollSheetReport(GetPayrollSheetReportInput input)
    {
        input.Normalize();

        var periods = await ResolvePeriodsAsync(input);
        var sheet = await BuildSheetAsync(input, periods);

        await WriteExecutionLogAsync(
            ExecutionLogAction.VIEW,
            BuildPayrollSheetParameterString(input, periods),
            sheet.Rows.Count);

        return new PayrollSheetReportOutput
        {
            TotalCount = sheet.Rows.Count,
            Items = sheet.Rows.Skip(input.SkipCount).Take(input.MaxResultCount).ToList(),
            ActualBasicPayColumns = sheet.ColumnSet.ActualBasicPayColumns,
            EarningDeductionColumns = sheet.ColumnSet.EarningDeductionColumns,
            LeaveDaysColumns = sheet.ColumnSet.LeaveDaysColumns,
            Totals = sheet.Totals
        };
    }

    [HttpPost]
    public async Task<FileDto> GetPayrollSheetReportToExcel(GetPayrollSheetReportInput input)
    {
        input.Normalize();

        var periods = await ResolvePeriodsAsync(input);

        // Deliberately not paged: the legacy ASPxGridViewExporter exported the entire filtered data set,
        // so exporting only the current page would be silent data loss.
        var sheet = await BuildSheetAsync(input, periods);
        var captions = (await _orgLevels.GetOrgLevelCaptions()).Items.ToDictionary(c => c.Level, c => c.Caption);

        // Exported in the grid's own shape: the tenant's names over the org levels it uses, and the grid
        // footer as the last row.
        var columns = sheet.Columns
            .Where(c => c.OrgLevel == null || captions.ContainsKey(c.OrgLevel.Value))
            .ToList();
        var lines = sheet.Rows.Select(row => new ExportLine(row, null)).ToList();
        if (input.IncludeTotals && lines.Count > 0)
        {
            lines.Add(new ExportLine(null, sheet.Totals));
        }

        var countText = L("Count") + ": " + sheet.Rows.Count;

        return await ExportToFileAsync(
            "PayrollSheet.xlsx",
            lines,
            columns.Select(c => c.ToExportColumn(captions, countText)).ToList(),
            BuildPayrollSheetParameterString(input, periods));
    }

    /// <summary>
    /// The whole sheet for the given filters: every row with every column filled, narrowed by the column
    /// filters, totalled and sorted. The grid pages it, the export writes it -- one path, so the two cannot
    /// disagree.
    /// </summary>
    private async Task<PayrollSheet> BuildSheetAsync(GetPayrollSheetReportInput input, List<DateTime> periods)
    {
        var rows = (await (await BuildQueryAsync(input, periods)).ToListAsync())
            .OrderBy(r => r.Period)
            .ThenBy(r => r.EmployeeCode, StringComparer.OrdinalIgnoreCase)
            .ThenBy(r => r.Id)
            .ToList();

        var columnSet = await StampDerivedValuesAsync(rows, input, periods);
        var columns = GetColumns(columnSet);
        var reportSettings = await SysSettingsAccessor.GetReportSettingsAsync();

        rows = ApplyColumnFilters(
            rows,
            columns,
            input.ColumnFilters,
            ResolveDecimalPlaces(reportSettings?.DecimalInReports ?? 0));

        return new PayrollSheet
        {
            ColumnSet = columnSet,
            Columns = columns,
            Totals = columns
                .Where(c => c.IsAmount)
                .ToDictionary(c => c.Field, c => rows.Sum(r => (double)c.Value(r))),
            Rows = Sort(rows, columns, input.Sorting)
        };
    }

    private static int ResolveDecimalPlaces(int decimalInReports)
    {
        return decimalInReports <= 0 ? IGridReportExcelExporter.DefaultDecimalPlaces : decimalInReports;
    }

    /// <summary>
    /// Legacy's filter row: keeps the rows whose displayed text contains the given text, whatever its case.
    /// An amount matches with or without its thousands separators.
    /// </summary>
    private static List<PayrollSheetReportRowDto> ApplyColumnFilters(
        List<PayrollSheetReportRowDto> rows,
        List<SheetColumn> columns,
        Dictionary<string, string> filters,
        int decimalPlaces)
    {
        foreach (var filter in filters ?? new Dictionary<string, string>())
        {
            var column = FindColumn(columns, filter.Key);
            var text = filter.Value?.Trim();
            if (column == null || string.IsNullOrEmpty(text))
            {
                continue;
            }

            rows = rows.Where(r => DisplayTexts(column.Value(r), decimalPlaces)
                .Any(t => t.Contains(text, StringComparison.OrdinalIgnoreCase))).ToList();
        }

        return rows;
    }

    private static IEnumerable<string> DisplayTexts(object value, int decimalPlaces)
    {
        switch (value)
        {
            case null:
                yield break;
            case double amount:
                var text = amount.ToString("N" + decimalPlaces, CultureInfo.InvariantCulture);
                yield return text;
                yield return text.Replace(",", "");
                break;
            case DateTime date:
                yield return date.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
                break;
            default:
                yield return Convert.ToString(value, CultureInfo.InvariantCulture);
                break;
        }
    }

    /// <summary>
    /// Sorts by any column(s) of the sheet. A wage type name may hold spaces and commas ("amt::Loan, Car DESC"),
    /// so the sorting text is split on its ASC/DESC words rather than on commas.
    /// </summary>
    private static List<PayrollSheetReportRowDto> Sort(
        List<PayrollSheetReportRowDto> rows,
        List<SheetColumn> columns,
        string sorting)
    {
        IOrderedEnumerable<PayrollSheetReportRowDto> sorted = null;

        foreach (Match part in Regex.Matches(sorting, @"\s*(.+?)\s+(ASC|DESC)\s*(?:,|$)", RegexOptions.IgnoreCase))
        {
            var descending = part.Groups[2].Value.Equals("DESC", StringComparison.OrdinalIgnoreCase);
            var field = part.Groups[1].Value;
            var column = FindColumn(columns, field);

            // The month column shows text ("AUG-2026") but sorts as a date.
            Func<PayrollSheetReportRowDto, object> key =
                field.Equals("period", StringComparison.OrdinalIgnoreCase)
                || field.Equals("monthYear", StringComparison.OrdinalIgnoreCase)
                    ? r => r.Period
                    : column?.Value;
            if (key == null)
            {
                continue;
            }

            sorted = sorted == null
                ? (descending ? rows.OrderByDescending(key, CellComparer) : rows.OrderBy(key, CellComparer))
                : (descending ? sorted.ThenByDescending(key, CellComparer) : sorted.ThenBy(key, CellComparer));
        }

        return sorted?.ThenBy(r => r.SerialNumber).ToList() ?? rows;
    }

    /// <summary>Blank cells first, text whatever its case, everything else by value.</summary>
    private static readonly IComparer<object> CellComparer = Comparer<object>.Create((a, b) =>
        a is string x && b is string y
            ? string.Compare(x, y, StringComparison.OrdinalIgnoreCase)
            : Comparer<object>.Default.Compare(a, b));

    private static SheetColumn FindColumn(List<SheetColumn> columns, string field)
    {
        return columns.FirstOrDefault(c => c.Field.Equals(field, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Single source of truth for filtering, shared by the paged read and the export -- this is what
    /// guarantees the export honours exactly the same filters as the grid. Ports the filter block legacy
    /// repeated inside its month loop (lines 2851-2882).
    ///
    /// Only the columns a SQL projection can produce are selected here; everything else (the org, bank,
    /// sponsor, basic-pay and per-wage-type columns) is stamped on afterwards by
    /// <see cref="StampDerivedValuesAsync"/>, which both entry points also call.
    /// </summary>
    private async Task<IQueryable<PayrollSheetReportRowDto>> BuildQueryAsync(
        GetPayrollSheetReportInput input,
        List<DateTime> periods)
    {
        var employeeCodes = input.ResolveEmployeeCodes();
        var rlsEmployeeIds = await GetRlsEmployeeIdsAsync();
        var useArabicNames = UseArabicNames;

        var query = ApplyFilters(_salaryRegisterDetailRepository.GetAll(), input, periods, employeeCodes)
            // Legacy ApplyRowLevelSecurity (line 2882) -- an empty RLS list means "no restriction".
            .WhereIf(rlsEmployeeIds.Count > 0, d => rlsEmployeeIds.Contains(d.SalaryRegister.EmployeeId));

        // Legacy lines 2884-2895: group by employee inside each period.
        return query
            .GroupBy(d => new
            {
                d.SalaryRegister.EmployeeId,
                d.SalaryRegister.Employee.Code,
                d.SalaryRegister.Employee.FullNameEn,
                d.SalaryRegister.Employee.FullNameAr,
                d.SalaryRegister.Employee.CivilID,
                d.SalaryRegister.ForPeriod
            })
            .Select(g => new PayrollSheetReportRowDto
            {
                // Legacy "Oid" column (line 2859): the EMPLOYEE id, not the register id.
                Id = g.Key.EmployeeId,
                EmployeeCode = g.Key.Code,
                EmployeeName = useArabicNames ? g.Key.FullNameAr : g.Key.FullNameEn,
                CivilId = g.Key.CivilID,
                Period = g.Key.ForPeriod,
                // Legacy line 2891: the Number of the wage type 1000 line.
                WorkingDays = g.Max(d => d.WageType.Code == BasicSalaryWageTypeCode ? d.Number : 0)
            });
    }

    /// <summary>
    /// The filter block itself, factored out because <see cref="StampDerivedValuesAsync"/> has to re-apply
    /// exactly the same predicates when it re-reads the registers and the wage-type column list.
    /// Ports legacy lines 2853-2882.
    /// </summary>
    private IQueryable<SalaryRegisterDetail> ApplyFilters(
        IQueryable<SalaryRegisterDetail> query,
        GetPayrollSheetReportInput input,
        List<DateTime> periods,
        List<string> employeeCodes)
    {
        var payrollRunType = input.PayrollRunType;
        var reasonTypeId = input.PayrollReasonTypeId;
        var payrollAreaId = input.PayrollAreaId;

        return query
            // Legacy lines 2676-2677 / 2853-2854: the register's period must be one of the requested
            // months AND the run must be an in-period one (ForPeriod == InPeriod), i.e. never a retro run.
            .Where(d => periods.Contains(d.SalaryRegister.ForPeriod)
                        && d.SalaryRegister.ForPeriod == d.SalaryRegister.InPeriod)
            // Legacy lines 2856-2861.
            .WhereIf(payrollRunType.HasValue, d => d.SalaryRegister.PayrollRunType == payrollRunType.Value)
            // Legacy lines 2863-2869.
            .WhereIf(reasonTypeId.HasValue, d => d.SalaryRegister.PayrollReasonTypeId == reasonTypeId.Value)
            // Legacy lines 2871-2879: the employee must have an org assignment current AS OF THE ROW'S
            // PERIOD on the selected payroll area.
            .WhereIf(payrollAreaId.HasValue, d => _orgAssignmentRepository.GetAll().Any(
                o => o.EmployeeId == d.SalaryRegister.EmployeeId
                     && o.StartDate <= d.SalaryRegister.ForPeriod
                     && o.EndDate >= d.SalaryRegister.ForPeriod
                     && o.PayrollAreaId == payrollAreaId.Value))
            // Legacy lines 2881-2886 in the 004 branch / the same block here: comma-split employee codes.
            .WhereIf(employeeCodes.Count > 0, d => employeeCodes.Contains(d.SalaryRegister.Employee.Code));
    }

    /// <summary>
    /// Phase two of materialization: fills every column no SQL projection can produce and returns the
    /// data-driven column lists. Called identically by the paged read and the export, so the two can never
    /// disagree.
    ///
    /// The COLUMN LISTS are computed from the filtered data set as a whole, never from the current page --
    /// legacy built them once, before the row loop (lines 2683-2727), so a narrow page must not narrow the
    /// sheet.
    ///
    /// <paramref name="rows"/> must be in legacy's row order: SrNo is the position in it.
    /// </summary>
    private async Task<PayrollSheetColumnSet> StampDerivedValuesAsync(
        List<PayrollSheetReportRowDto> rows,
        GetPayrollSheetReportInput input,
        List<DateTime> periods)
    {
        var useArabicNames = UseArabicNames;
        var columns = await BuildColumnSetAsync(input, periods, useArabicNames);

        if (rows.Count == 0)
        {
            return columns;
        }

        var today = Today;
        var fromPeriod = periods.First();
        var employeeIds = rows.Select(r => r.Id).Distinct().ToList();
        var rowPeriods = rows.Select(r => r.Period).Distinct().ToList();

        // --- registers (run type / reason type / off-cycle date), legacy lines 2880-2884 -------------
        var registers = await ApplyFilters(_salaryRegisterDetailRepository.GetAll(), input, periods, input.ResolveEmployeeCodes())
            .Where(d => employeeIds.Contains(d.SalaryRegister.EmployeeId))
            .Select(d => new
            {
                d.SalaryRegister.Id,
                d.SalaryRegister.EmployeeId,
                d.SalaryRegister.ForPeriod,
                d.SalaryRegister.InPeriod,
                d.SalaryRegister.PayrollRunType,
                // Legacy line 2884 hard-coded NameEn for the reason type, even in Arabic.
                ReasonTypeName = d.SalaryRegister.PayrollReasonType == null
                    ? string.Empty
                    : d.SalaryRegister.PayrollReasonType.NameEn,
                d.SalaryRegister.OffCyclePaymentDate
            })
            .Distinct()
            .ToListAsync();

        var registerByKey = registers
            .GroupBy(r => (r.EmployeeId, r.ForPeriod))
            .ToDictionary(g => g.Key, g => g.OrderBy(r => r.Id).First());

        // --- org assignments: three different "as of" dates, exactly as legacy read them ---------------
        var assignments = (await _orgAssignmentRepository.GetAll()
            .Where(o => employeeIds.Contains(o.EmployeeId))
            .Select(o => new AssignmentInfo
            {
                EmployeeId = o.EmployeeId,
                StartDate = o.StartDate,
                EndDate = o.EndDate,
                Id = o.Id,
                OrganizationUnitId = o.OrganizationUnitId,
                PayrollAreaName = o.PayrollArea == null ? string.Empty : o.PayrollArea.Name,
                JobTitle = o.JobTitle == null
                    ? string.Empty
                    : (useArabicNames ? o.JobTitle.NameAr : o.JobTitle.NameEn),
                WorkLocation = o.WorkLocation == null
                    ? string.Empty
                    : (useArabicNames ? o.WorkLocation.NameAr : o.WorkLocation.NameEn),
                CostCenterCode = o.CostCenter == null ? string.Empty : o.CostCenter.Code,
                CostCenterName = o.CostCenter == null
                    ? string.Empty
                    : (useArabicNames ? o.CostCenter.NameAr : o.CostCenter.NameEn)
            })
            .ToListAsync())
            .ToLookup(a => a.EmployeeId);

        var orgLevelLookup = await _orgLevelNameResolver.BuildLookupAsync(useArabicNames);

        // --- basic pay (TotalSalary, Currency and the "Act" columns), legacy lines 2896-2902 ----------
        var basicPayRows = await _basicPayRepository.GetAll()
            .Where(b => employeeIds.Contains(b.EmployeeId))
            .Select(b => new { b.Id, b.EmployeeId, b.StartDate, b.EndDate, b.Amount })
            .ToListAsync();

        var basicPayIds = basicPayRows.Select(b => b.Id).ToList();
        var basicPays = basicPayRows.ToLookup(b => b.EmployeeId);

        var basicPayDetails = await _basicPayDetailRepository.GetAll()
            .Where(d => basicPayIds.Contains(d.EmployeeBasicPayId))
            .Select(d => new
            {
                d.Id,
                d.EmployeeBasicPayId,
                d.WageTypeId,
                WageTypeName = useArabicNames
                    ? (d.WageType.NameAr ?? d.WageType.NameEn)
                    : d.WageType.NameEn,
                d.Amount,
                CurrencyShortForm = d.Currency == null
                    ? string.Empty
                    : (useArabicNames ? d.Currency.CurrencyShortFormAr : d.Currency.CurrencyShortFormEn),
                d.WageType.PayrollOrder
            })
            .ToListAsync();

        var detailsByBasicPay = basicPayDetails
            .GroupBy(d => d.EmployeeBasicPayId)
            .ToDictionary(g => g.Key, g => g.OrderBy(d => d.PayrollOrder).ThenBy(d => d.Id).ToList());

        // --- banks and sponsors, legacy lines 2904-2918 -----------------------------------------------
        var banks = (await _employeeBankRepository.GetAll()
            .Where(b => employeeIds.Contains(b.EmployeeId))
            .Select(b => new
            {
                b.EmployeeId,
                b.StartDate,
                b.EndDate,
                b.Id,
                BankCode = b.Bank == null ? string.Empty : b.Bank.Code,
                b.PaymentType,
                b.IBAN,
                b.AccountNum,
                PayerBank = b.PayerBank == null
                    ? string.Empty
                    : b.PayerBank.Code + "-" + b.PayerBank.NameEn
            })
            .ToListAsync())
            .ToLookup(b => b.EmployeeId);

        var sponsors = (await _employeeSponsorRepository.GetAll()
            .Where(s => employeeIds.Contains(s.EmployeeId))
            .Select(s => new
            {
                s.EmployeeId,
                s.StartDate,
                s.EndDate,
                s.Id,
                NameOfSponsor = s.Sponsor == null
                    ? string.Empty
                    : (useArabicNames ? s.Sponsor.NameAr : s.Sponsor.NameEn),
                MosalId = s.Sponsor == null ? 0L : s.Sponsor.MOSALID
            })
            .ToListAsync())
            .ToLookup(s => s.EmployeeId);

        // --- the per-wage-type cells, legacy lines 2888-2890 / 3330-3340 ------------------------------
        var wageCells = await ApplyFilters(_salaryRegisterDetailRepository.GetAll(), input, periods, input.ResolveEmployeeCodes())
            .Where(d => employeeIds.Contains(d.SalaryRegister.EmployeeId)
                        && rowPeriods.Contains(d.SalaryRegister.ForPeriod))
            .Select(d => new
            {
                d.Id,
                d.SalaryRegister.EmployeeId,
                d.SalaryRegister.ForPeriod,
                WageTypeName = useArabicNames
                    ? (d.WageType.NameAr ?? d.WageType.NameEn)
                    : d.WageType.NameEn,
                d.Amount,
                d.Number
            })
            .ToListAsync();

        var wageCellsByKey = wageCells
            .GroupBy(c => (c.EmployeeId, c.ForPeriod))
            .ToDictionary(g => g.Key, g => g.OrderBy(c => c.Id).ToList());

        var actualBasicPayColumnSet = columns.ActualBasicPayColumns.ToHashSet();
        var earningDeductionColumnSet = columns.EarningDeductionColumns.ToHashSet();
        var leaveDaysColumnSet = columns.LeaveDaysColumns.ToHashSet();

        for (var i = 0; i < rows.Count; i++)
        {
            var row = rows[i];

            // Legacy line 2856: SrNo is the position at which the table was filled.
            row.SerialNumber = i + 1;

            // Legacy line 2862: "MMM-yyyy" upper-cased, in the INVARIANT culture (legacy's ToString had no
            // culture argument but ran under an English UI thread for this column).
            row.MonthYear = row.Period.ToString("MMM-yyyy", CultureInfo.InvariantCulture).ToUpperInvariant();

            if (registerByKey.TryGetValue((row.Id, row.Period), out var register))
            {
                row.PayrollRunType = register.PayrollRunType.ToString();
                row.PayrollReasonType = register.ReasonTypeName;
                row.OffCyclePaymentDate = register.OffCyclePaymentDate;
            }

            // Legacy lines 2869-2870/2887: PayrollArea, JobTitle and WorkLocation came from the
            // Employee.Current* properties, i.e. the assignment current AS OF TODAY -- not as of the
            // reported period. Reproduced deliberately.
            var currentAssignment = PickAssignment(assignments, row.Id, today);
            row.PayrollAreaName = currentAssignment?.PayrollAreaName ?? string.Empty;
            row.JobTitle = currentAssignment?.JobTitle ?? string.Empty;
            row.WorkLocation = currentAssignment?.WorkLocation ?? string.Empty;

            // Legacy line 2886: the cost centre came from the assignment current at the ROW'S period.
            var periodAssignment = PickAssignment(assignments, row.Id, row.Period);
            row.CostCenterCode = periodAssignment?.CostCenterCode ?? string.Empty;
            row.CostCenterName = periodAssignment?.CostCenterName ?? string.Empty;

            // Legacy lines 2679-2681: empOrgAss was built ONCE for the FROM month-end, so every row of a
            // multi-month range shows the org levels of the first month. Reproduced.
            var fromPeriodAssignment = PickAssignment(assignments, row.Id, fromPeriod);
            var levels = orgLevelLookup.GetLevelNames(fromPeriodAssignment?.OrganizationUnitId);
            row.OrgLevel1 = levels[0];
            row.OrgLevel2 = levels[1];
            row.OrgLevel3 = levels[2];
            row.OrgLevel4 = levels[3];
            row.OrgLevel5 = levels[4];
            row.OrgLevel6 = levels[5];
            row.OrgLevel7 = levels[6];

            // --- bank ---------------------------------------------------------------------------------
            var bank = banks[row.Id]
                .Where(b => b.StartDate <= row.Period && b.EndDate >= row.Period)
                .OrderBy(b => b.StartDate)
                .ThenBy(b => b.Id)
                .FirstOrDefault();

            row.SalaryVia = ChequeSalaryVia;
            if (bank != null)
            {
                // Legacy PaymentType.BANK; this port's enum spells the same member Bank.
                if (bank.PaymentType == PaymentType.Bank)
                {
                    row.SalaryVia = bank.BankCode;
                }

                row.IbanNumber = bank.IBAN;
                row.PaymentType = bank.PaymentType.ToString();
                row.AccountNo = bank.AccountNum;
                row.PayerBank = bank.PayerBank;
            }

            // --- sponsor: the record current at the period, else the one with the LATEST EndDate -------
            var sponsor = sponsors[row.Id]
                    .Where(s => s.StartDate <= row.Period && s.EndDate >= row.Period)
                    .OrderBy(s => s.StartDate)
                    .ThenBy(s => s.Id)
                    .FirstOrDefault()
                ?? sponsors[row.Id]
                    .OrderByDescending(s => s.EndDate)
                    .ThenBy(s => s.Id)
                    .FirstOrDefault();

            if (sponsor != null)
            {
                row.MosalId = sponsor.MosalId;
                row.NameOfSponsor = sponsor.NameOfSponsor;
            }

            // --- basic pay: TotalSalary, Currency and the "Act" cells ---------------------------------
            var basicPay = basicPays[row.Id]
                .Where(b => b.StartDate <= row.Period && b.EndDate >= row.Period)
                .OrderBy(b => b.StartDate)
                .ThenBy(b => b.Id)
                .FirstOrDefault();

            if (basicPay != null && detailsByBasicPay.TryGetValue(basicPay.Id, out var details))
            {
                foreach (var detail in details.Where(d => actualBasicPayColumnSet.Contains(d.WageTypeName)))
                {
                    row.ActualBasicPayAmounts[detail.WageTypeName] = detail.Amount;
                }

                // Legacy lines 2957-2963: the first detail line that carries a currency wins.
                row.Currency = details
                    .Select(d => d.CurrencyShortForm)
                    .FirstOrDefault(c => !string.IsNullOrEmpty(c)) ?? string.Empty;
            }

            row.TotalSalary = basicPay?.Amount ?? 0;

            // --- earning/deduction cells ---------------------------------------------------------------
            if (wageCellsByKey.TryGetValue((row.Id, row.Period), out var cells))
            {
                foreach (var cell in cells)
                {
                    if (cell.WageTypeName == null)
                    {
                        continue;
                    }

                    if (earningDeductionColumnSet.Contains(cell.WageTypeName))
                    {
                        // Legacy took FirstOrDefault() per wage type, so a second line of the same wage
                        // type in the same register was ignored; keeping the first has the same effect.
                        if (!row.WageAmounts.ContainsKey(cell.WageTypeName))
                        {
                            row.WageAmounts[cell.WageTypeName] = cell.Amount;
                        }
                    }

                    if (leaveDaysColumnSet.Contains(cell.WageTypeName)
                        && !row.WageDays.ContainsKey(cell.WageTypeName))
                    {
                        row.WageDays[cell.WageTypeName] = cell.Number;
                    }
                }
            }

            // Legacy line 3346: TotalSalary minus the "Net Pay" column, or minus nothing when no wage type
            // is named "Net Pay".
            var netPay = row.WageAmounts.TryGetValue(NetPayColumnName, out var netPayAmount)
                ? netPayAmount
                : 0;

            row.Difference = row.TotalSalary - netPay;
        }

        return columns;
    }

    /// <summary>
    /// Builds the three data-driven column lists. Ports legacy lines 2683-2727:
    /// <list type="bullet">
    /// <item><description>"Act" columns: EVERY wage type used by ANY employee basic pay, with no date
    /// filter at all (line 2686) -- master data, not the reported period.</description></item>
    /// <item><description>Earning/deduction columns: the wage types in <c>dsTemp</c>, which is the register
    /// set filtered ONLY by the month list and <c>ForPeriod == InPeriod</c> (line 2676) -- deliberately NOT
    /// by run type, reason type, payroll area, employee code or RLS. Legacy therefore shows a column even
    /// when the current filter leaves every cell of it empty; reproduced.</description></item>
    /// <item><description>Leave columns: those of the above that are also an
    /// <c>AbsenceType.WageTypeId</c>.</description></item>
    /// </list>
    /// </summary>
    private async Task<PayrollSheetColumnSet> BuildColumnSetAsync(
        GetPayrollSheetReportInput input,
        List<DateTime> periods,
        bool useArabicNames)
    {
        var actualBasicPayColumns = await _basicPayDetailRepository.GetAll()
            .Select(d => new
            {
                d.WageTypeId,
                Name = useArabicNames ? (d.WageType.NameAr ?? d.WageType.NameEn) : d.WageType.NameEn,
                d.WageType.PayrollOrder
            })
            .Distinct()
            .OrderBy(d => d.PayrollOrder)
            .ToListAsync();

        var earningDeduction = await _salaryRegisterDetailRepository.GetAll()
            .Where(d => periods.Contains(d.SalaryRegister.ForPeriod)
                        && d.SalaryRegister.ForPeriod == d.SalaryRegister.InPeriod)
            .Where(d => (d.WageType.BillingType == BillingType.Earning
                         || d.WageType.BillingType == BillingType.Deduction)
                        && !d.WageType.DontImpactNetPay
                        && (d.Rate != 0 || d.Number != 0 || d.Amount != 0))
            .Select(d => new
            {
                d.WageTypeId,
                Name = useArabicNames ? (d.WageType.NameAr ?? d.WageType.NameEn) : d.WageType.NameEn,
                d.WageType.PayrollOrder
            })
            .Distinct()
            .OrderBy(d => d.PayrollOrder)
            .ToListAsync();

        var leaveWageTypeIds = await _absenceTypeRepository.GetAll()
            .Where(a => a.WageTypeId != null)
            .Select(a => a.WageTypeId.Value)
            .Distinct()
            .ToListAsync();

        return new PayrollSheetColumnSet
        {
            ActualBasicPayColumns = actualBasicPayColumns
                .Select(c => c.Name)
                .Where(n => !string.IsNullOrEmpty(n))
                .Distinct()
                .ToList(),
            EarningDeductionColumns = earningDeduction
                .Select(c => c.Name)
                .Where(n => !string.IsNullOrEmpty(n))
                .Distinct()
                .ToList(),
            LeaveDaysColumns = earningDeduction
                .Where(c => leaveWageTypeIds.Contains(c.WageTypeId))
                .Select(c => c.Name)
                .Where(n => !string.IsNullOrEmpty(n))
                .Distinct()
                .ToList()
        };
    }

    /// <summary>
    /// Legacy lines 518-559: Month/Year become the month END, and the TO half is honoured only when
    /// <c>ShowPeriodInPayrollSheet</c> is on -- otherwise the sheet covers the FROM month alone
    /// (<c>GetMonthYearList(StartDate, StartDate)</c>, line 670).
    ///
    /// Legacy's two range guards (lines 546-556) threw raw <c>Exception</c>s that the WebForms page showed
    /// as an error banner; they become <see cref="UserFriendlyException"/>s here so the same messages reach
    /// the user through the standard channel.
    /// </summary>
    private async Task<List<DateTime>> ResolvePeriodsAsync(GetPayrollSheetReportInput input)
    {
        var fromMonth = input.Month ?? Today.Month;
        var fromYear = input.Year ?? Today.Year;
        var start = MonthEnd(fromYear, fromMonth);

        var reportSettings = await SysSettingsAccessor.GetReportSettingsAsync();
        var showPeriod = reportSettings != null && reportSettings.ShowPeriodInPayrollSheet;

        if (!showPeriod)
        {
            return new List<DateTime> { start };
        }

        var end = MonthEnd(input.ToYear ?? fromYear, input.ToMonth ?? fromMonth);

        if (start > end)
        {
            throw new UserFriendlyException(L("PayrollSheetFromPeriodMustNotBeAfterToPeriod"));
        }

        var totalMonths = ((end.Year - start.Year) * 12) + (end.Month - start.Month) + 1;
        if (reportSettings.PeriodMonthLimitInPayrollSheet != 0
            && reportSettings.PeriodMonthLimitInPayrollSheet < totalMonths)
        {
            throw new UserFriendlyException(
                L("PayrollSheetAllowedMonths", reportSettings.PeriodMonthLimitInPayrollSheet));
        }

        // Legacy SysService.GetMonthYearList: every month END from start to end, inclusive.
        var periods = new List<DateTime>();
        var cursor = new DateTime(start.Year, start.Month, 1);
        var last = new DateTime(end.Year, end.Month, 1);
        while (cursor <= last)
        {
            periods.Add(MonthEnd(cursor.Year, cursor.Month));
            cursor = cursor.AddMonths(1);
        }

        return periods;
    }

    private static DateTime MonthEnd(int year, int month)
    {
        return new DateTime(year, month, DateTime.DaysInMonth(year, month)).Date;
    }

    /// <summary>The org assignment covering <paramref name="asOf"/>, oldest first -- legacy's FirstOrDefault.</summary>
    private static AssignmentInfo PickAssignment(
        ILookup<int, AssignmentInfo> assignments,
        int employeeId,
        DateTime asOf)
    {
        return assignments[employeeId]
            .Where(a => a.StartDate <= asOf && a.EndDate >= asOf)
            .OrderBy(a => a.StartDate)
            .ThenBy(a => a.Id)
            .FirstOrDefault();
    }

    /// <summary>
    /// The org-assignment fields this report reads, as a named type so the one materialized list can be
    /// re-scanned for three different "as of" dates (today, the row's period, and the range's first month).
    /// </summary>
    private class AssignmentInfo
    {
        public int EmployeeId { get; set; }

        public DateTime StartDate { get; set; }

        public DateTime EndDate { get; set; }

        public int Id { get; set; }

        public long? OrganizationUnitId { get; set; }

        public string PayrollAreaName { get; set; }

        public string JobTitle { get; set; }

        public string WorkLocation { get; set; }

        public string CostCenterCode { get; set; }

        public string CostCenterName { get; set; }
    }

    /// <summary>
    /// Ports legacy <c>GetParameterStr</c> (lines 606-638): Payroll Area / Run Type / Reason Type /
    /// Month / Year, plus the TO pair when the period range is enabled.
    ///
    /// LEGACY DEFECT NOT REPRODUCED (lines 628-634): legacy logged the FROM boxes again under the
    /// "TO Month"/"TO Year" labels (<c>txtMonth.Text</c>, not <c>txtMonthTo.Text</c>), so the audit trail
    /// recorded the wrong range. That is a pure logging bug with no user-visible report effect and
    /// reproducing it would poison the audit log, so the real TO values are written here.
    /// </summary>
    private string BuildPayrollSheetParameterString(
        GetPayrollSheetReportInput input,
        List<DateTime> periods)
    {
        var parts = new List<string>();

        if (input.PayrollAreaId.HasValue)
        {
            parts.Add("Payroll Area : " + input.PayrollAreaId.Value);
        }

        if (input.PayrollRunType.HasValue)
        {
            parts.Add("Run Type : " + input.PayrollRunType.Value);
        }

        if (input.PayrollReasonTypeId.HasValue)
        {
            parts.Add("Reason Type : " + input.PayrollReasonTypeId.Value);
        }

        parts.Add("Month : " + (input.Month ?? Today.Month));
        parts.Add("Year : " + (input.Year ?? Today.Year));

        if (periods.Count > 1)
        {
            var last = periods.Last();
            parts.Add("TO Month : " + last.Month);
            parts.Add("TO Year : " + last.Year);
        }

        if (!string.IsNullOrWhiteSpace(input.EmployeeCode))
        {
            parts.Add("Employee Code : " + input.EmployeeCode);
        }

        return string.Join(" | ", parts);
    }

    /// <summary>
    /// Every column of the sheet, in legacy column order (lines 2795-2847). The wage-type columns carry a
    /// literal header because their names are master data, not localization keys.
    /// </summary>
    private static List<SheetColumn> GetColumns(PayrollSheetColumnSet columnSet)
    {
        var columns = new List<SheetColumn>
        {
            new("serialNumber", "SrNo", r => r.SerialNumber),
            new("employeeCode", "Code", r => r.EmployeeCode),
            new("employeeName", "Employee", r => r.EmployeeName),
            new("payrollAreaName", "PayrollArea", r => r.PayrollAreaName),
            new("monthYear", "MonthYear", r => r.MonthYear),
            new("payrollRunType", "RunType", r => r.PayrollRunType),
            new("payrollReasonType", "ReasonType", r => r.PayrollReasonType),
            // A regular run has no off-cycle payment date (it is stored as 01/01/0001): show nothing.
            new("offCyclePaymentDate", "OffCyclePaymentDate", r => r.OffCyclePaymentDate == default ? null : r.OffCyclePaymentDate),
            new("jobTitle", "JobTitle", r => r.JobTitle),
            new("orgLevel1", "OrgLevel1", r => r.OrgLevel1) { OrgLevel = 1 },
            new("orgLevel2", "OrgLevel2", r => r.OrgLevel2) { OrgLevel = 2 },
            new("orgLevel3", "OrgLevel3", r => r.OrgLevel3) { OrgLevel = 3 },
            new("orgLevel4", "OrgLevel4", r => r.OrgLevel4) { OrgLevel = 4 },
            new("orgLevel5", "OrgLevel5", r => r.OrgLevel5) { OrgLevel = 5 },
            new("orgLevel6", "OrgLevel6", r => r.OrgLevel6) { OrgLevel = 6 },
            new("orgLevel7", "OrgLevel7", r => r.OrgLevel7) { OrgLevel = 7 },
            new("workLocation", "WorkLocation", r => r.WorkLocation),
            new("salaryVia", "SalaryVia", r => r.SalaryVia),
            new("currency", "Currency", r => r.Currency),
            new("mosalId", "MOSALID", r => r.MosalId),
            new("nameOfSponsor", "NameOfSponsor", r => r.NameOfSponsor),
            new("ibanNumber", "IBANNumber", r => r.IbanNumber),
            new("civilId", "CivilId", r => r.CivilId),
            new("costCenterCode", "CostCenterCode", r => r.CostCenterCode),
            new("costCenterName", "CostCenter", r => r.CostCenterName),
            new("paymentType", "PaymentType", r => r.PaymentType),
            new("accountNo", "AccountNo", r => r.AccountNo),
            new("payerBank", "PayerBank", r => r.PayerBank)
        };

        foreach (var name in columnSet.ActualBasicPayColumns)
        {
            columns.Add(SheetColumn.Amount("act::" + name, "Act " + name, r => r.ActualBasicPayAmounts.GetValueOrDefault(name)));
        }

        columns.Add(new SheetColumn("totalSalary", "TotalSalary", r => r.TotalSalary) { IsAmount = true });
        columns.Add(new SheetColumn("workingDays", "WorkingDays", r => r.WorkingDays) { IsAmount = true });

        foreach (var name in columnSet.EarningDeductionColumns)
        {
            // Legacy line 2841: the " Days" column comes BEFORE the amount column.
            if (columnSet.LeaveDaysColumns.Contains(name))
            {
                columns.Add(SheetColumn.Amount("days::" + name, name + " Days", r => r.WageDays.GetValueOrDefault(name)));
            }

            columns.Add(SheetColumn.Amount("amt::" + name, name, r => r.WageAmounts.GetValueOrDefault(name)));
        }

        columns.Add(new SheetColumn("difference", "Difference", r => r.Difference) { IsAmount = true });

        return columns;
    }

    /// <summary>One column of the sheet: what the filter row, the sorting, the totals and the export read.</summary>
    private class SheetColumn
    {
        public SheetColumn(string field, string localizationKey, Func<PayrollSheetReportRowDto, object> value)
        {
            Field = field;
            LocalizationKey = localizationKey;
            Value = value;
        }

        public static SheetColumn Amount(string field, string header, Func<PayrollSheetReportRowDto, double> value)
        {
            return new SheetColumn(field, null, r => value(r)) { LiteralHeader = header, IsAmount = true };
        }

        /// <summary>The name the Angular grid sends for the column, see <see cref="PayrollSheetReportOutput.Totals"/>.</summary>
        public string Field { get; }

        public string LocalizationKey { get; }

        public string LiteralHeader { get; private init; }

        public Func<PayrollSheetReportRowDto, object> Value { get; }

        /// <summary>Summed in the footer, as legacy did for every double column.</summary>
        public bool IsAmount { get; init; }

        /// <summary>1..7 on an organization level column, which is captioned with the tenant's own name for it.</summary>
        public int? OrgLevel { get; init; }

        public GridReportColumn<ExportLine> ToExportColumn(Dictionary<int, string> orgLevelCaptions, string countText)
        {
            object Cell(ExportLine line)
            {
                if (line.Row != null)
                {
                    return Value(line.Row);
                }

                if (IsAmount)
                {
                    return line.Totals[Field];
                }

                // Legacy's footer showed the number of rows under its first text column, the employee code.
                return Field == "employeeCode" ? countText : null;
            }

            var header = OrgLevel == null ? LiteralHeader : orgLevelCaptions[OrgLevel.Value];
            return header == null
                ? new GridReportColumn<ExportLine>(LocalizationKey, Cell)
                : GridReportColumn<ExportLine>.FromLiteralHeader(header, Cell);
        }
    }

    /// <summary>One line of the exported file: an employee row, or (no row) the totals line at the end.</summary>
    private record ExportLine(PayrollSheetReportRowDto Row, Dictionary<string, double> Totals);

    /// <summary>The built sheet, see <see cref="BuildSheetAsync"/>.</summary>
    private class PayrollSheet
    {
        public List<PayrollSheetReportRowDto> Rows { get; init; }

        public List<SheetColumn> Columns { get; init; }

        public PayrollSheetColumnSet ColumnSet { get; init; }

        public Dictionary<string, double> Totals { get; init; }
    }

    /// <summary>The three data-driven column lists, produced once and used by both the grid and the export.</summary>
    private class PayrollSheetColumnSet
    {
        public List<string> ActualBasicPayColumns { get; set; } = new();

        public List<string> EarningDeductionColumns { get; set; } = new();

        public List<string> LeaveDaysColumns { get; set; } = new();
    }
}
