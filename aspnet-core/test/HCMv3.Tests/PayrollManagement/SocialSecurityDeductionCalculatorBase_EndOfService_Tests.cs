using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using HCMv3.GeneralMasterInfo;
using HCMv3.PayrollManagement;
using HCMv3.PayrollManagement.Services;
using HCMv3.PersonnelAdministration;
using HCMv3.SystemSettings;
using NSubstitute;
using Shouldly;
using Xunit;
using static HCMv3.Tests.PayrollManagement.PayrollEngineFakes;

namespace HCMv3.Tests.PayrollManagement;

/// <summary>
/// The End Of Service stop in <see cref="SocialSecurityDeductionCalculatorBase"/> -- legacy
/// <c>GetSocialSecurityDed</c> lines 3025-3030: on an End Of Service off-cycle, nothing is posted when the month end
/// of <c>LastDayInService</c> is before <c>payEndDate</c> (the off-cycle end date when InPeriod == ForPeriod,
/// otherwise the pay date, legacy lines 3020-3023). No other run type is affected.
/// </summary>
// ReSharper disable once InconsistentNaming
public class SocialSecurityDeductionCalculatorBase_EndOfService_Tests
{
    private const int EmployeeId = 7;

    private readonly IPayrollRegisterStore _store = Substitute.For<IPayrollRegisterStore>();
    private readonly IPayrollAdvancePaymentService _advance = Substitute.For<IPayrollAdvancePaymentService>();

    public SocialSecurityDeductionCalculatorBase_EndOfService_Tests()
    {
        // The rate base: one register line on a wage type flagged IncludeInSocialSecurity.
        _store.GetLinesAsync(Arg.Any<PayrollRegisterRef>()).Returns(_ => Task.FromResult(new List<PayrollRegisterLine>
        {
            new PayrollRegisterLine { Id = 99, WageTypeId = 1000, WageCode = "1000", Rate = 1000 }
        }));
        _store.GetLineByWageTypeIdAsync(Arg.Any<PayrollRegisterRef>(), Arg.Any<int>())
            .Returns(_ => Task.FromResult<PayrollRegisterLine>(null));
        _store.SaveLineAsync(Arg.Any<PayrollRegisterRef>(), Arg.Any<PayrollRegisterLine>(), Arg.Any<bool>())
            .Returns(call => Task.FromResult(call.ArgAt<PayrollRegisterLine>(1)));

        _advance.GetRecoveryPeriods(Arg.Any<DateTime>(), Arg.Any<DateTime>()).Returns(call =>
        {
            var start = call.ArgAt<DateTime>(0);
            var end = call.ArgAt<DateTime>(1);
            var periods = new List<DateTime>();
            for (var cursor = new DateTime(start.Year, start.Month, 1); cursor <= end; cursor = cursor.AddMonths(1))
            {
                periods.Add(cursor);
            }

            return periods;
        });
    }

    private EmployeePifssDeductionWageTypeCalculator Build(WageType wageType, params EmployeeSeparation[] separations)
    {
        var calculator = new EmployeePifssDeductionWageTypeCalculator(
            _store, _advance,
            Repo(new EmployeeSocialSecurity
            {
                Id = 1, TenantId = 1, EmployeeId = EmployeeId, SocialSecurityContrib = true,
                StartDate = new DateTime(2000, 1, 1), EndDate = new DateTime(2099, 12, 31)
            }),
            Repo(new SocialSecurity
            {
                Id = 1, TenantId = 1, NationalityId = 11,
                StartDate = new DateTime(2000, 1, 1), EndDate = new DateTime(2099, 12, 31)
            }),
            Repo(new SocialSecurityDetail { Id = 1, SocialSecurityId = 1, MinEarnings = 0, MaxEarnings = 999999, EmployeeContribution = 10 }),
            Repo<SocialSecurityMaritalAllowance>(), Repo<SocialSecurityEducationAllowance>(),
            Repo<EmployeeEducation>(), Repo<EmployeeDependant>(), Repo<EmployeeSponsor>(),
            Repo<MaritalStatus>(),
            Repo(wageType, new WageType { Id = 1000, TenantId = 1, Code = "1000", NameEn = "Basic", IncludeInSocialSecurity = true }));

        calculator.EmployeeSeparationRepository = Repo(separations);
        calculator.EmployeeRejoinRepository = Repo<EmployeeRejoin>();
        return calculator;
    }

    private static WageType Wage()
    {
        return new WageType
        {
            Id = 1, TenantId = 1, Code = "1", NameEn = "Employee PIFSS", BillingType = BillingType.Deduction,
            IncludeInAdvancePay = true, Status = true
        };
    }

    private static EmployeeSeparation SeparatedOn(DateTime lastDayInService)
    {
        return new EmployeeSeparation { Id = 1, TenantId = 1, EmployeeId = EmployeeId, LastDayInService = lastDayInService };
    }

    private static PayrollCalculationContext Context(
        WageType wageType,
        PayrollRunType runType,
        string reason,
        DateTime payDate,
        DateTime offCycleEndDate,
        DateTime forPeriod)
    {
        return new PayrollCalculationContext
        {
            EmployeeId = EmployeeId,
            Employee = new Employee { Id = EmployeeId, TenantId = 1, Code = "E1", NationalityId = 11 },
            PayDate = payDate,
            PayStartDate = new DateTime(payDate.Year, payDate.Month, 1),
            PayInDate = payDate,
            PayrollRunType = runType,
            OffCycleReason = reason,
            OffCycleEndDate = offCycleEndDate,
            WageType = wageType,
            Settings = new PayrollEngineSettings
            {
                SocialSecurityRateRule = SocialSecurityRateRule.WageSalary,
                DecimalInSalaryRegister = 6
            },
            Register = new PayrollRegisterRef
            {
                RegisterId = 900,
                Target = PayrollRegisterTarget.Live,
                InPeriod = payDate,
                ForPeriod = forPeriod,
                PayrollRunType = runType
            }
        };
    }

    private void SavedLine()
    {
        _ = _store.Received(1).SaveLineAsync(Arg.Any<PayrollRegisterRef>(), Arg.Any<PayrollRegisterLine>(), Arg.Any<bool>());
    }

    [Fact]
    public async Task Should_Post_Nothing_On_End_Of_Service_When_Service_Ended_Before_The_OffCycle_End_Month()
    {
        // InPeriod == ForPeriod, so payEndDate is the off-cycle end date (31 Mar). Feb month end < 31 Mar.
        var wage = Wage();
        var payDate = new DateTime(2025, 2, 28);
        var context = Context(wage, PayrollRunType.OffCycle, PayrollOffCycleReasons.EndOfService,
            payDate, offCycleEndDate: new DateTime(2025, 3, 31), forPeriod: payDate);

        await Build(wage, SeparatedOn(new DateTime(2025, 2, 10))).CalculateAsync(context);

        _ = _store.DidNotReceive().SaveLineAsync(Arg.Any<PayrollRegisterRef>(), Arg.Any<PayrollRegisterLine>(), Arg.Any<bool>());
    }

    [Fact]
    public async Task Should_Post_On_End_Of_Service_When_There_Is_No_Separation()
    {
        var wage = Wage();
        var payDate = new DateTime(2025, 2, 28);
        var context = Context(wage, PayrollRunType.OffCycle, PayrollOffCycleReasons.EndOfService,
            payDate, offCycleEndDate: new DateTime(2025, 3, 31), forPeriod: payDate);

        await Build(wage).CalculateAsync(context);

        SavedLine();
    }

    [Fact]
    public async Task Should_Check_Against_The_Pay_Date_When_InPeriod_Differs_From_ForPeriod()
    {
        // Legacy lines 3020-3023: payEndDate stays the pay date (28 Feb) -> Feb month end is not before it.
        var wage = Wage();
        var payDate = new DateTime(2025, 2, 28);
        var context = Context(wage, PayrollRunType.OffCycle, PayrollOffCycleReasons.EndOfService,
            payDate, offCycleEndDate: new DateTime(2025, 3, 31), forPeriod: new DateTime(2025, 1, 31));

        await Build(wage, SeparatedOn(new DateTime(2025, 2, 10))).CalculateAsync(context);

        SavedLine();
    }

    [Fact]
    public async Task Should_Not_Apply_The_Stop_On_A_Regular_Run()
    {
        var wage = Wage();
        var payDate = new DateTime(2025, 3, 31);
        var context = Context(wage, PayrollRunType.Regular, null, payDate, default(DateTime), forPeriod: payDate);

        await Build(wage, SeparatedOn(new DateTime(2025, 1, 15))).CalculateAsync(context);

        SavedLine();
    }

    [Fact]
    public async Task Should_Not_Apply_The_Stop_On_An_Advance_Leave_OffCycle()
    {
        var wage = Wage();
        var payDate = new DateTime(2025, 3, 31);
        var context = Context(wage, PayrollRunType.OffCycle, PayrollOffCycleReasons.AdvanceLeave,
            payDate, offCycleEndDate: payDate, forPeriod: payDate);

        await Build(wage, SeparatedOn(new DateTime(2025, 1, 15))).CalculateAsync(context);

        SavedLine();
    }
}
