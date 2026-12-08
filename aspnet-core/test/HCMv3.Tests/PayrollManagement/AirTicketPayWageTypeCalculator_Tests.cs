using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Threading.Tasks;
using Abp.Domain.Entities;
using Abp.Domain.Repositories;
using HCMv3.GeneralMasterInfo.Services;
using HCMv3.PayrollManagement;
using HCMv3.PayrollManagement.Services;
using HCMv3.PersonnelAdministration;
using HCMv3.Workflow;
using NSubstitute;
using Shouldly;
using Xunit;

namespace HCMv3.Tests.PayrollManagement;

/// <summary>
/// <b>Air Ticket Pay</b> -- legacy <c>GetAirTicketPay</c>
/// (<c>HCM10.PayrollEngine/EmployeeCalculatedPayService.cs</c> lines 58-69 and 1200-1341; simulation copy
/// lines 4282-4293 and 5210-5341).
///
/// <para>Fixture: employee 18 in sub-group 4, which prices tickets by <see cref="AirTicketPayType.FixAmount"/>
/// at 150.500 per ticket for ticket type 1 all of 2024; ticket type 1 is linked to earning wage type 600. A
/// ticket with Compensate 2 therefore pays 2 x 150.500 = 301.000. The REAL <see cref="AirTicketRateService"/>
/// is used, so the rate arithmetic is legacy's own <c>GetAirTicketRate</c>.</para>
///
/// <para>The tests named <c>Legacy_...</c> pin behaviour that looks odd but is what legacy does: do not "fix"
/// them without a business decision.</para>
/// </summary>
// ReSharper disable once InconsistentNaming
public class AirTicketPayWageTypeCalculator_Tests
{
    private const int EmployeeId = 18;
    private const int OtherEmployeeId = 19;
    private const int RegisterId = 800;
    private const int TicketWageTypeId = 600;
    private const int TicketTypeId = 1;
    private const int SubGroupId = 4;
    private const double FixRate = 150.5;

    private static readonly DateTime JuneEnd = new DateTime(2024, 6, 30);

    #region << Fakes >>

    private static IRepository<TEntity> Repo<TEntity>(List<TEntity> items) where TEntity : class, IEntity<int>
    {
        var repository = Substitute.For<IRepository<TEntity>>();
        repository.GetAll().Returns(_ => items.AsQueryable());
        repository.GetAllIncluding(Arg.Any<Expression<Func<TEntity, object>>[]>())
            .Returns(_ => items.AsQueryable());
        return repository;
    }

    private sealed class FakeRegisterStore : IPayrollRegisterStore
    {
        private int _nextId = 1;

        public List<PayrollRegisterLine> Lines { get; } = new List<PayrollRegisterLine>();

        public List<PayrollRegisterTarget> SavedTo { get; } = new List<PayrollRegisterTarget>();

        public Task<List<PayrollRegisterLine>> GetLinesAsync(PayrollRegisterRef register)
            => Task.FromResult(Lines.ToList());

        public Task<PayrollRegisterLine> GetLineAsync(PayrollRegisterRef register, string wageCode)
            => Task.FromResult(Lines.FirstOrDefault(l => l.WageCode == wageCode));

        public Task<PayrollRegisterLine> GetLineByWageTypeIdAsync(PayrollRegisterRef register, int wageTypeId)
            => Task.FromResult(Lines.FirstOrDefault(l => l.WageTypeId == wageTypeId));

        public Task<PayrollRegisterLine> SaveLineAsync(
            PayrollRegisterRef register, PayrollRegisterLine line, bool deleteWhenAmountIsZero = true)
        {
            SavedTo.Add(register.Target);

            var existing = Lines.FirstOrDefault(l => l.WageTypeId == line.WageTypeId);
            if (deleteWhenAmountIsZero && line.Amount == 0)
            {
                if (existing != null)
                {
                    Lines.Remove(existing);
                }

                return Task.FromResult<PayrollRegisterLine>(null);
            }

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

    /// <summary>
    /// Records every 2005 posting (including zeros, which the real service ignores) and uses the REAL
    /// month-splitting helper, so off-cycle windows span months as they do in the engine.
    /// </summary>
    private sealed class RecordingAdvancePaymentService : IPayrollAdvancePaymentService
    {
        public List<(DateTime PaymentDate, double Amount)> Postings { get; } = new List<(DateTime, double)>();

        public Task AdvancePaymentDedAsync(int employeeId, DateTime paymentDate, DateTime offCyclePaymentDate,
            double amount, PayrollRunType payrollRunType, string offCycleReason, string advancePayComment,
            PayrollEngineSettings settings)
        {
            Postings.Add((paymentDate, amount));
            return Task.CompletedTask;
        }

        public List<DateTime> GetRecoveryPeriods(DateTime payStartDate, DateTime payEndDate)
            => EmployeeBasicPayCalculationService.GetRecoveryPeriods(payStartDate, payEndDate);

        public Task<int> DeleteAdvancePaymentDedAsync(int employeeId, DateTime offCyclePaymentDate) => Task.FromResult(0);

        public Task<int> ZeroFutureAdvanceRecoveryAsync(int employeeId, DateTime payDate, bool hasAdvancePaidLeaveOnPayDate)
            => Task.FromResult(0);

        public Task<int> ZeroAdvanceRecoveryInWindowAsync(int employeeId, DateTime payStartDate, DateTime offCycleEndDate)
            => Task.FromResult(0);

        public Task<int> ZeroLastMonthRecoveryAsync(int employeeId, DateTime payDate) => Task.FromResult(0);
    }

    private sealed class Harness
    {
        public FakeRegisterStore Store { get; } = new FakeRegisterStore();

        public RecordingAdvancePaymentService AdvancePayment { get; } = new RecordingAdvancePaymentService();

        public List<TicketType> TicketTypes { get; } = new List<TicketType> { TicketTypeLinked(TicketTypeId) };

        public List<EmployeeTicket> Tickets { get; } = new List<EmployeeTicket>();

        public List<EmployeeTktAdjustment> Adjustments { get; } = new List<EmployeeTktAdjustment>();

        public List<EmployeeSubGroup> SubGroups { get; } = new List<EmployeeSubGroup>
        {
            new EmployeeSubGroup
            {
                Id = SubGroupId, Code = "4", NameEn = "Staff", NameAr = "Staff",
                AirTicketPayType = AirTicketPayType.FixAmount
            }
        };

        public List<EmployeeSubGroupTicket> SubGroupTickets { get; } = new List<EmployeeSubGroupTicket>
        {
            new EmployeeSubGroupTicket
            {
                Id = 1, EmployeeSubGroupId = SubGroupId, TicketTypeId = TicketTypeId,
                StartDate = new DateTime(2024, 1, 1), EndDate = new DateTime(9999, 12, 31),
                FixAmount = FixRate, MaxAmount = 200
            }
        };

        /// <summary>What the sub-group resolver answers; <c>null</c> = no covering org assignment.</summary>
        public int? ResolvedSubGroupId { get; set; } = SubGroupId;

        public IRepository<EmployeeTicket> TicketRepository { get; }

        public IRepository<EmployeeTktAdjustment> AdjustmentRepository { get; }

        public AirTicketPayWageTypeCalculator Calculator { get; }

        public Harness(IPayrollAdvancePaymentService advancePayment = null)
        {
            TicketRepository = Repo(Tickets);
            AdjustmentRepository = Repo(Adjustments);

            var subGroupResolver = Substitute.For<IEmployeeSubGroupResolver>();
            subGroupResolver.GetEmployeeSubGroupIdAsync(Arg.Any<int>(), Arg.Any<DateTime>())
                .Returns(_ => Task.FromResult(ResolvedSubGroupId));

            var ticketTypeRepository = Repo(TicketTypes);

            var rateService = new AirTicketRateService(
                subGroupResolver,
                Repo(SubGroups),
                Repo(SubGroupTickets),
                Repo(new List<EmployeeTicketRoute>()),
                Repo(new List<EmployeeDependant>()),
                Repo(new List<TicketPaxType>()),
                Repo(new List<TicketFare>()),
                ticketTypeRepository);

            Calculator = new AirTicketPayWageTypeCalculator(
                Store,
                advancePayment ?? AdvancePayment,
                rateService,
                ticketTypeRepository,
                TicketRepository,
                AdjustmentRepository);
        }

        public EmployeeTicket AddTicket(
            DateTime paymentDate,
            double compensate,
            double amount = 0,
            bool overrideAmount = false,
            TicketPaymentType paymentType = TicketPaymentType.PayWithPayroll,
            int employeeId = EmployeeId,
            int ticketTypeId = TicketTypeId,
            RequestStatus? status = null)
        {
            var ticket = new EmployeeTicket
            {
                Id = Tickets.Count + 1,
                EmployeeId = employeeId,
                TicketTypeId = ticketTypeId,
                TicketDate = paymentDate,
                PaymentDate = paymentDate,
                Compensate = compensate,
                Amount = amount,
                OverrideAmount = overrideAmount,
                TicketPaymentType = paymentType,
                WorkflowStatus = status
            };
            Tickets.Add(ticket);
            return ticket;
        }

        public EmployeeTktAdjustment AddAdjustment(
            DateTime effectiveDate,
            double quotaAdjusted,
            AdjustmentType adjustmentType = AdjustmentType.Encashment,
            TicketPaymentType paymentType = TicketPaymentType.PayWithPayroll)
        {
            var adjustment = new EmployeeTktAdjustment
            {
                Id = Adjustments.Count + 1,
                EmployeeId = EmployeeId,
                TicketTypeId = TicketTypeId,
                AdjustmentType = adjustmentType,
                EffectiveDate = effectiveDate,
                QuotaAdjusted = quotaAdjusted,
                TicketPaymentType = paymentType
            };
            Adjustments.Add(adjustment);
            return adjustment;
        }

        public PayrollRegisterLine Line => Store.Lines.FirstOrDefault(l => l.WageTypeId == TicketWageTypeId);

        public double? PostedAmount => Line?.Amount;
    }

    private static TicketType TicketTypeLinked(int id) => new TicketType
    {
        Id = id, Code = id.ToString(), NameEn = "Ticket " + id, NameAr = "Ticket " + id,
        WageTypeId = TicketWageTypeId
    };

    private static WageType TicketWageType(bool includeInAdvancePay = false, bool dontImpactNetPay = false) => new WageType
    {
        Id = TicketWageTypeId,
        Code = "1040",
        NameEn = "Air Ticket Pay",
        BillingType = BillingType.Earning,
        IncludeInAdvancePay = includeInAdvancePay,
        DontImpactNetPay = dontImpactNetPay
    };

    private static PayrollCalculationContext RegularContext(DateTime? payDate = null, DateTime? inPeriod = null)
    {
        var pay = payDate ?? JuneEnd;
        return new PayrollCalculationContext
        {
            EmployeeId = EmployeeId,
            PayDate = pay,
            PayStartDate = new DateTime(pay.Year, pay.Month, 1),
            PayInDate = inPeriod ?? pay,
            OffCycleEndDate = inPeriod ?? pay,
            PayrollRunType = PayrollRunType.Regular,
            WageType = TicketWageType(),
            Register = new PayrollRegisterRef
            {
                RegisterId = RegisterId,
                Target = PayrollRegisterTarget.Live,
                ForPeriod = pay,
                InPeriod = inPeriod ?? pay,
                PayrollRunType = PayrollRunType.Regular
            }
        };
    }

    private static PayrollCalculationContext OffCycleContext(
        string reason,
        DateTime offCycleEndDate,
        bool includeInAdvancePay = true,
        bool dontImpactNetPay = false,
        DateTime? payDate = null,
        DateTime? inPeriod = null)
    {
        var pay = payDate ?? JuneEnd;
        return new PayrollCalculationContext
        {
            EmployeeId = EmployeeId,
            PayDate = pay,
            PayStartDate = new DateTime(pay.Year, pay.Month, 1),
            PayInDate = inPeriod ?? pay,
            OffCycleEndDate = offCycleEndDate,
            OffCyclePaymentDate = new DateTime(2024, 6, 20),
            PayrollRunType = PayrollRunType.OffCycle,
            OffCycleReason = reason,
            WageType = TicketWageType(includeInAdvancePay, dontImpactNetPay),
            Register = new PayrollRegisterRef
            {
                RegisterId = RegisterId,
                Target = PayrollRegisterTarget.Live,
                ForPeriod = pay,
                InPeriod = inPeriod ?? pay,
                PayrollRunType = PayrollRunType.OffCycle
            }
        };
    }

    private static WageTypeCalculatorResolver BuildResolver(IWageTypeCalculator calculator)
    {
        return new WageTypeCalculatorResolver(
            new[] { calculator },
            Repo(new List<WageTypeException>()),
            Repo(new List<SalaryRegisterDetail>()),
            Repo(new List<EmployeeSeparation>()),
            Repo(new List<EmployeeRejoin>()));
    }

    #endregion

    #region << Dispatch >>

    [Fact]
    public void Should_Claim_A_Wage_Type_Linked_To_A_Ticket_Type()
    {
        var harness = new Harness();

        harness.Calculator.ClaimsWageType(TicketWageTypeId).ShouldBeTrue();
        harness.Calculator.ClaimsWageType(TicketWageTypeId + 1).ShouldBeFalse();
    }

    [Fact]
    public void Should_Not_Claim_Anything_For_A_Ticket_Type_Without_A_Wage_Type()
    {
        // Legacy Program.cs line 2730: TicketTypeList = ...Where(r => r.WageType != null).
        var harness = new Harness();
        harness.TicketTypes.Clear();
        harness.TicketTypes.Add(new TicketType { Id = 5, Code = "5", NameEn = "Unlinked", NameAr = "Unlinked", WageTypeId = null });

        harness.Calculator.ClaimsWageType(TicketWageTypeId).ShouldBeFalse();
    }

    [Fact]
    public void Should_Declare_No_Wage_Code()
    {
        new Harness().Calculator.WageCode.ShouldBeNull();
    }

    [Fact]
    public async Task Resolver_Should_Dispatch_A_Ticket_Linked_Wage_Type_To_This_Rule()
    {
        var harness = new Harness();
        harness.AddTicket(new DateTime(2024, 6, 10), compensate: 2);
        var resolver = BuildResolver(harness.Calculator);
        var context = RegularContext();

        resolver.HasCalculatorFor(context.WageType).ShouldBeTrue();
        (await resolver.TryCalculateAsync(context)).ShouldBeTrue();

        harness.PostedAmount.ShouldBe(301);
    }

    #endregion

    #region << Holds >>

    [Fact]
    public async Task Should_Pay_Nothing_When_Air_Ticket_Pay_Is_On_Hold()
    {
        // Legacy line 62: if (!onHold_AirTicketPay) GetAirTicketPay(...).
        var harness = new Harness();
        harness.AddTicket(new DateTime(2024, 6, 10), compensate: 2);
        var context = RegularContext();
        context.OnHold.AirTicketPay = true;

        await harness.Calculator.CalculateAsync(context);

        harness.PostedAmount.ShouldBeNull();
        harness.AdvancePayment.Postings.ShouldBeEmpty();
    }

    [Fact]
    public async Task Should_Still_Pay_When_Only_All_Earnings_Are_On_Hold()
    {
        // Legacy lines 58-69: the Air Ticket region does NOT call IsOnHold(currWageType, onHold_AllEarnings, ...),
        // unlike the Violation Deduction region right above it (line 48). Only the air-ticket hold stops it.
        var harness = new Harness();
        harness.AddTicket(new DateTime(2024, 6, 10), compensate: 2);
        var context = RegularContext();
        context.OnHold.AllEarnings = true;

        await harness.Calculator.CalculateAsync(context);

        harness.PostedAmount.ShouldBe(301);
    }

    #endregion

    #region << Regular run: amount, count, rate >>

    [Fact]
    public async Task Should_Pay_Compensate_Times_Rate_On_A_Regular_Run()
    {
        var harness = new Harness();
        harness.AddTicket(new DateTime(2024, 6, 10), compensate: 2);

        await harness.Calculator.CalculateAsync(RegularContext());

        harness.Line.ShouldNotBeNull();
        harness.Line.Number.ShouldBe(2);
        harness.Line.Rate.ShouldBe(FixRate);
        harness.Line.Amount.ShouldBe(301);
        harness.Line.WageCode.ShouldBe("1040");
    }

    [Fact]
    public async Task Should_Price_By_Actual_Amount_When_The_Sub_Group_Pays_Actual()
    {
        // GetAirTicketRate ActualAmount arm (legacy lines 1377-1395): rate = Round(Amount / Compensate, 3).
        var harness = new Harness();
        harness.SubGroups[0].AirTicketPayType = AirTicketPayType.ActualAmount;
        harness.AddTicket(new DateTime(2024, 6, 10), compensate: 2, amount: 500);

        await harness.Calculator.CalculateAsync(RegularContext());

        harness.Line.Rate.ShouldBe(250);
        harness.Line.Number.ShouldBe(2);
        harness.Line.Amount.ShouldBe(500);
    }

    [Fact]
    public async Task Legacy_Should_Round_Each_Ticket_Amount_To_3_Decimals_But_Not_The_Rate()
    {
        // Legacy line 1254: Math.Round(rate * count, 3); the rate itself is stored unrounded (line 1322) on the
        // FixAmount arm, which does not round (line 1372).
        var harness = new Harness();
        harness.SubGroupTickets[0].FixAmount = 10.12345;
        harness.AddTicket(new DateTime(2024, 6, 10), compensate: 1);

        await harness.Calculator.CalculateAsync(RegularContext());

        harness.Line.Amount.ShouldBe(10.123, 0.0000001);
        harness.Line.Rate.ShouldBe(10.12345, 0.0000001);
    }

    [Fact]
    public async Task Legacy_Should_Pay_An_Override_Ticket_Its_Keyed_In_Amount_With_No_Count_Or_Rate()
    {
        // Legacy lines 1263-1267: OverrideAmount == true adds empTicket.Amount and nothing else.
        var harness = new Harness();
        harness.AddTicket(new DateTime(2024, 6, 10), compensate: 3, amount: 333, overrideAmount: true);

        await harness.Calculator.CalculateAsync(RegularContext());

        harness.Line.Amount.ShouldBe(333);
        harness.Line.Number.ShouldBe(0);
        harness.Line.Rate.ShouldBe(0);
    }

    [Fact]
    public async Task Legacy_Should_Show_The_First_Non_Zero_Rate_On_The_Line_Not_An_Average()
    {
        // Legacy line 1257: TotalAirTicketRate = (TotalAirTicketRate == 0) ? AirTicketRate : TotalAirTicketRate.
        var harness = new Harness();
        harness.SubGroups[0].AirTicketPayType = AirTicketPayType.ActualAmount;
        harness.AddTicket(new DateTime(2024, 6, 5), compensate: 1, amount: 300);    // rate 300
        harness.AddTicket(new DateTime(2024, 6, 25), compensate: 2, amount: 400);   // rate 200

        await harness.Calculator.CalculateAsync(RegularContext());

        harness.Line.Rate.ShouldBe(300);
        harness.Line.Number.ShouldBe(3);
        harness.Line.Amount.ShouldBe(700);
    }

    [Fact]
    public async Task Should_Add_Encashment_Adjustments_At_The_Ticket_Rate()
    {
        // Legacy lines 1270-1297: count = Sum(QuotaAdjusted) of the month's Encashment rows.
        var harness = new Harness();
        harness.AddTicket(new DateTime(2024, 6, 10), compensate: 2);    // 301.000
        harness.AddAdjustment(new DateTime(2024, 6, 15), 1);            // the month's adjustments are summed
        harness.AddAdjustment(new DateTime(2024, 6, 16), 0.5);          // first: 1.5 x 150.500 = 225.750

        await harness.Calculator.CalculateAsync(RegularContext());

        harness.Line.Number.ShouldBe(3.5);
        harness.Line.Amount.ShouldBe(526.75, 0.0000001);
        harness.Line.Rate.ShouldBe(FixRate);
    }

    [Fact]
    public async Task Should_Ignore_Ticket_Adjustments_That_Are_Not_Encashment()
    {
        // Legacy line 1273: AdjustmentType == Encashment.
        var harness = new Harness();
        harness.AddAdjustment(new DateTime(2024, 6, 15), 2, AdjustmentType.Adjust);
        harness.AddAdjustment(new DateTime(2024, 6, 15), 2, AdjustmentType.Fractional);
        harness.AddAdjustment(new DateTime(2024, 6, 15), 2, AdjustmentType.NoImpactOnQuota);

        await harness.Calculator.CalculateAsync(RegularContext());

        harness.PostedAmount.ShouldBeNull();
    }

    [Fact]
    public async Task Legacy_Should_Price_An_Encashment_Adjustment_As_Of_The_Month_End()
    {
        // Legacy line 1287: GetAirTicketRate(objectSpace, emp, MonthEnd, ...) -- not the EffectiveDate.
        var harness = new Harness();
        harness.SubGroupTickets[0].EndDate = new DateTime(2024, 6, 20);
        harness.SubGroupTickets[0].FixAmount = 100;
        harness.SubGroupTickets.Add(new EmployeeSubGroupTicket
        {
            Id = 2, EmployeeSubGroupId = SubGroupId, TicketTypeId = TicketTypeId,
            StartDate = new DateTime(2024, 6, 21), EndDate = new DateTime(9999, 12, 31), FixAmount = FixRate
        });
        harness.AddAdjustment(new DateTime(2024, 6, 15), 1);

        await harness.Calculator.CalculateAsync(RegularContext());

        harness.Line.Amount.ShouldBe(FixRate);
    }

    [Fact]
    public async Task Should_Throw_When_The_Employee_Has_No_Sub_Group()
    {
        // Legacy lines 1349-1353: throw new Exception("EmployeeSubGroup Not found.").
        var harness = new Harness { ResolvedSubGroupId = null };
        harness.AddTicket(new DateTime(2024, 6, 10), compensate: 2);

        await Should.ThrowAsync<InvalidOperationException>(() => harness.Calculator.CalculateAsync(RegularContext()));
    }

    #endregion

    #region << Which tickets >>

    [Fact]
    public async Task Should_Not_Pay_Another_Employees_Ticket()
    {
        var harness = new Harness();
        harness.AddTicket(new DateTime(2024, 6, 10), compensate: 2, employeeId: OtherEmployeeId);

        await harness.Calculator.CalculateAsync(RegularContext());

        harness.PostedAmount.ShouldBeNull();
    }

    [Fact]
    public async Task Should_Not_Pay_A_Ticket_Paid_Outside_The_Pay_Month()
    {
        var harness = new Harness();
        harness.AddTicket(new DateTime(2024, 5, 31), compensate: 2);
        harness.AddTicket(new DateTime(2024, 7, 1), compensate: 2);

        await harness.Calculator.CalculateAsync(RegularContext());

        harness.PostedAmount.ShouldBeNull();
    }

    [Fact]
    public async Task Should_Pay_Both_Payment_Types_On_A_Regular_Run()
    {
        // The PayInAdvance filter (legacy lines 1241-1242) applies to off-cycle current-period runs only.
        var harness = new Harness();
        harness.AddTicket(new DateTime(2024, 6, 10), compensate: 1, paymentType: TicketPaymentType.PayWithPayroll);
        harness.AddTicket(new DateTime(2024, 6, 11), compensate: 1, paymentType: TicketPaymentType.PayInAdvance);

        await harness.Calculator.CalculateAsync(RegularContext());

        harness.PostedAmount.ShouldBe(301);
    }

    [Fact]
    public async Task Legacy_Should_Pay_Only_The_First_Ticket_Type_Linked_To_The_Wage_Type()
    {
        // Legacy line 59: TicketTypeList.Where(r => r.WageType.Oid == currWageType.Oid).FirstOrDefault().
        var harness = new Harness();
        harness.TicketTypes.Add(TicketTypeLinked(2));
        harness.SubGroupTickets.Add(new EmployeeSubGroupTicket
        {
            Id = 2, EmployeeSubGroupId = SubGroupId, TicketTypeId = 2,
            StartDate = new DateTime(2024, 1, 1), EndDate = new DateTime(9999, 12, 31), FixAmount = 80
        });
        harness.AddTicket(new DateTime(2024, 6, 10), compensate: 2, ticketTypeId: TicketTypeId);   // 301.000, paid
        harness.AddTicket(new DateTime(2024, 6, 12), compensate: 1, ticketTypeId: 2);              // never paid

        await harness.Calculator.CalculateAsync(RegularContext());

        harness.PostedAmount.ShouldBe(301);
    }

    [Theory]
    [InlineData(RequestStatus.Open)]
    [InlineData(RequestStatus.Rejected)]
    [InlineData(RequestStatus.Draft)]
    public async Task Should_Not_Pay_A_Ticket_That_Is_Not_Approved(RequestStatus status)
    {
        var harness = new Harness();
        harness.AddTicket(new DateTime(2024, 6, 10), compensate: 2, status: status);

        await harness.Calculator.CalculateAsync(RegularContext());

        harness.PostedAmount.ShouldBeNull();
    }

    [Theory]
    [InlineData(RequestStatus.Approved)]
    [InlineData(RequestStatus.Closed)]
    public async Task Should_Pay_An_Approved_Or_Closed_Ticket(RequestStatus status)
    {
        var harness = new Harness();
        harness.AddTicket(new DateTime(2024, 6, 10), compensate: 2, status: status);

        await harness.Calculator.CalculateAsync(RegularContext());

        harness.PostedAmount.ShouldBe(301);
    }

    #endregion

    #region << Register line and side effects >>

    [Fact]
    public async Task Legacy_Should_Leave_An_Existing_Line_For_The_Wage_Type_Untouched()
    {
        // Legacy lines 1314-1334: the line is written only when none exists yet -- no overwrite, no add.
        var harness = new Harness();
        harness.Store.Lines.Add(new PayrollRegisterLine { Id = 99, WageTypeId = TicketWageTypeId, WageCode = "1040", Amount = 7 });
        harness.AddTicket(new DateTime(2024, 6, 10), compensate: 2);

        await harness.Calculator.CalculateAsync(RegularContext());

        harness.PostedAmount.ShouldBe(7);
        harness.Store.SavedTo.ShouldBeEmpty();
    }

    [Fact]
    public async Task Should_Write_No_Line_When_There_Are_No_Tickets()
    {
        var harness = new Harness();

        await harness.Calculator.CalculateAsync(RegularContext());

        harness.Store.Lines.ShouldBeEmpty();
    }

    [Fact]
    public async Task Should_Write_Nothing_To_The_Tickets_Or_Adjustments()
    {
        // Legacy sets no "paid" flag on the ticket or the adjustment.
        var harness = new Harness();
        harness.AddTicket(new DateTime(2024, 6, 10), compensate: 2);
        harness.AddAdjustment(new DateTime(2024, 6, 15), 1);

        await harness.Calculator.CalculateAsync(RegularContext());

        await harness.TicketRepository.DidNotReceiveWithAnyArgs().UpdateAsync(default(EmployeeTicket));
        await harness.TicketRepository.DidNotReceiveWithAnyArgs().InsertAsync(default(EmployeeTicket));
        await harness.AdjustmentRepository.DidNotReceiveWithAnyArgs().UpdateAsync(default(EmployeeTktAdjustment));
    }

    [Fact]
    public async Task Regular_Run_Should_Not_Post_Advance_Payment_Deduction()
    {
        var harness = new Harness();
        harness.AddTicket(new DateTime(2024, 6, 10), compensate: 2);

        await harness.Calculator.CalculateAsync(RegularContext());

        harness.AdvancePayment.Postings.ShouldBeEmpty();
    }

    [Fact]
    public async Task Retro_Period_Of_A_Regular_Run_Should_Pay_The_Tickets_Of_The_Retro_Month()
    {
        // Retro: PayDate is the retro month's end (May), the register is paid in June.
        var harness = new Harness();
        harness.AddTicket(new DateTime(2024, 5, 12), compensate: 1);    // 150.500, May
        harness.AddTicket(new DateTime(2024, 6, 10), compensate: 2);    // June -- not this period

        await harness.Calculator.CalculateAsync(RegularContext(new DateTime(2024, 5, 31), inPeriod: JuneEnd));

        harness.PostedAmount.ShouldBe(FixRate);
    }

    #endregion

    #region << Off-cycle >>

    [Fact]
    public async Task Advance_Leave_Off_Cycle_Should_Pay_Nothing_When_The_Wage_Type_Is_Not_Included_In_Advance_Pay()
    {
        var harness = new Harness();
        harness.AddTicket(new DateTime(2024, 6, 10), compensate: 2, paymentType: TicketPaymentType.PayInAdvance);

        await harness.Calculator.CalculateAsync(
            OffCycleContext(PayrollOffCycleReasons.AdvanceLeave, new DateTime(2024, 6, 30), includeInAdvancePay: false));

        harness.PostedAmount.ShouldBeNull();
        harness.AdvancePayment.Postings.ShouldBeEmpty();
    }

    [Fact]
    public async Task Advance_Leave_Off_Cycle_Should_Pay_Advance_Tickets_Up_To_The_Off_Cycle_End_And_Post_Each_Month_To_2005()
    {
        var harness = new Harness();
        harness.AddTicket(new DateTime(2024, 6, 10), compensate: 1, paymentType: TicketPaymentType.PayInAdvance);   // 150.500
        harness.AddTicket(new DateTime(2024, 6, 12), compensate: 1, paymentType: TicketPaymentType.PayWithPayroll); // not advance
        harness.AddTicket(new DateTime(2024, 8, 5), compensate: 2, paymentType: TicketPaymentType.PayInAdvance);    // 301.000

        await harness.Calculator.CalculateAsync(
            OffCycleContext(PayrollOffCycleReasons.AdvanceLeave, new DateTime(2024, 8, 15)));

        harness.Line.Amount.ShouldBe(451.5);
        harness.Line.Number.ShouldBe(3);
        harness.Line.Rate.ShouldBe(FixRate);

        // Legacy lines 1299-1304: once per month, positive, against the month's first day.
        harness.AdvancePayment.Postings.ShouldBe(new List<(DateTime, double)>
        {
            (new DateTime(2024, 6, 1), 150.5),
            (new DateTime(2024, 7, 1), 0),
            (new DateTime(2024, 8, 1), 301)
        });
    }

    [Fact]
    public async Task Advance_Leave_Off_Cycle_Should_Include_Advance_Encashment_Adjustments_Only()
    {
        // Legacy lines 1277-1278: the same PayInAdvance filter applies to the adjustments.
        var harness = new Harness();
        harness.AddAdjustment(new DateTime(2024, 6, 15), 1, paymentType: TicketPaymentType.PayInAdvance);
        harness.AddAdjustment(new DateTime(2024, 6, 16), 1, paymentType: TicketPaymentType.PayWithPayroll);

        await harness.Calculator.CalculateAsync(
            OffCycleContext(PayrollOffCycleReasons.AdvanceLeave, new DateTime(2024, 6, 30)));

        harness.PostedAmount.ShouldBe(FixRate);
        harness.AdvancePayment.Postings.ShouldBe(new List<(DateTime, double)> { (new DateTime(2024, 6, 1), FixRate) });
    }

    [Fact]
    public async Task Legacy_Off_Cycle_Should_Not_Pay_A_Ticket_Dated_After_The_Off_Cycle_End_Date_In_The_Last_Month()
    {
        // The month loop covers all of August, but legacy's per-employee preload (Program.cs lines 1883-1889)
        // stops at offCycleEndDate, so an advance ticket on 20 Aug is never seen by a run ending 15 Aug.
        var harness = new Harness();
        harness.AddTicket(new DateTime(2024, 8, 5), compensate: 1, paymentType: TicketPaymentType.PayInAdvance);
        harness.AddTicket(new DateTime(2024, 8, 20), compensate: 2, paymentType: TicketPaymentType.PayInAdvance);

        await harness.Calculator.CalculateAsync(
            OffCycleContext(PayrollOffCycleReasons.AdvanceLeave, new DateTime(2024, 8, 15)));

        harness.PostedAmount.ShouldBe(FixRate);
    }

    [Fact]
    public async Task End_Of_Service_Off_Cycle_Should_Pay_Whatever_The_Advance_Pay_Flag()
    {
        var harness = new Harness();
        harness.AddTicket(new DateTime(2024, 6, 10), compensate: 2, paymentType: TicketPaymentType.PayInAdvance);

        await harness.Calculator.CalculateAsync(
            OffCycleContext(PayrollOffCycleReasons.EndOfService, new DateTime(2024, 6, 30), includeInAdvancePay: false));

        harness.PostedAmount.ShouldBe(301);
    }

    [Fact]
    public async Task Legacy_End_Of_Service_Off_Cycle_Should_Pay_Only_Pay_In_Advance_Tickets()
    {
        // Legacy lines 1241-1242 filter on run type and InPeriod == ForPeriod only, NOT on the reason: an
        // End Of Service settlement ignores a PayWithPayroll ticket paid in its own month.
        var harness = new Harness();
        harness.AddTicket(new DateTime(2024, 6, 10), compensate: 2, paymentType: TicketPaymentType.PayWithPayroll);

        await harness.Calculator.CalculateAsync(
            OffCycleContext(PayrollOffCycleReasons.EndOfService, new DateTime(2024, 6, 30)));

        harness.PostedAmount.ShouldBeNull();
    }

    [Fact]
    public async Task Leave_Encashment_Off_Cycle_Should_Pay_Nothing()
    {
        var harness = new Harness();
        harness.AddTicket(new DateTime(2024, 6, 10), compensate: 2, paymentType: TicketPaymentType.PayInAdvance);

        await harness.Calculator.CalculateAsync(
            OffCycleContext(PayrollOffCycleReasons.LeaveEncashment, new DateTime(2024, 6, 30)));

        harness.PostedAmount.ShouldBeNull();
        harness.AdvancePayment.Postings.ShouldBeEmpty();
    }

    [Fact]
    public async Task Off_Cycle_Should_Not_Post_2005_When_The_Wage_Type_Does_Not_Impact_Net_Pay()
    {
        var harness = new Harness();
        harness.AddTicket(new DateTime(2024, 6, 10), compensate: 2, paymentType: TicketPaymentType.PayInAdvance);

        await harness.Calculator.CalculateAsync(
            OffCycleContext(PayrollOffCycleReasons.AdvanceLeave, new DateTime(2024, 6, 30), dontImpactNetPay: true));

        harness.PostedAmount.ShouldBe(301);
        harness.AdvancePayment.Postings.ShouldBeEmpty();
    }

    [Fact]
    public async Task Retro_Period_Of_An_Off_Cycle_Run_Should_Pay_Both_Payment_Types_For_The_Retro_Month_Only()
    {
        // Legacy lines 1216 and 1241: the window extension and the PayInAdvance filter both need
        // InPeriod == ForPeriod; a retro period has neither.
        var harness = new Harness();
        harness.AddTicket(new DateTime(2024, 5, 12), compensate: 1, paymentType: TicketPaymentType.PayWithPayroll);  // 150.500
        harness.AddTicket(new DateTime(2024, 6, 10), compensate: 2, paymentType: TicketPaymentType.PayInAdvance);    // June -- not this period

        await harness.Calculator.CalculateAsync(OffCycleContext(
            PayrollOffCycleReasons.AdvanceLeave,
            new DateTime(2024, 7, 15),
            payDate: new DateTime(2024, 5, 31),
            inPeriod: JuneEnd));

        harness.PostedAmount.ShouldBe(FixRate);
        harness.AdvancePayment.Postings.ShouldBe(new List<(DateTime, double)> { (new DateTime(2024, 5, 1), FixRate) });
    }

    #endregion

    #region << Simulation >>

    [Fact]
    public async Task Simulation_Should_Pay_The_Same_Into_The_Simulation_Register_And_Touch_No_Live_Data()
    {
        // The real advance-payment service: in a simulation it must write no EmployeePayment (2005) row
        // (legacy GetAirTicketPay_Simu calls SimulationPayrollHelper.AdvancePaymentDed, which writes nothing live).
        var employeePayments = Substitute.For<IRepository<EmployeePayment>>();
        employeePayments.GetAll().Returns(_ => new List<EmployeePayment>().AsQueryable());
        var advancePayment = new PayrollAdvancePaymentService(
            employeePayments,
            Repo(new List<WageType>()),
            Repo(new List<Employee>()),
            Substitute.For<ICurrencyService>());

        var harness = new Harness(advancePayment);
        harness.AddTicket(new DateTime(2024, 6, 10), compensate: 2, paymentType: TicketPaymentType.PayInAdvance);
        harness.AddTicket(new DateTime(2024, 7, 3), compensate: 1, paymentType: TicketPaymentType.PayInAdvance);

        var context = OffCycleContext(PayrollOffCycleReasons.AdvanceLeave, new DateTime(2024, 7, 31));
        context.Register.Target = PayrollRegisterTarget.Simulation;

        using (PayrollSimulationScope.Begin())
        {
            await harness.Calculator.CalculateAsync(context);
        }

        harness.PostedAmount.ShouldBe(451.5);
        harness.Store.SavedTo.ShouldAllBe(t => t == PayrollRegisterTarget.Simulation);

        await employeePayments.DidNotReceiveWithAnyArgs().InsertAsync(default(EmployeePayment));
        await employeePayments.DidNotReceiveWithAnyArgs().UpdateAsync(default(EmployeePayment));
        await harness.TicketRepository.DidNotReceiveWithAnyArgs().UpdateAsync(default(EmployeeTicket));
        harness.Tickets.Count.ShouldBe(2);
    }

    #endregion
}
