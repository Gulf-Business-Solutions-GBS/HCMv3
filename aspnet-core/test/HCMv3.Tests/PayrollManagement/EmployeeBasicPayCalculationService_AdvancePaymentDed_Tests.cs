using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using HCMv3.PayrollManagement;
using HCMv3.PayrollManagement.Services;
using HCMv3.PersonnelAdministration;
using HCMv3.TimeManagement;
using HCMv3.TimeManagement.Services;
using NSubstitute;
using Shouldly;
using Xunit;
using static HCMv3.Tests.PayrollManagement.PayrollEngineFakes;

namespace HCMv3.Tests.PayrollManagement;

/// <summary>
/// Wage code 2005 "Advance Payment Deduction" posted from basic pay on an Advance Leave off-cycle
/// (<see cref="EmployeeBasicPayCalculationService"/>, recovery-period arm). Legacy
/// <c>HCM10.PayrollEngine/EmployeeBasicPayService.cs</c> wraps every <c>Program.AdvancePaymentDed</c> call in
/// <c>if (currWageType.DontImpactNetPay == false)</c> -- lines 781 (CalendarDaysPerMonth), 886
/// (WorkingDaysPerMonth), 944 (FixedDaysPerMonth) and 1006 (FixedAmountPerMonth). A wage type that does not
/// impact net pay was never advanced, so there is nothing to recover; the line itself is still written.
/// </summary>
public class EmployeeBasicPayCalculationService_AdvancePaymentDed_Tests
{
    private const int EmployeeId = 7;
    private const int RegisterId = 500;
    private const int WageTypeId = 100;
    private const double MonthlyRate = 310;

    private static readonly DateTime PayDate = new DateTime(2025, 3, 31);
    private static readonly DateTime OffCyclePaymentDate = new DateTime(2025, 3, 15);

    /// <summary>Minimal in-memory register store (kept nested; sibling files are being edited concurrently).</summary>
    private sealed class RegisterStoreFake : IPayrollRegisterStore
    {
        private int _nextId = 100;

        public List<PayrollRegisterLine> Lines { get; } = new List<PayrollRegisterLine>();

        public Task<List<PayrollRegisterLine>> GetLinesAsync(PayrollRegisterRef register)
            => Task.FromResult(Lines.ToList());

        public Task<PayrollRegisterLine> GetLineAsync(PayrollRegisterRef register, string wageCode)
            => Task.FromResult(Lines.FirstOrDefault(l => l.WageCode == wageCode));

        public Task<PayrollRegisterLine> GetLineByWageTypeIdAsync(PayrollRegisterRef register, int wageTypeId)
            => Task.FromResult(Lines.FirstOrDefault(l => l.WageTypeId == wageTypeId));

        public Task<PayrollRegisterLine> SaveLineAsync(PayrollRegisterRef register, PayrollRegisterLine line, bool deleteWhenAmountIsZero = true)
        {
            var existing = Lines.FirstOrDefault(l => l.WageTypeId == line.WageTypeId);
            if (existing == null)
            {
                existing = new PayrollRegisterLine { Id = _nextId++, WageTypeId = line.WageTypeId, WageCode = line.WageCode };
                Lines.Add(existing);
            }

            existing.Rate = line.Rate;
            existing.Number = line.Number;
            existing.Amount = line.Amount;
            line.Id = existing.Id;
            return Task.FromResult(line);
        }

        public Task DeleteLineAsync(PayrollRegisterRef register, int wageTypeId)
        {
            Lines.RemoveAll(l => l.WageTypeId == wageTypeId);
            return Task.CompletedTask;
        }

        public Task ClearLinesAsync(PayrollRegisterRef register)
        {
            Lines.Clear();
            return Task.CompletedTask;
        }

        public Task SaveDayDetailsAsync(PayrollRegisterRef register, int lineId, IEnumerable<SalaryRegisterDayCount> days)
            => Task.CompletedTask;
    }

    private readonly RegisterStoreFake _store = new RegisterStoreFake();
    private readonly IPayrollAdvancePaymentService _advancePaymentService = Substitute.For<IPayrollAdvancePaymentService>();

    private EmployeeBasicPayCalculationService Build(IPayrollDayCountService dayCountService = null)
    {
        return new EmployeeBasicPayCalculationService(
            Repo(new EmployeeBasicPay
            {
                Id = 1,
                TenantId = 1,
                EmployeeId = EmployeeId,
                StartDate = new DateTime(2020, 1, 1),
                EndDate = new DateTime(2099, 12, 31),
                PayInterval = PayInterval.Monthly
            }),
            Repo(new EmployeeBasicPayDetail
            {
                Id = 1,
                TenantId = 1,
                EmployeeBasicPayId = 1,
                WageTypeId = WageTypeId,
                Amount = MonthlyRate
            }),
            Repo(Enumerable.Empty<EmployeeRemuneration>()),
            Repo(Enumerable.Empty<EmployeeSeparation>()),
            Repo(Enumerable.Empty<EmployeeDutyPeriod>()),
            Repo(Enumerable.Empty<TimeRegister>()),
            _store,
            dayCountService ?? Substitute.For<IPayrollDayCountService>(),
            Substitute.For<ITimeDataService>(),
            Substitute.For<IRosterService>(),
            _advancePaymentService);
    }

    private static WageType Wage(BillingMethod billingMethod, bool dontImpactNetPay) => new WageType
    {
        Id = WageTypeId,
        TenantId = 1,
        Code = "1001",
        NameEn = "Basic",
        BillingType = BillingType.Earning,
        BillingMethod = billingMethod,
        ProrateMethod = ProrateMethod.WorkingDays,
        FixedDays = 26,
        IncludeInBasicPay = true,
        IncludeInAdvancePay = true,
        DontImpactNetPay = dontImpactNetPay,
        Status = true
    };

    /// <summary>Ten worked days in March, read by the CalendarDaysPerMonth branch.</summary>
    private static List<TimeRegister> TenWorkedDays()
        => Enumerable.Range(3, 10)
            .Select(day => new TimeRegister
            {
                TenantId = 1,
                EmployeeId = EmployeeId,
                DayDate = new DateTime(2025, 3, day),
                ActualWorkingDay = 1
            })
            .ToList();

    /// <summary>An Advance Leave off-cycle whose recovery period is March alone (InPeriod == ForPeriod).</summary>
    private static PayrollCalculationContext AdvanceLeaveContext(WageType wageType, List<TimeRegister> rows = null)
    {
        return new PayrollCalculationContext
        {
            EmployeeId = EmployeeId,
            Employee = new Employee { Id = EmployeeId },
            PayDate = PayDate,
            PayStartDate = new DateTime(2025, 3, 1),
            PayInDate = PayDate,
            OffCycleEndDate = PayDate,
            OffCyclePaymentDate = OffCyclePaymentDate,
            OffCycleReason = PayrollOffCycleReasons.AdvanceLeave,
            PayrollRunType = PayrollRunType.OffCycle,
            WageType = wageType,
            TimeRegisterQuery = (rows ?? new List<TimeRegister>()).AsQueryable(),
            Register = new PayrollRegisterRef
            {
                RegisterId = RegisterId,
                Target = PayrollRegisterTarget.Live,
                ForPeriod = PayDate,
                InPeriod = PayDate,
                PayrollRunType = PayrollRunType.OffCycle
            }
        };
    }

    private Task ReceivedNoAdvancePaymentDed()
        => _advancePaymentService.DidNotReceiveWithAnyArgs().AdvancePaymentDedAsync(
            default, default, default, default, default, default, default, default);

    [Fact]
    public async Task Should_Not_Post_2005_For_FixedAmountPerMonth_When_The_WageType_Does_Not_Impact_NetPay()
    {
        await Build().CalculateAsync(AdvanceLeaveContext(Wage(BillingMethod.FixedAmountPerMonth, dontImpactNetPay: true)));

        await ReceivedNoAdvancePaymentDed();
    }

    [Fact]
    public async Task Should_Not_Post_2005_For_CalendarDaysPerMonth_When_The_WageType_Does_Not_Impact_NetPay()
    {
        var rows = TenWorkedDays();

        await Build().CalculateAsync(AdvanceLeaveContext(Wage(BillingMethod.CalendarDaysPerMonth, dontImpactNetPay: true), rows));

        await ReceivedNoAdvancePaymentDed();
    }

    [Fact]
    public async Task Should_Not_Post_2005_For_FixedDaysPerMonth_When_The_WageType_Does_Not_Impact_NetPay()
    {
        var dayCount = Substitute.For<IPayrollDayCountService>();
        dayCount.GetPresentDaysAsync(default, default, default, default, default, default, default)
            .ReturnsForAnyArgs(Task.FromResult(new PresentDaysResult { PresentDays = 13 }));

        await Build(dayCount).CalculateAsync(AdvanceLeaveContext(Wage(BillingMethod.FixedDaysPerMonth, dontImpactNetPay: true)));

        await ReceivedNoAdvancePaymentDed();
    }

    [Fact]
    public async Task Should_Still_Write_The_Basic_Pay_Amount_When_The_WageType_Does_Not_Impact_NetPay()
    {
        await Build().CalculateAsync(AdvanceLeaveContext(Wage(BillingMethod.FixedAmountPerMonth, dontImpactNetPay: true)));

        _store.Lines.Single(l => l.WageTypeId == WageTypeId).Amount.ShouldBe(MonthlyRate);
    }

    [Fact]
    public async Task Should_Post_2005_For_The_Recovery_Month_When_The_WageType_Impacts_NetPay()
    {
        await Build().CalculateAsync(AdvanceLeaveContext(Wage(BillingMethod.FixedAmountPerMonth, dontImpactNetPay: false)));

        await _advancePaymentService.Received(1).AdvancePaymentDedAsync(
            EmployeeId,
            new DateTime(2025, 3, 1),
            OffCyclePaymentDate,
            MonthlyRate,
            PayrollRunType.OffCycle,
            PayrollOffCycleReasons.AdvanceLeave,
            Arg.Any<string>(),
            Arg.Any<PayrollEngineSettings>());
    }
}
