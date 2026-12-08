using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using HCMv3.PayrollManagement;
using HCMv3.PayrollManagement.Services;
using HCMv3.PersonnelAdministration;
using HCMv3.SystemSettings;
using HCMv3.SystemSettings.Services;
using HCMv3.TimeManagement;
using HCMv3.TimeManagement.Services;
using NSubstitute;
using Shouldly;
using Xunit;
using static HCMv3.Tests.PayrollManagement.PayrollEngineFakes;

namespace HCMv3.Tests.PayrollManagement;

/// <summary>
/// Which TimeRegister rows <see cref="PayrollDayCountService.GetPresentDaysAsync"/> reads, matched to legacy
/// <c>HCM10.PayrollEngine/Program.cs</c> <c>GetPresentDays</c> (line 4614).
///
/// <para>Legacy reads <c>empTimeRegister</c>, which <c>GetEmployeeTimeRegister</c> (lines 2772-2775) returns
/// UNFILTERED, with the predicate <c>DayDate &gt;= monthStartdate &amp;&amp; DayDate &lt;= monthEnddate</c>
/// (line 4656), AFTER <c>monthEnddate</c> has been cut to <c>offCycleEndDate</c> by the "IsLeaveEnded" check
/// (lines 4644-4653, skipped on End Of Service). So: the month start, not <c>payStartDate</c>, is the lower
/// bound; the truncated month end, not a cache bound, is the upper one; and an End-Of-Service run reads the
/// whole month. The port used to intersect with <c>payStartDate..offCycleEndDate</c> as well.</para>
///
/// <para>February 2024: 29 days, Fridays 2/9/16/23 are week-offs, so a clean month has 25 working days. 4014 is
/// fixed 26 days, prorated by WorkingDays. Every fixed-to-actual setting is off.</para>
/// </summary>
public class PayrollDayCountService_PresentDaysWindow_Tests
{
    private const int EmployeeId = 1;
    private const int RegisterId = 500;
    private const int LeaveTypeId = 1;

    private static readonly DateTime FebStart = new DateTime(2024, 2, 1);
    private static readonly DateTime FebEnd = new DateTime(2024, 2, 29);
    private static readonly DateTime MidFeb = new DateTime(2024, 2, 15);

    private static WageType PresentDaysWageType() => new WageType
    {
        Id = 4014,
        TenantId = 1,
        Code = "4014",
        NameEn = "Present Days",
        BillingMethod = BillingMethod.FixedDaysPerMonth,
        FixedDays = 26,
        ProrateMethod = ProrateMethod.WorkingDays,
        Status = true
    };

    /// <summary>FixedAmountPerMonth: the week-off count is the plain sum of the WeeklyOff column.</summary>
    private static WageType WeeklyOffWageType() => new WageType
    {
        Id = 4008,
        TenantId = 1,
        Code = "4008",
        NameEn = "Weekly Off Days",
        BillingMethod = BillingMethod.FixedAmountPerMonth,
        Status = true
    };

    private static AbsenceType PaidLeave() => new AbsenceType
    {
        Id = LeaveTypeId,
        TenantId = 1,
        Code = "1",
        NameEn = "Annual Leave",
        NameAr = "Annual Leave",
        IsPaid = true,
        IsActive = true
    };

    private static EmployeeContract Contract(DateTime endDate) => new EmployeeContract
    {
        Id = 1,
        TenantId = 1,
        EmployeeId = EmployeeId,
        StartDate = new DateTime(2020, 1, 1),
        EndDate = endDate
    };

    private static SalaryRegister Register(PayrollRunType runType) => new SalaryRegister
    {
        Id = RegisterId,
        TenantId = 1,
        EmployeeId = EmployeeId,
        ForPeriod = FebEnd,
        InPeriod = FebEnd,
        PayrollRunType = runType
    };

    /// <summary>One row per February day: Fridays week-off, the given dates leave days, everything else worked.</summary>
    private static List<TimeRegister> February(params int[] leaveDays)
    {
        var rows = new List<TimeRegister>();
        var id = 1;

        for (var date = FebStart; date <= FebEnd; date = date.AddDays(1))
        {
            var isWeeklyOff = date.DayOfWeek == DayOfWeek.Friday;
            var isLeave = leaveDays.Contains(date.Day);

            rows.Add(new TimeRegister
            {
                Id = id++,
                TenantId = 1,
                EmployeeId = EmployeeId,
                DayDate = date,
                WeeklyOff = isWeeklyOff ? 1 : 0,
                ActualWorkingDay = !isWeeklyOff && !isLeave ? 1 : 0,
                LeaveDay = isLeave ? 1 : 0,
                LeaveTypeId = isLeave ? LeaveTypeId : (int?)null
            });
        }

        return rows;
    }

    private static IPayrollDayCountService Build(List<TimeRegister> rows, PayrollRunType runType, EmployeeContract contract)
    {
        var settingsAccessor = Substitute.For<ISysSettingsAccessor>();
        settingsAccessor.GetTimeSettingsAsync().Returns(Task.FromResult<ManageTimeSettings>(null));
        settingsAccessor.GetPayrollSettingsAsync().Returns(Task.FromResult<ManagePayrollSettings>(null));

        return new PayrollDayCountService(
            Repo(rows),
            Repo(PresentDaysWageType(), WeeklyOffWageType()),
            Repo(PaidLeave()),
            Repo(Register(runType)),
            Repo(Enumerable.Empty<SalaryRegisterDetail>()),
            Repo(Enumerable.Empty<PayrollArea>()),
            Repo(contract),
            Repo(Enumerable.Empty<EmployeeAbsence>()),
            Repo(Enumerable.Empty<EmployeeDutyPeriod>()),
            Repo(Enumerable.Empty<EmployeeTimePolicy>()),
            settingsAccessor,
            Substitute.For<IRosterService>());
    }

    /// <summary>
    /// End Of Service skips the IsLeaveEnded cut (legacy line 4648), so the whole month is read and a leave
    /// taken AFTER the off-cycle end date still reduces the fixed days: 26 - 3 = 23. Capping the rows at
    /// offCycleEndDate (the old port) saw no leave and paid the full 26.
    /// </summary>
    [Fact]
    public async Task Should_Count_Leave_After_The_OffCycleEndDate_On_An_EndOfService_Run()
    {
        var service = Build(February(20, 21, 22), PayrollRunType.OffCycle, Contract(new DateTime(2030, 12, 31)));

        var result = await service.GetPresentDaysAsync(
            EmployeeId, FebStart, FebEnd, RegisterId, PayrollRunType.OffCycle, MidFeb,
            PayrollDayCountOffCycleReasons.EndOfService);

        result.PresentDays.ShouldBe(23);
    }

    /// <summary>
    /// The fixed-days off-cycle month that flips to actual days (contract ends mid-month, legacy lines
    /// 4688-4746) sums ActualWorkingDay + PublicHoliday over the rows ALREADY read -- and on End Of Service those
    /// are the whole month (the contract cut at line 4745 comes after the read at line 4656). So the working
    /// days after offCycleEndDate count: 25, not the 13 up to 15/02. Odd, but that is legacy.
    /// </summary>
    [Fact]
    public async Task Should_Count_Working_Days_After_The_OffCycleEndDate_In_The_Actual_Days_Branch_On_An_EndOfService_Run()
    {
        var service = Build(February(), PayrollRunType.OffCycle, Contract(MidFeb));

        var result = await service.GetPresentDaysAsync(
            EmployeeId, FebStart, FebEnd, RegisterId, PayrollRunType.OffCycle, MidFeb,
            PayrollDayCountOffCycleReasons.EndOfService);

        result.PresentDays.ShouldBe(25);
    }

    /// <summary>
    /// Advance Leave is NOT End Of Service, so legacy cuts monthEnddate to offCycleEndDate (lines 4644-4653)
    /// BEFORE reading the rows: the working days after 15/02 are not read and the actual-days branch pays
    /// 13 (15 days less the Fridays 2 and 9). Unchanged by the window fix, and correct per legacy.
    /// </summary>
    [Fact]
    public async Task Should_Stop_Reading_At_The_OffCycleEndDate_On_An_AdvanceLeave_Run()
    {
        var service = Build(February(), PayrollRunType.OffCycle, Contract(new DateTime(2030, 12, 31)));

        var result = await service.GetPresentDaysAsync(
            EmployeeId, FebStart, FebEnd, RegisterId, PayrollRunType.OffCycle, MidFeb,
            PayrollDayCountOffCycleReasons.AdvanceLeave);

        result.PresentDays.ShouldBe(13);
    }

    /// <summary>
    /// payStartDate only seeds the recovery month (legacy lines 4630-4633); the rows start at the 1st (line
    /// 4656). A leave on 5-7/02 before a mid-month payStartDate of 10/02 therefore still counts: 26 - 3 = 23.
    /// </summary>
    [Fact]
    public async Task Should_Read_From_The_Month_Start_Not_From_A_MidMonth_PayStartDate()
    {
        var service = Build(February(5, 6, 7), PayrollRunType.Regular, Contract(new DateTime(2030, 12, 31)));

        var result = await service.GetPresentDaysAsync(
            EmployeeId, new DateTime(2024, 2, 10), FebEnd, RegisterId, PayrollRunType.Regular, FebEnd,
            offCycleReason: string.Empty);

        result.PresentDays.ShouldBe(23);
    }
}
