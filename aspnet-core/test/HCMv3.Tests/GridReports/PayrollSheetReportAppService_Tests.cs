using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using HCMv3.GeneralMasterInfo;
using HCMv3.GridReports.PayrollReport;
using HCMv3.GridReports.PayrollReport.Dto;
using HCMv3.PayrollManagement;
using HCMv3.PersonnelAdministration;
using HCMv3.Storage;
using MiniExcelLibs;
using Shouldly;
using Xunit;

namespace HCMv3.Tests.GridReports;

/// <summary>
/// Tests for the Payroll Sheet grid report (legacy <c>uscRptPayrollSheet.ascx</c>, generic branch).
///
/// This report's column set is DATA-DRIVEN -- one column per wage type actually present in the filtered
/// period -- so the tests pin both the row filtering and the derived column list, plus the rule that
/// neither the rows nor the columns may be narrowed by the current page.
///
/// With no ReportSettings row configured, <c>ShowPeriodInPayrollSheet</c> is off and the sheet covers
/// the FROM month alone, which is the path these tests exercise.
/// </summary>
// ReSharper disable once InconsistentNaming
public class PayrollSheetReportAppService_Tests : AppTestBase
{
    private readonly IPayrollSheetReportAppService _appService;
    private readonly ITempFileCacheManager _tempFileCacheManager;

    public PayrollSheetReportAppService_Tests()
    {
        LoginAsDefaultTenantAdmin();
        _appService = Resolve<IPayrollSheetReportAppService>();
        _tempFileCacheManager = Resolve<ITempFileCacheManager>();
    }

    private int TenantId => AbpSession.TenantId ?? 1;

    private Employee CreateEmployee(string code)
    {
        Nationality nationality = null;
        UsingDbContext(context =>
        {
            nationality = context.Nationalities.Add(new Nationality
            {
                TenantId = TenantId,
                Code = Guid.NewGuid().ToString("N").Substring(0, 8),
                NameEn = "N",
                NameAr = "N"
            }).Entity;
        });

        Employee employee = null;
        UsingDbContext(context =>
        {
            employee = context.Set<Employee>().Add(new Employee
            {
                TenantId = TenantId,
                Code = code,
                FirstNameEn = "F" + code,
                LastNameEn = "L",
                FirstNameAr = "ف",
                LastNameAr = "ل",
                FullNameEn = "Full " + code,
                FullNameAr = "عربي " + code,
                BirthDate = new DateTime(1990, 1, 1),
                JoiningDate = new DateTime(2020, 1, 1),
                ProbationEndDate = new DateTime(2020, 4, 1),
                NationalityId = nationality.Id,
                Status = EmployeeStatus.Active
            }).Entity;
        });

        return employee;
    }

    private WageType CreateWageType(
        string code,
        string nameEn,
        BillingType billingType = BillingType.Earning,
        int payrollOrder = 1)
    {
        WageType wageType = null;
        UsingDbContext(context =>
        {
            wageType = context.Set<WageType>().Add(new WageType
            {
                TenantId = TenantId,
                Code = code,
                NameEn = nameEn,
                NameAr = nameEn + "-Ar",
                ShortNameEn = code,
                ShortNameAr = code,
                BillingType = billingType,
                PayrollOrder = payrollOrder,
                Status = true
            }).Entity;
        });

        return wageType;
    }

    private SalaryRegister CreateRegister(
        Employee employee,
        DateTime forPeriod,
        DateTime? inPeriod = null,
        PayrollRunType runType = PayrollRunType.Regular)
    {
        SalaryRegister register = null;
        UsingDbContext(context =>
        {
            register = context.Set<SalaryRegister>().Add(new SalaryRegister
            {
                TenantId = TenantId,
                EmployeeId = employee.Id,
                ForPeriod = forPeriod,
                InPeriod = inPeriod ?? forPeriod,
                PayrollRunType = runType,
                PayrollResultType = PayrollResultType.Current,
                OffCyclePaymentDate = forPeriod
            }).Entity;
        });

        return register;
    }

    private void CreateDetail(SalaryRegister register, WageType wageType, double amount)
    {
        UsingDbContext(context =>
        {
            context.Set<SalaryRegisterDetail>().Add(new SalaryRegisterDetail
            {
                TenantId = TenantId,
                SalaryRegisterId = register.Id,
                WageTypeId = wageType.Id,
                Amount = amount,
                Rate = 0,
                Number = 0
            });
        });
    }

    private static GetPayrollSheetReportInput Input(
        int month,
        int year,
        string employeeCode = null,
        PayrollRunType? runType = null,
        int maxResultCount = 100,
        int skipCount = 0)
    {
        return new GetPayrollSheetReportInput
        {
            Month = month,
            Year = year,
            EmployeeCode = employeeCode,
            PayrollRunType = runType,
            MaxResultCount = maxResultCount,
            SkipCount = skipCount
        };
    }

    [Fact]
    public async Task Should_Cover_The_From_Month_Only_When_Period_Range_Is_Disabled()
    {
        var wageType = CreateWageType("1000", "Basic Salary");

        CreateDetail(CreateRegister(CreateEmployee("PS-JUN"), new DateTime(2024, 6, 30)), wageType, 100);
        CreateDetail(CreateRegister(CreateEmployee("PS-JUL"), new DateTime(2024, 7, 31)), wageType, 100);

        var result = await _appService.GetPayrollSheetReport(Input(6, 2024));

        var codes = result.Items.Select(i => i.EmployeeCode).ToList();
        codes.ShouldContain("PS-JUN");
        codes.ShouldNotContain("PS-JUL");
    }

    [Fact]
    public async Task Should_Resolve_Month_And_Year_To_The_Month_End()
    {
        var wageType = CreateWageType("1000", "Basic Salary");

        CreateDetail(CreateRegister(CreateEmployee("PS-EOM"), new DateTime(2024, 6, 30)), wageType, 100);
        // Mid-month register: legacy matched the month END exactly, so this is not reported.
        CreateDetail(CreateRegister(CreateEmployee("PS-MID"), new DateTime(2024, 6, 15)), wageType, 100);

        var result = await _appService.GetPayrollSheetReport(Input(6, 2024));

        var codes = result.Items.Select(i => i.EmployeeCode).ToList();
        codes.ShouldContain("PS-EOM");
        codes.ShouldNotContain("PS-MID");
    }

    /// <summary>
    /// Legacy required <c>ForPeriod == InPeriod</c> (lines 2676-2677 / 2853-2854): the payroll sheet shows
    /// the IN-PERIOD run only, never a retro run paid in a later month.
    /// </summary>
    [Fact]
    public async Task Should_Exclude_Retro_Runs_Where_InPeriod_Differs_From_ForPeriod()
    {
        var wageType = CreateWageType("1000", "Basic Salary");

        CreateDetail(CreateRegister(CreateEmployee("PS-INPERIOD"), new DateTime(2024, 6, 30)), wageType, 100);
        CreateDetail(
            CreateRegister(CreateEmployee("PS-RETRO"), new DateTime(2024, 6, 30), new DateTime(2024, 7, 31)),
            wageType,
            100);

        var result = await _appService.GetPayrollSheetReport(Input(6, 2024));

        var codes = result.Items.Select(i => i.EmployeeCode).ToList();
        codes.ShouldContain("PS-INPERIOD");
        codes.ShouldNotContain("PS-RETRO");
    }

    [Fact]
    public async Task Should_Filter_By_Comma_Separated_Employee_Codes()
    {
        var wageType = CreateWageType("1000", "Basic Salary");

        foreach (var code in new[] { "PS-CODE-A", "PS-CODE-B", "PS-CODE-C" })
        {
            CreateDetail(CreateRegister(CreateEmployee(code), new DateTime(2024, 6, 30)), wageType, 100);
        }

        var result = await _appService.GetPayrollSheetReport(
            Input(6, 2024, employeeCode: "PS-CODE-A , PS-CODE-C"));

        result.Items.Select(i => i.EmployeeCode).OrderBy(c => c)
            .ShouldBe(new List<string> { "PS-CODE-A", "PS-CODE-C" });
    }

    [Fact]
    public async Task Should_Filter_By_Payroll_Run_Type_When_Supplied()
    {
        var wageType = CreateWageType("1000", "Basic Salary");

        CreateDetail(CreateRegister(CreateEmployee("PS-RT-REG"), new DateTime(2024, 6, 30)), wageType, 100);
        CreateDetail(
            CreateRegister(
                CreateEmployee("PS-RT-OFF"),
                new DateTime(2024, 6, 30),
                runType: PayrollRunType.OffCycle),
            wageType,
            100);

        var result = await _appService.GetPayrollSheetReport(
            Input(6, 2024, runType: PayrollRunType.OffCycle));

        var codes = result.Items.Select(i => i.EmployeeCode).ToList();
        codes.ShouldContain("PS-RT-OFF");
        codes.ShouldNotContain("PS-RT-REG");
    }

    /// <summary>
    /// The wage-type column list is derived from the filtered data, and only from lines that actually
    /// carry a value (legacy skipped all-zero wage types, lines 2683-2727).
    /// </summary>
    [Fact]
    public async Task Should_Derive_Wage_Type_Columns_From_The_Data_Skipping_All_Zero_Lines()
    {
        var paid = CreateWageType("1000", "PS Basic Salary", BillingType.Earning, 1);
        var zero = CreateWageType("1099", "PS Never Paid", BillingType.Earning, 2);

        var register = CreateRegister(CreateEmployee("PS-COLS"), new DateTime(2024, 6, 30));
        CreateDetail(register, paid, 500);
        CreateDetail(register, zero, 0);   // rate/number/amount all zero -> no column

        var result = await _appService.GetPayrollSheetReport(Input(6, 2024));

        result.EarningDeductionColumns.ShouldContain("PS Basic Salary");
        result.EarningDeductionColumns.ShouldNotContain("PS Never Paid");
    }

    /// <summary>
    /// The column list must come from the whole filtered set, never from the current page -- legacy built
    /// it once before the row loop, so a narrow page must not narrow the sheet.
    /// </summary>
    [Fact]
    public async Task Should_Not_Narrow_The_Column_Set_To_The_Current_Page()
    {
        var onFirstEmployee = CreateWageType("1000", "PS Wide A", BillingType.Earning, 1);
        var onSecondEmployee = CreateWageType("1001", "PS Wide B", BillingType.Earning, 2);

        CreateDetail(CreateRegister(CreateEmployee("PS-WIDE-A"), new DateTime(2024, 6, 30)), onFirstEmployee, 100);
        CreateDetail(CreateRegister(CreateEmployee("PS-WIDE-B"), new DateTime(2024, 6, 30)), onSecondEmployee, 200);

        // Page size 1 -> only the first employee's row comes back, but BOTH columns must be declared.
        var result = await _appService.GetPayrollSheetReport(Input(6, 2024, maxResultCount: 1));

        result.Items.Count.ShouldBe(1);
        result.EarningDeductionColumns.ShouldContain("PS Wide A");
        result.EarningDeductionColumns.ShouldContain("PS Wide B");
    }

    [Fact]
    public async Task Should_Number_Rows_Continuing_Across_Pages()
    {
        var wageType = CreateWageType("1000", "Basic Salary");

        foreach (var code in new[] { "PS-SN-A", "PS-SN-B", "PS-SN-C" })
        {
            CreateDetail(CreateRegister(CreateEmployee(code), new DateTime(2024, 6, 30)), wageType, 100);
        }

        var secondPage = await _appService.GetPayrollSheetReport(
            Input(6, 2024, maxResultCount: 1, skipCount: 1));

        secondPage.Items.Single().SerialNumber.ShouldBe(2);
    }

    [Fact]
    public async Task Should_Export_All_Matching_Rows_Not_Just_The_Current_Page()
    {
        var wageType = CreateWageType("1000", "Basic Salary");

        foreach (var code in new[] { "PS-EXP-A", "PS-EXP-B", "PS-EXP-C" })
        {
            CreateDetail(CreateRegister(CreateEmployee(code), new DateTime(2024, 6, 30)), wageType, 100);
        }

        // A different month -- must not reach the export.
        CreateDetail(CreateRegister(CreateEmployee("PS-EXP-OUT"), new DateTime(2024, 7, 31)), wageType, 100);

        // Page size of 1 -- the export must ignore it and still return every filtered row.
        var file = await _appService.GetPayrollSheetReportToExcel(
            Input(6, 2024, employeeCode: "PS-EXP-A,PS-EXP-B,PS-EXP-C", maxResultCount: 1));

        file.FileName.ShouldBe("PayrollSheet.xlsx");
        var bytes = _tempFileCacheManager.GetFile(file.FileToken);
        bytes.ShouldNotBeNull();

        using var stream = new MemoryStream(bytes);
        var exported = stream.Query(useHeaderRow: true).Cast<IDictionary<string, object>>().ToList();

        // The three rows, then the totals row the grid shows in its footer.
        exported.Select(r => r["Code"]?.ToString())
            .ShouldBe(new List<string> { "PS-EXP-A", "PS-EXP-B", "PS-EXP-C", "Count: 3" });
        exported.Last()["Basic Salary"].ShouldBe(300d);
        exported.Last()["Employee"].ShouldBeNull();
    }

    /// <summary>
    /// Every fixed exported header must be a RESOLVED caption. A localization key with no XML entry
    /// renders as "[SomeKey]" in the xlsx -- visible to users, invisible to the compiler.
    /// (The data-driven wage-type columns are literal headers by design and are not keys.)
    /// </summary>
    [Fact]
    public async Task Should_Resolve_Every_Fixed_Exported_Column_Header()
    {
        CreateDetail(
            CreateRegister(CreateEmployee("PS-HDR"), new DateTime(2024, 6, 30)),
            CreateWageType("1000", "Basic Salary"),
            100);

        var file = await _appService.GetPayrollSheetReportToExcel(Input(6, 2024));

        var bytes = _tempFileCacheManager.GetFile(file.FileToken);
        using var stream = new MemoryStream(bytes);
        var exported = stream.Query(useHeaderRow: true).Cast<IDictionary<string, object>>().ToList();

        var unresolved = exported.First().Keys
            .Where(k => k.StartsWith("[") && k.EndsWith("]"))
            .ToList();

        unresolved.ShouldBeEmpty();
    }

    /// <summary>
    /// Legacy's footer summed the whole sheet. Summing only the visible page would show a payroll total that
    /// changes with the page size.
    /// </summary>
    [Fact]
    public async Task Should_Total_Every_Matching_Row_Not_Just_The_Page()
    {
        CreateThreePaidEmployees();

        var result = await _appService.GetPayrollSheetReport(Input(6, 2024, "PS-T-A,PS-T-B,PS-T-C", maxResultCount: 1));

        result.Items.Count.ShouldBe(1);
        result.TotalCount.ShouldBe(3);
        result.Totals["amt::PS Basic, Monthly"].ShouldBe(600);
        result.Totals["difference"].ShouldBe(0);
        result.Totals.ShouldContainKey("totalSalary");
        result.Totals.ShouldContainKey("workingDays");
    }

    /// <summary>The wage type name holds a comma and a space on purpose: it is part of the sorting text.</summary>
    [Fact]
    public async Task Should_Sort_By_A_Wage_Type_Column_And_Keep_The_Serial_Numbers()
    {
        CreateThreePaidEmployees();
        var input = Input(6, 2024, "PS-T-A,PS-T-B,PS-T-C");
        input.Sorting = "amt::PS Basic, Monthly DESC,employeeCode ASC";

        var result = await _appService.GetPayrollSheetReport(input);

        result.Items.Select(i => i.EmployeeCode).ShouldBe(new[] { "PS-T-B", "PS-T-C", "PS-T-A" });
        result.Items.Select(i => i.SerialNumber).ShouldBe(new[] { 2, 3, 1 });
    }

    [Theory]
    [InlineData("employeeCode", "t-b", "PS-T-B")]
    [InlineData("amt::PS Basic, Monthly", "200", "PS-T-C")]
    [InlineData("monthYear", "jul", null)]
    public async Task Should_Filter_Rows_And_Totals_By_What_A_Column_Contains(string field, string text, string expectedCode)
    {
        CreateThreePaidEmployees();
        var input = Input(6, 2024, "PS-T-A,PS-T-B,PS-T-C");
        input.ColumnFilters = new Dictionary<string, string> { [field] = text };

        var result = await _appService.GetPayrollSheetReport(input);

        result.Items.Select(i => i.EmployeeCode)
            .ShouldBe(expectedCode == null ? Array.Empty<string>() : new[] { expectedCode });
        result.Totals["amt::PS Basic, Monthly"].ShouldBe(result.Items.Sum(i => i.WageAmounts["PS Basic, Monthly"]));
    }

    [Fact]
    public async Task Should_Export_Without_The_Totals_Row_When_Asked()
    {
        CreateThreePaidEmployees();
        var input = Input(6, 2024, "PS-T-A,PS-T-B,PS-T-C");
        input.IncludeTotals = false;

        var file = await _appService.GetPayrollSheetReportToExcel(input);

        using var stream = new MemoryStream(_tempFileCacheManager.GetFile(file.FileToken));
        stream.Query(useHeaderRow: true).Count().ShouldBe(3);
    }

    /// <summary>Without report settings: one month only, and three decimals.</summary>
    [Fact]
    public async Task Should_Offer_The_Filter_Lists_And_Report_Settings()
    {
        UsingDbContext(context =>
        {
            context.Set<PayrollArea>().Add(new PayrollArea
            {
                TenantId = TenantId,
                Code = "PSAREA",
                Name = "PS Area",
                PayrollPeriod = new PayrollPeriod { TenantId = TenantId, Code = "PSM", NameEn = "Monthly", NameAr = "Monthly" },
                Currency = new Currency { TenantId = TenantId, Code = "PSC", NameEn = "Dinar", NameAr = "Dinar" }
            });
            context.Set<PayrollReasonType>().Add(new PayrollReasonType
            {
                TenantId = TenantId,
                Code = "PSR",
                NameEn = "PS Reason",
                NameAr = "PS Reason Ar"
            });
        });

        var filters = await _appService.GetPayrollSheetFilters();

        filters.ShowPeriod.ShouldBeFalse();
        filters.DecimalPlaces.ShouldBe(3);
        filters.PayrollAreas.ShouldContain(a => a.Name == "PS Area" && a.Value > 0);
        filters.PayrollReasonTypes.ShouldContain(t => t.Name == "PS Reason" && t.Value > 0);
    }

    /// <summary>A = 100, B = 300, C = 200 in June 2024, all on one wage type.</summary>
    private void CreateThreePaidEmployees()
    {
        var wageType = CreateWageType("1000", "PS Basic, Monthly");
        foreach (var (code, amount) in new[] { ("PS-T-A", 100d), ("PS-T-B", 300d), ("PS-T-C", 200d) })
        {
            CreateDetail(CreateRegister(CreateEmployee(code), new DateTime(2024, 6, 30)), wageType, amount);
        }
    }
}
