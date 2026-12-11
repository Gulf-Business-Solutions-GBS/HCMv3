using System;
using System.Linq;
using System.Threading.Tasks;
using Abp.Application.Services.Dto;
using HCMv3.GeneralMasterInfo;
using HCMv3.PayrollManagement;
using HCMv3.PersonnelAdministration;
using HCMv3.PersonnelAdministration.Dto;
using HCMv3.SystemSettings;
using Shouldly;
using Xunit;

namespace HCMv3.Tests.PersonnelAdministration;

/// <summary>
/// The "End of Service" screen's calculated fields, as legacy (LHRMS) EmployeeFnFPayment's non-persisted getters:
/// expected leave amount, suggested / compensate indemnity amount, total indemnity pay, the Basic Info and Sponsor
/// read-outs, the employee lookup, and the list columns.
///
/// <para>The seeded leaver earns 260 KD a month; wage type 1010 has 26 fixed days, so a day of indemnity is worth
/// 10 KD. Four years of service (2020-07-01 to 2024-06-30) accrue 60 indemnity days.</para>
/// </summary>
// ReSharper disable once InconsistentNaming
public class EmployeeFnFPaymentsAppService_Calculations_Tests : FullAndFinalTestBase
{
    private static readonly DateTime JoinDate = new DateTime(2020, 7, 1);
    private static readonly DateTime LastDay = new DateTime(2024, 6, 30);

    private readonly IEmployeeFnFPaymentsAppService _appService;

    public EmployeeFnFPaymentsAppService_Calculations_Tests()
    {
        _appService = Resolve<IEmployeeFnFPaymentsAppService>();
    }

    private int SeedTerminatedLeaver()
    {
        var seeded = SeedLeaver(JoinDate, LastDay, SeparationType.Termination);
        SeedGratuityBalance(seeded.EmployeeId, 60);
        SeedLeaveBalance(seeded.EmployeeId, 30);
        return seeded.EmployeeId;
    }

    /// <summary>Annual leave paid from a leave-pay wage type, with basic wage type 1000 counted during leave.</summary>
    private void SeedLeavePay(BillingMethod billingMethod, double fixedDays)
    {
        UsingDbContext(context =>
        {
            var annual = AnnualLeave(context);
            var leavePay = context.Set<WageType>().Add(new WageType
            {
                TenantId = TenantId,
                Code = "3001",
                NameEn = "Leave Pay",
                NameAr = "بدل إجازة",
                BillingMethod = billingMethod,
                FixedDays = fixedDays,
                PayrollOrder = 1,
                Status = true
            }).Entity;
            context.SaveChanges();

            annual.WageTypeId = leavePay.Id;
            var basicWage = context.Set<WageType>().First(w => w.Code == "1000");
            context.Set<WageTypeLeave>().Add(new WageTypeLeave { TenantId = TenantId, WageTypeId = basicWage.Id, AbsenceTypeId = annual.Id });
        });
    }

    private void SetPayrollSettings(Action<ManagePayrollSettings> change)
    {
        UsingDbContext(context =>
        {
            var settings = context.ManagePayrollSettingses.FirstOrDefault(s => s.TenantId == TenantId);
            if (settings == null)
            {
                settings = context.ManagePayrollSettingses.Add(new ManagePayrollSettings { TenantId = TenantId }).Entity;
            }

            change(settings);
        });
    }

    private Task<FullAndFinalAmountsDto> AmountsFor(int employeeId, double leaveDays = 0, double gratuityDays = 0, double adjustment = 0)
        => _appService.GetFullAndFinalAmounts(new GetFullAndFinalAmountsInput
        {
            EmployeeId = employeeId,
            CompensationDate = LastDay,
            LeaveCompensateDays = leaveDays,
            GratuityCompensateDays = gratuityDays,
            IndemnityPayAdjustment = adjustment
        });

    [Fact]
    public async Task Should_Price_Suggested_And_Compensated_Indemnity_Days()
    {
        //Arrange
        var employeeId = SeedTerminatedLeaver();

        //Act
        var amounts = await AmountsFor(employeeId, gratuityDays: 45);

        //Assert
        amounts.SuggestedCompensateDays.ShouldBe(60);
        amounts.SuggestedCompensateAmount.ShouldBe(600);
        amounts.IndemnityCompensateAmount.ShouldBe(450);
    }

    [Fact]
    public async Task Should_Add_The_Indemnity_Pay_Adjustment_To_The_Total_Indemnity_Pay()
    {
        //Arrange
        var employeeId = SeedTerminatedLeaver();

        //Act
        var amounts = await AmountsFor(employeeId, gratuityDays: 45, adjustment: 25.5);

        //Assert
        amounts.TotalIndemnityPay.ShouldBe(475.5);
    }

    [Fact]
    public async Task Should_Price_Indemnity_Slab_Wise_When_Unpaid_Deduction_Is_Slab_Wise()
    {
        //Arrange
        var employeeId = SeedTerminatedLeaver();
        SetPayrollSettings(s => s.EnableUnpaidDedSlabWise = true);

        //Act
        var amounts = await AmountsFor(employeeId, gratuityDays: 45);

        //Assert -- the slab's 26 basis days give the same 10 KD a day.
        amounts.SuggestedCompensateDays.ShouldBe(60);
        amounts.IndemnityCompensateAmount.ShouldBe(450);
    }

    [Fact]
    public async Task Should_Not_Price_Indemnity_Without_An_Open_Exit()
    {
        //Arrange
        var seeded = SeedLeaver(JoinDate, LastDay, SeparationType.Termination);
        UsingDbContext(context => context.Set<EmployeeSeparation>().Find(seeded.SeparationId).RevokeDate = LastDay);

        //Act
        var amounts = await AmountsFor(seeded.EmployeeId, gratuityDays: 45, adjustment: 20);

        //Assert
        amounts.IndemnityCompensateAmount.ShouldBe(0);
        amounts.SuggestedCompensateAmount.ShouldBe(0);
        amounts.TotalIndemnityPay.ShouldBe(20);
    }

    [Fact]
    public async Task Should_Price_Expected_Leave_On_Fixed_Days()
    {
        //Arrange
        var employeeId = SeedTerminatedLeaver();
        SeedLeavePay(BillingMethod.FixedDaysPerMonth, 26);

        //Act
        var amounts = await AmountsFor(employeeId, leaveDays: 10);

        //Assert
        amounts.ExpectedLeaveAmount.ShouldBe(100);
    }

    [Fact]
    public async Task Should_Price_Expected_Leave_On_Calendar_Days_Of_The_Compensation_Month()
    {
        //Arrange
        var employeeId = SeedTerminatedLeaver();
        SeedLeavePay(BillingMethod.CalendarDaysPerMonth, 0);

        //Act
        var amounts = await AmountsFor(employeeId, leaveDays: 10);

        //Assert -- June has 30 days: 260 / 30 x 10.
        amounts.ExpectedLeaveAmount.ShouldBe(86.667);
    }

    [Fact]
    public async Task Should_Not_Price_Leave_When_Annual_Leave_Has_No_Pay_Wage_Type()
    {
        //Arrange
        var employeeId = SeedTerminatedLeaver();

        //Act
        var amounts = await AmountsFor(employeeId, leaveDays: 10);

        //Assert
        amounts.ExpectedLeaveAmount.ShouldBe(0);
    }

    [Fact]
    public async Task Should_Store_The_Calculated_Indemnity_Amount_On_Save()
    {
        //Arrange
        var employeeId = SeedTerminatedLeaver();

        //Act
        await _appService.CreateOrEdit(new CreateOrEditEmployeeFnFPaymentDto
        {
            EmployeeId = employeeId,
            CompensationDate = LastDay,
            GratuityCompensateDays = 30,
            IndemnityCompensateAmount = 99999
        });

        //Assert
        UsingDbContext(context =>
            context.Set<EmployeeFnFPayment>().Single(f => f.EmployeeId == employeeId && !f.IsDeleted)
                .IndemnityCompensateAmount.ShouldBe(300));
    }

    [Fact]
    public async Task Should_Return_Basic_Info_With_The_Current_Basic_Pay()
    {
        //Arrange
        var employeeId = SeedTerminatedLeaver();

        //Act
        var balances = await _appService.GetFullAndFinalBalances(new EntityDto(employeeId));

        //Assert
        balances.JoiningDate.ShouldBe(JoinDate);
        balances.LastDayInService.ShouldBe(LastDay);
        balances.TotalUnpaidDays.ShouldBe(0);
        balances.BasicTotal.ShouldBe(MonthlyBasic);
        balances.BasicPayStart.ShouldBe(JoinDate);
        balances.BasicPayDetails.Count.ShouldBe(1);
        balances.BasicPayDetails[0].WageTypeName.ShouldBe("WT 1000");
        balances.BasicPayDetails[0].Amount.ShouldBe(MonthlyBasic);
    }

    [Fact]
    public async Task Should_Count_Unpaid_Leave_Adjustments_But_Not_No_Impact_Ones()
    {
        //Arrange
        var employeeId = SeedTerminatedLeaver();
        UsingDbContext(context =>
        {
            context.Set<WageType>().Add(new WageType
            {
                TenantId = TenantId, Code = "4001", NameEn = "Unpaid Leave", NameAr = "إجازة بدون راتب",
                IncludeInIndemnity = true, PayrollOrder = 1, Status = true
            });
            var unpaid = context.Set<AbsenceType>().FirstOrDefault(a => a.Code == "2")
                         ?? context.Set<AbsenceType>().Add(new AbsenceType { TenantId = TenantId, Code = "2", NameEn = "Unpaid Leave", NameAr = "بدون راتب" }).Entity;
            context.SaveChanges();

            context.Set<EmployeeAbsAdjustment>().Add(new EmployeeAbsAdjustment
            {
                TenantId = TenantId, EmployeeId = employeeId, AbsenceTypeId = unpaid.Id,
                AdjustmentType = AdjustmentType.Adjust, EffectiveDate = new DateTime(2022, 3, 1), QuotaAdjusted = 5
            });
            context.Set<EmployeeAbsAdjustment>().Add(new EmployeeAbsAdjustment
            {
                TenantId = TenantId, EmployeeId = employeeId, AbsenceTypeId = unpaid.Id,
                AdjustmentType = AdjustmentType.NoImpactOnQuota, EffectiveDate = new DateTime(2022, 4, 1), QuotaAdjusted = 3
            });
        });

        //Act
        var balances = await _appService.GetFullAndFinalBalances(new EntityDto(employeeId));

        //Assert
        balances.TotalUnpaidDays.ShouldBe(5);
    }

    [Fact]
    public async Task Should_Lock_Auto_Filled_Days_Unless_The_Tenant_Allows_Editing()
    {
        //Arrange
        var employeeId = SeedTerminatedLeaver();
        SetPayrollSettings(s =>
        {
            s.AutoFillFnFCompensation = true;
            s.EditableAutoFillFnFCompensation = false;
        });

        //Act
        var balances = await _appService.GetFullAndFinalBalances(new EntityDto(employeeId));

        //Assert
        balances.CompensateDaysEditable.ShouldBeFalse();
        balances.AutoFillGratuityCompensateDays.ShouldBe(60);
    }

    [Fact]
    public async Task Should_Leave_Days_Editable_When_Auto_Fill_Is_Off()
    {
        //Arrange
        var employeeId = SeedTerminatedLeaver();
        SetPayrollSettings(s =>
        {
            s.AutoFillFnFCompensation = false;
            s.EditableAutoFillFnFCompensation = false;
        });

        //Act
        var balances = await _appService.GetFullAndFinalBalances(new EntityDto(employeeId));

        //Assert
        balances.CompensateDaysEditable.ShouldBeTrue();
    }

    [Fact]
    public async Task Should_List_Pending_Loans_With_Their_Balance()
    {
        //Arrange
        var employeeId = SeedTerminatedLeaver();
        UsingDbContext(context =>
        {
            var loanType = context.Set<LoanType>().Add(new LoanType { TenantId = TenantId, Code = "LFNF", NameEn = "Car Loan", NameAr = "قرض سيارة" }).Entity;
            context.SaveChanges();
            context.Set<EmployeeLoan>().Add(new EmployeeLoan
            {
                TenantId = TenantId, EmployeeId = employeeId, LoanTypeId = loanType.Id,
                StartDate = new DateTime(2023, 1, 1), RecoveryStartDate = new DateTime(2023, 2, 1), EndDate = new DateTime(2026, 12, 31),
                ActualAmount = 500, DueAmount = 500, BalanceDueAmount = 500, FixedAmount = 50
            });
        });

        //Act
        var balances = await _appService.GetFullAndFinalBalances(new EntityDto(employeeId));

        //Assert
        balances.PendingLoans.Count.ShouldBe(1);
        balances.PendingLoans[0].LoanTypeName.ShouldBe("Car Loan");
        balances.PendingLoans[0].BalanceDueAmount.ShouldBe(500);
        balances.LoanBalanceDueAmount.ShouldBe(500);
    }

    [Fact]
    public async Task Should_Offer_Only_Leavers_Without_A_Full_And_Final_Since_Their_Exit()
    {
        //Arrange
        var settled = SeedTerminatedLeaver();
        var pending = SeedTerminatedLeaver();
        await _appService.CreateOrEdit(new CreateOrEditEmployeeFnFPaymentDto { EmployeeId = settled, CompensationDate = LastDay });

        //Act
        var lookup = await _appService.GetEmployeesForLookup(new GetEmployeeFnFPaymentEmployeesInput());

        //Assert
        lookup.Items.Any(e => e.Id == pending).ShouldBeTrue();
        lookup.Items.Any(e => e.Id == settled).ShouldBeFalse();
    }

    [Fact]
    public async Task Should_Not_Offer_An_Employee_Whose_Exit_Was_Revoked()
    {
        //Arrange
        var seeded = SeedLeaver(JoinDate, LastDay, SeparationType.Termination);
        UsingDbContext(context => context.Set<EmployeeSeparation>().Find(seeded.SeparationId).RevokeDate = LastDay);

        //Act
        var lookup = await _appService.GetEmployeesForLookup(new GetEmployeeFnFPaymentEmployeesInput());

        //Assert
        lookup.Items.Any(e => e.Id == seeded.EmployeeId).ShouldBeFalse();
    }

    [Fact]
    public async Task Should_List_With_Joining_Date_Last_Day_And_Filter()
    {
        //Arrange
        var employeeId = SeedTerminatedLeaver();
        await _appService.CreateOrEdit(new CreateOrEditEmployeeFnFPaymentDto { EmployeeId = employeeId, CompensationDate = LastDay });
        var code = UsingDbContext(context => context.Set<Employee>().Find(employeeId).Code);

        //Act
        var result = await _appService.GetAll(new GetAllEmployeeFnFPaymentsInput { Filter = code, MaxResultCount = 10 });

        //Assert
        result.TotalCount.ShouldBe(1);
        result.Items[0].EmployeeCode.ShouldBe(code);
        result.Items[0].JoiningDate.ShouldBe(JoinDate);
        result.Items[0].LastDayInService.ShouldBe(LastDay);
    }

    [Fact]
    public async Task Should_Return_The_Employee_With_The_Entry_For_Edit()
    {
        //Arrange
        var employeeId = SeedTerminatedLeaver();
        await _appService.CreateOrEdit(new CreateOrEditEmployeeFnFPaymentDto { EmployeeId = employeeId, CompensationDate = LastDay });
        var id = (await _appService.GetAll(new GetAllEmployeeFnFPaymentsInput { EmployeeId = employeeId })).Items[0].Id;

        //Act
        var output = await _appService.GetEmployeeFnFPaymentForEdit(new EntityDto(id));

        //Assert
        output.EmployeeFullNameEn.ShouldBe("Leaver Test");
        output.EmployeeCode.ShouldStartWith("FNF");
    }
}
