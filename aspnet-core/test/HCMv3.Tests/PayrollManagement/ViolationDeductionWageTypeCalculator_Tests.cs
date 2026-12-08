using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Threading.Tasks;
using Abp.Domain.Entities;
using Abp.Domain.Repositories;
using HCMv3.GeneralMasterInfo;
using HCMv3.PayrollManagement;
using HCMv3.PayrollManagement.Services;
using HCMv3.PersonnelAdministration;
using HCMv3.PersonnelAdministration.Services;
using HCMv3.TimeManagement;
using HCMv3.Workflow;
using NSubstitute;
using Shouldly;
using Xunit;

namespace HCMv3.Tests.PayrollManagement;

/// <summary>
/// <b>Violation Deduction</b> -- legacy <c>GetViolationDeduction</c> / <c>CalculateViolationDays</c>
/// (<c>HCM10.PayrollEngine/EmployeeCalculatedPayService.cs</c> lines 44-56 and 2005-2158; simulation copy
/// lines 4271-4280 and 5523-5670).
///
/// <para>Fixture: employee 18; deduction wage type 600 (calendar days) linked to disciplinary type 7. The
/// register already carries 1000 Basic (Rate 600, Amount 300 -- half a month), 1001 Housing (Rate 300), both
/// <c>IncludeInDisciplinary</c>, and 1002 Transport (Rate 50), which is not. The violation rate is therefore
/// 900, and in June (30 days) one penalty day costs 30.</para>
///
/// <para>Penalties (<see cref="DisciplinaryDeductionType"/>): 1 = 2 Days, 2 = 25 Fixed, 3 = 10 %, 4 = 4 Hours.
/// The escalation service, which decides which penalty a violation gets, is faked: each violation is given
/// the penalty the test names.</para>
///
/// <para>The tests named <c>Legacy_...</c> pin behaviour that looks odd but is what legacy does
/// (see the payroll legacy-parity rule): do not "fix" them without a business decision.</para>
/// </summary>
// ReSharper disable once InconsistentNaming
public class ViolationDeductionWageTypeCalculator_Tests
{
    private const int EmployeeId = 18;
    private const int OtherEmployeeId = 19;
    private const int RegisterId = 700;

    private const int ViolationWageTypeId = 600;
    private const int OtherDeductionWageTypeId = 601;
    private const int BasicWageTypeId = 100;
    private const int HousingWageTypeId = 101;
    private const int TransportWageTypeId = 102;
    private const int WeeklyOffWageTypeId = 103;

    private const int DisciplinaryTypeId = 7;
    private const int OtherWageDisciplinaryTypeId = 8;
    private const int SecondDisciplinaryTypeId = 9;

    private const int TwoDaysPenalty = 1;
    private const int FixedPenalty = 2;
    private const int PercentPenalty = 3;
    private const int FourHoursPenalty = 4;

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

    private sealed class Harness
    {
        public FakeRegisterStore Store { get; } = new FakeRegisterStore();

        public List<DisciplinaryType> DisciplinaryTypes { get; } = new List<DisciplinaryType>
        {
            DisciplinaryTypeLinked(DisciplinaryTypeId, ViolationWageTypeId),
            DisciplinaryTypeLinked(OtherWageDisciplinaryTypeId, OtherDeductionWageTypeId)
        };

        public List<DisciplinaryDeductionType> DeductionTypes { get; } = new List<DisciplinaryDeductionType>
        {
            Penalty(TwoDaysPenalty, DisciplinaryDeductionUnit.Days, 2),
            Penalty(FixedPenalty, DisciplinaryDeductionUnit.FixedAmount, 25),
            Penalty(PercentPenalty, DisciplinaryDeductionUnit.Percentage, 10),
            Penalty(FourHoursPenalty, DisciplinaryDeductionUnit.Hours, 4)
        };

        public List<EmployeeDisciplinary> Violations { get; } = new List<EmployeeDisciplinary>();

        public List<WageType> WageTypes { get; } = new List<WageType>
        {
            new WageType { Id = BasicWageTypeId, Code = "1000", NameEn = "Basic", IncludeInDisciplinary = true },
            new WageType { Id = HousingWageTypeId, Code = "1001", NameEn = "Housing", IncludeInDisciplinary = true },
            new WageType { Id = TransportWageTypeId, Code = "1002", NameEn = "Transport", IncludeInDisciplinary = false },
            new WageType { Id = WeeklyOffWageTypeId, Code = "4008", NameEn = "Weekly Off Days" },
            ViolationWageType()
        };

        public List<TimeRegister> TimeRegisters { get; } = new List<TimeRegister>();

        /// <summary>The penalty the fake escalation service returns per violation id; absent = no tier.</summary>
        public Dictionary<int, int?> PenaltyByViolationId { get; } = new Dictionary<int, int?>();

        public IDisciplinaryEscalationService Escalation { get; } = Substitute.For<IDisciplinaryEscalationService>();

        public IRepository<EmployeeDisciplinary> DisciplinaryRepository { get; }

        public IRepository<DisciplinaryDeductionType> DeductionTypeRepository { get; }

        public ViolationDeductionWageTypeCalculator Calculator { get; }

        public Harness()
        {
            Store.Lines.Add(new PayrollRegisterLine { Id = 901, WageTypeId = BasicWageTypeId, WageCode = "1000", Rate = 600, Number = 15, Amount = 300 });
            Store.Lines.Add(new PayrollRegisterLine { Id = 902, WageTypeId = HousingWageTypeId, WageCode = "1001", Rate = 300, Number = 30, Amount = 300 });
            Store.Lines.Add(new PayrollRegisterLine { Id = 903, WageTypeId = TransportWageTypeId, WageCode = "1002", Rate = 50, Number = 30, Amount = 50 });

            Escalation.ResolvePenaltiesAsync(Arg.Any<IReadOnlyCollection<DisciplinaryPenaltyQuery>>())
                .Returns(call =>
                {
                    var queries = call.Arg<IReadOnlyCollection<DisciplinaryPenaltyQuery>>();
                    IReadOnlyDictionary<int, DisciplinaryPenalty> result = queries.ToDictionary(
                        q => q.Id,
                        q => new DisciplinaryPenalty
                        {
                            OffenceNumber = 1,
                            DisciplinaryDeductionTypeId = PenaltyByViolationId.TryGetValue(q.Id, out var p) ? p : null
                        });
                    return Task.FromResult(result);
                });

            DisciplinaryRepository = Repo(Violations);
            DeductionTypeRepository = Repo(DeductionTypes);

            Calculator = new ViolationDeductionWageTypeCalculator(
                Store,
                Escalation,
                Repo(DisciplinaryTypes),
                DeductionTypeRepository,
                DisciplinaryRepository,
                Repo(WageTypes),
                Repo(TimeRegisters));
        }

        public EmployeeDisciplinary AddViolation(
            DateTime date,
            int? penalty,
            int disciplinaryTypeId = DisciplinaryTypeId,
            int employeeId = EmployeeId,
            RequestStatus? status = null)
        {
            var violation = new EmployeeDisciplinary
            {
                Id = Violations.Count + 1,
                EmployeeId = employeeId,
                DisciplinaryTypeId = disciplinaryTypeId,
                DisciplinaryDate = date,
                DisciplinaryTime = date,
                WorkflowStatus = status
            };
            Violations.Add(violation);
            PenaltyByViolationId[violation.Id] = penalty;
            return violation;
        }

        public void AddPlannedMinutes(DateTime day, double minutes, int employeeId = EmployeeId)
        {
            TimeRegisters.Add(new TimeRegister
            {
                Id = TimeRegisters.Count + 1,
                EmployeeId = employeeId,
                DayDate = day,
                PlannedWorkingMins = minutes
            });
        }

        public PayrollRegisterLine PostedLine => Store.Lines.FirstOrDefault(l => l.WageTypeId == ViolationWageTypeId);

        public double? PostedAmount => PostedLine?.Amount;
    }

    private static DisciplinaryType DisciplinaryTypeLinked(int id, int? wageTypeId) => new DisciplinaryType
    {
        Id = id, Code = id.ToString(), NameEn = "Violation " + id, NameAr = "Violation " + id,
        RepeatDurationInDays = 30, WageTypeId = wageTypeId
    };

    private static DisciplinaryDeductionType Penalty(int id, DisciplinaryDeductionUnit unit, double value) =>
        new DisciplinaryDeductionType
        {
            Id = id, Code = id.ToString(), NameEn = "Penalty " + id, NameAr = "Penalty " + id,
            DisciplinaryDeductionUnit = unit, DeductionValue = value
        };

    private static WageType ViolationWageType(
        BillingMethod billingMethod = BillingMethod.CalendarDaysPerMonth,
        double fixedDays = 0,
        bool includeInAdvancePay = false) => new WageType
    {
        Id = ViolationWageTypeId,
        Code = "2015",
        NameEn = "Violation Deduction",
        BillingType = BillingType.Deduction,
        BillingMethod = billingMethod,
        FixedDays = fixedDays,
        IncludeInAdvancePay = includeInAdvancePay
    };

    private static PayrollCalculationContext RegularContext(WageType wageType = null)
    {
        return new PayrollCalculationContext
        {
            EmployeeId = EmployeeId,
            PayDate = JuneEnd,
            PayStartDate = new DateTime(2024, 6, 1),
            PayInDate = JuneEnd,
            OffCycleEndDate = JuneEnd,
            PayrollRunType = PayrollRunType.Regular,
            WageType = wageType ?? ViolationWageType(),
            Register = new PayrollRegisterRef
            {
                RegisterId = RegisterId,
                Target = PayrollRegisterTarget.Live,
                ForPeriod = JuneEnd,
                InPeriod = JuneEnd,
                PayrollRunType = PayrollRunType.Regular
            }
        };
    }

    private static PayrollCalculationContext OffCycleContext(string reason, DateTime offCycleEndDate, WageType wageType = null)
    {
        return new PayrollCalculationContext
        {
            EmployeeId = EmployeeId,
            PayDate = JuneEnd,
            PayStartDate = new DateTime(2024, 6, 1),
            PayInDate = JuneEnd,
            OffCycleEndDate = offCycleEndDate,
            OffCyclePaymentDate = new DateTime(2024, 6, 20),
            PayrollRunType = PayrollRunType.OffCycle,
            OffCycleReason = reason,
            WageType = wageType ?? ViolationWageType(),
            Register = new PayrollRegisterRef
            {
                RegisterId = RegisterId,
                Target = PayrollRegisterTarget.Live,
                ForPeriod = JuneEnd,
                InPeriod = JuneEnd,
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
    public void Should_Claim_A_Wage_Type_Linked_To_A_Disciplinary_Type()
    {
        var harness = new Harness();

        harness.Calculator.ClaimsWageType(ViolationWageTypeId).ShouldBeTrue();
        harness.Calculator.ClaimsWageType(OtherDeductionWageTypeId).ShouldBeTrue();
        harness.Calculator.ClaimsWageType(BasicWageTypeId).ShouldBeFalse();
    }

    [Fact]
    public void Should_Not_Claim_Anything_For_A_Disciplinary_Type_Without_A_Wage_Type()
    {
        var harness = new Harness();
        harness.DisciplinaryTypes.Clear();
        harness.DisciplinaryTypes.Add(DisciplinaryTypeLinked(DisciplinaryTypeId, null));

        harness.Calculator.ClaimsWageType(ViolationWageTypeId).ShouldBeFalse();
    }

    [Fact]
    public void Should_Declare_No_Wage_Code()
    {
        new Harness().Calculator.WageCode.ShouldBeNull();
    }

    [Fact]
    public async Task Should_Be_Dispatched_By_The_Resolver_For_A_Disciplinary_Linked_Wage_Type()
    {
        var harness = new Harness();
        harness.AddViolation(new DateTime(2024, 6, 10), TwoDaysPenalty);
        var resolver = BuildResolver(harness.Calculator);
        var context = RegularContext();

        resolver.HasCalculatorFor(context.WageType).ShouldBeTrue();
        (await resolver.TryCalculateAsync(context)).ShouldBeTrue();

        harness.PostedAmount.ShouldBe(60);
    }

    #endregion

    #region << Regular run: legacy formula >>

    [Fact]
    public async Task Should_Deduct_Penalty_Days_At_The_Disciplinary_Rate_Over_Calendar_Days()
    {
        // 900 / 30 * 2 = 60 (legacy line 2047). Rate = 900, Number = 2 (lines 2065-2066).
        var harness = new Harness();
        harness.AddViolation(new DateTime(2024, 6, 10), TwoDaysPenalty);

        await harness.Calculator.CalculateAsync(RegularContext());

        harness.PostedLine.ShouldNotBeNull();
        harness.PostedLine.Amount.ShouldBe(60);
        harness.PostedLine.Rate.ShouldBe(900);
        harness.PostedLine.Number.ShouldBe(2);
    }

    [Fact]
    public async Task Should_Build_The_Rate_From_Register_Rates_Of_Wage_Types_Included_In_Disciplinary_Only()
    {
        // Transport (Rate 50) is not IncludeInDisciplinary; Basic counts its Rate 600, not its Amount 300.
        var harness = new Harness();
        harness.AddViolation(new DateTime(2024, 6, 10), PercentPenalty);

        await harness.Calculator.CalculateAsync(RegularContext());

        harness.PostedLine.Rate.ShouldBe(900);
    }

    [Fact]
    public async Task Should_Add_A_Fixed_Amount_As_Is_With_No_Days_In_Number()
    {
        var harness = new Harness();
        harness.AddViolation(new DateTime(2024, 6, 10), FixedPenalty);

        await harness.Calculator.CalculateAsync(RegularContext());

        harness.PostedLine.Amount.ShouldBe(25);
        harness.PostedLine.Number.ShouldBe(0);
        harness.PostedLine.Rate.ShouldBe(900);
    }

    [Fact]
    public async Task Should_Deduct_A_Percentage_Of_The_Disciplinary_Rate()
    {
        // 900 * 10 / 100 = 90 (legacy line 2053).
        var harness = new Harness();
        harness.AddViolation(new DateTime(2024, 6, 10), PercentPenalty);

        await harness.Calculator.CalculateAsync(RegularContext());

        harness.PostedAmount.ShouldBe(90);
    }

    [Fact]
    public async Task Should_Convert_Hours_To_Days_With_That_Days_Planned_Working_Minutes()
    {
        // 4 h / (480 min / 60) = 0.5 day -> 900 / 30 * 0.5 = 15 (legacy lines 2126-2137).
        var harness = new Harness();
        harness.AddViolation(new DateTime(2024, 6, 10), FourHoursPenalty);
        harness.AddPlannedMinutes(new DateTime(2024, 6, 10), 480);
        harness.AddPlannedMinutes(new DateTime(2024, 6, 11), 240);

        await harness.Calculator.CalculateAsync(RegularContext());

        harness.PostedLine.Amount.ShouldBe(15);
        harness.PostedLine.Number.ShouldBe(0.5);
    }

    [Fact]
    public async Task Should_Add_Every_Unit_And_Every_Violation_Of_The_Month_Together()
    {
        // Days 2 + 2 = 4 -> 120; fixed 25; 10 % -> 90. Total 235, Number 4.
        var harness = new Harness();
        harness.AddViolation(new DateTime(2024, 6, 3), TwoDaysPenalty);
        harness.AddViolation(new DateTime(2024, 6, 17), TwoDaysPenalty);
        harness.AddViolation(new DateTime(2024, 6, 20), FixedPenalty);
        harness.AddViolation(new DateTime(2024, 6, 25), PercentPenalty);

        await harness.Calculator.CalculateAsync(RegularContext());

        harness.PostedLine.Amount.ShouldBe(235);
        harness.PostedLine.Number.ShouldBe(4);
    }

    [Fact]
    public async Task Should_Use_Calendar_Days_Less_The_4008_Weekly_Off_Line_For_Working_Days()
    {
        // 30 - 8 = 22 -> 900 / 22 * 2 (legacy lines 2033-2038).
        var harness = new Harness();
        harness.Store.Lines.Add(new PayrollRegisterLine { Id = 904, WageTypeId = WeeklyOffWageTypeId, WageCode = "4008", Number = 8 });
        harness.AddViolation(new DateTime(2024, 6, 10), TwoDaysPenalty);

        await harness.Calculator.CalculateAsync(RegularContext(ViolationWageType(BillingMethod.WorkingDaysPerMonth)));

        harness.PostedAmount.Value.ShouldBe(900d / 22d * 2d, 0.0000001);
    }

    [Fact]
    public async Task Should_Use_The_Wage_Types_Fixed_Days_For_Fixed_Days()
    {
        var harness = new Harness();
        harness.AddViolation(new DateTime(2024, 6, 10), TwoDaysPenalty);

        await harness.Calculator.CalculateAsync(RegularContext(ViolationWageType(BillingMethod.FixedDaysPerMonth, fixedDays: 26)));

        harness.PostedAmount.Value.ShouldBe(900d / 26d * 2d, 0.0000001);
    }

    [Fact]
    public async Task Should_Count_Every_Disciplinary_Type_Linked_To_The_Wage_Type()
    {
        // Legacy line 2094 takes ALL linked types, not the first.
        var harness = new Harness();
        harness.DisciplinaryTypes.Add(DisciplinaryTypeLinked(SecondDisciplinaryTypeId, ViolationWageTypeId));
        harness.AddViolation(new DateTime(2024, 6, 10), TwoDaysPenalty);
        harness.AddViolation(new DateTime(2024, 6, 11), FixedPenalty, disciplinaryTypeId: SecondDisciplinaryTypeId);

        await harness.Calculator.CalculateAsync(RegularContext());

        harness.PostedAmount.ShouldBe(85);
    }

    [Fact]
    public async Task Should_Ignore_Violations_Of_Types_Linked_To_Another_Wage_Type()
    {
        var harness = new Harness();
        harness.AddViolation(new DateTime(2024, 6, 10), TwoDaysPenalty, disciplinaryTypeId: OtherWageDisciplinaryTypeId);

        await harness.Calculator.CalculateAsync(RegularContext());

        harness.PostedLine.ShouldBeNull();
    }

    [Fact]
    public async Task Should_Ignore_Violations_Outside_The_Pay_Month()
    {
        var harness = new Harness();
        harness.AddViolation(new DateTime(2024, 5, 31), TwoDaysPenalty);
        harness.AddViolation(new DateTime(2024, 7, 1), TwoDaysPenalty);
        harness.AddViolation(new DateTime(2024, 6, 1), FixedPenalty);
        harness.AddViolation(new DateTime(2024, 6, 30, 18, 0, 0), FixedPenalty);

        await harness.Calculator.CalculateAsync(RegularContext());

        // Only the 1 June and 30 June fixed penalties (the 30th counts all day: legacy compares .Date).
        harness.PostedAmount.ShouldBe(50);
    }

    [Fact]
    public async Task Should_Ignore_Other_Employees_Violations()
    {
        var harness = new Harness();
        harness.AddViolation(new DateTime(2024, 6, 10), TwoDaysPenalty, employeeId: OtherEmployeeId);

        await harness.Calculator.CalculateAsync(RegularContext());

        harness.PostedLine.ShouldBeNull();
    }

    [Fact]
    public async Task Should_Skip_A_Violation_Whose_Escalation_Resolves_No_Penalty()
    {
        // Legacy line 2105: `r.ViolationDeductionType != null`.
        var harness = new Harness();
        harness.AddViolation(new DateTime(2024, 6, 10), penalty: null);
        harness.AddViolation(new DateTime(2024, 6, 11), FixedPenalty);

        await harness.Calculator.CalculateAsync(RegularContext());

        harness.PostedAmount.ShouldBe(25);
    }

    [Fact]
    public async Task Should_Ask_The_Escalation_Service_For_The_Penalty_Of_Each_Violation()
    {
        var harness = new Harness();
        var violation = harness.AddViolation(new DateTime(2024, 6, 10), TwoDaysPenalty);

        await harness.Calculator.CalculateAsync(RegularContext());

        await harness.Escalation.Received(1).ResolvePenaltiesAsync(
            Arg.Is<IReadOnlyCollection<DisciplinaryPenaltyQuery>>(q =>
                q.Count == 1
                && q.First().Id == violation.Id
                && q.First().EmployeeId == EmployeeId
                && q.First().DisciplinaryTypeId == DisciplinaryTypeId
                && q.First().DisciplinaryDate == new DateTime(2024, 6, 10)));
    }

    [Theory]
    [InlineData(RequestStatus.Approved)]
    [InlineData(RequestStatus.Closed)]
    public async Task Should_Deduct_An_Approved_Violation(RequestStatus status)
    {
        var harness = new Harness();
        harness.AddViolation(new DateTime(2024, 6, 10), TwoDaysPenalty, status: status);

        await harness.Calculator.CalculateAsync(RegularContext());

        harness.PostedAmount.ShouldBe(60);
    }

    [Theory]
    [InlineData(RequestStatus.Open)]
    [InlineData(RequestStatus.Draft)]
    [InlineData(RequestStatus.Rejected)]
    [InlineData(RequestStatus.Cancelled)]
    public async Task Should_Not_Deduct_A_Violation_That_Is_Not_Approved(RequestStatus status)
    {
        var harness = new Harness();
        harness.AddViolation(new DateTime(2024, 6, 10), TwoDaysPenalty, status: status);

        await harness.Calculator.CalculateAsync(RegularContext());

        harness.PostedLine.ShouldBeNull();
    }

    [Fact]
    public async Task Should_Post_Nothing_When_There_Are_No_Violations()
    {
        var harness = new Harness();

        await harness.Calculator.CalculateAsync(RegularContext());

        harness.PostedLine.ShouldBeNull();
        harness.Store.SavedTo.ShouldBeEmpty();
    }

    [Fact]
    public async Task Should_Not_Write_Back_To_The_Disciplinary_Records()
    {
        // Legacy GetViolationDeduction marks nothing as deducted.
        var harness = new Harness();
        harness.AddViolation(new DateTime(2024, 6, 10), TwoDaysPenalty);

        await harness.Calculator.CalculateAsync(RegularContext());

        harness.DisciplinaryRepository.ReceivedCalls()
            .Select(c => c.GetMethodInfo().Name)
            .ShouldAllBe(name => name.StartsWith("GetAll"));
        harness.DeductionTypeRepository.ReceivedCalls()
            .Select(c => c.GetMethodInfo().Name)
            .ShouldAllBe(name => name.StartsWith("GetAll"));
    }

    #endregion

    #region << Legacy quirks >>

    [Fact]
    public async Task Legacy_Should_Overwrite_An_Existing_Line_Rather_Than_Add_To_It()
    {
        // Legacy lines 2065-2067 assign Rate, Number and Amount.
        var harness = new Harness();
        harness.Store.Lines.Add(new PayrollRegisterLine { Id = 950, WageTypeId = ViolationWageTypeId, WageCode = "2015", Rate = 1, Number = 9, Amount = 999 });
        harness.AddViolation(new DateTime(2024, 6, 10), TwoDaysPenalty);

        await harness.Calculator.CalculateAsync(RegularContext());

        harness.Store.Lines.Count(l => l.WageTypeId == ViolationWageTypeId).ShouldBe(1);
        harness.PostedLine.Amount.ShouldBe(60);
        harness.PostedLine.Rate.ShouldBe(900);
        harness.PostedLine.Number.ShouldBe(2);
    }

    [Fact]
    public async Task Legacy_Should_Leave_An_Existing_Line_Untouched_When_Nothing_Is_Due()
    {
        // Legacy has no "zero means delete" in this branch: amount 0 -> no write at all (line 2056).
        var harness = new Harness();
        harness.Store.Lines.Add(new PayrollRegisterLine { Id = 950, WageTypeId = ViolationWageTypeId, WageCode = "2015", Rate = 1, Number = 9, Amount = 999 });

        await harness.Calculator.CalculateAsync(RegularContext());

        harness.PostedAmount.ShouldBe(999);
        harness.PostedLine.Number.ShouldBe(9);
    }

    [Fact]
    public async Task Legacy_Should_Post_Nothing_For_Days_When_No_Register_Line_Is_Included_In_Disciplinary()
    {
        // Rate 0 -> 0 / 30 * 2 = 0 -> nothing written.
        var harness = new Harness();
        harness.WageTypes.ForEach(w => w.IncludeInDisciplinary = false);
        harness.AddViolation(new DateTime(2024, 6, 10), TwoDaysPenalty);

        await harness.Calculator.CalculateAsync(RegularContext());

        harness.PostedLine.ShouldBeNull();
    }

    [Fact]
    public async Task Legacy_Should_Deduct_Nothing_For_Hours_On_A_Day_Without_Planned_Minutes()
    {
        // Legacy lines 2134-2136: no time-register row (or 0 minutes) -> 0 days.
        var harness = new Harness();
        harness.AddViolation(new DateTime(2024, 6, 10), FourHoursPenalty);
        harness.AddPlannedMinutes(new DateTime(2024, 6, 12), 480);
        harness.AddPlannedMinutes(new DateTime(2024, 6, 10), 480, employeeId: OtherEmployeeId);

        await harness.Calculator.CalculateAsync(RegularContext());

        harness.PostedLine.ShouldBeNull();
    }

    [Fact]
    public async Task Legacy_Should_Match_The_Time_Register_Day_By_Exact_Date_And_Time()
    {
        // Legacy line 2130: `r.DayDate == recViolation.DisciplinaryDate` -- no .Date on either side.
        var harness = new Harness();
        harness.AddViolation(new DateTime(2024, 6, 10, 9, 30, 0), FourHoursPenalty);
        harness.AddPlannedMinutes(new DateTime(2024, 6, 10), 480);

        await harness.Calculator.CalculateAsync(RegularContext());

        harness.PostedLine.ShouldBeNull();
    }

    [Fact]
    public async Task Legacy_Should_Fail_When_A_Days_Penalty_Has_No_Salary_Basis()
    {
        // FixedAmountPerMonth leaves the basis at 0; legacy divides by it and cannot save the result.
        var harness = new Harness();
        harness.AddViolation(new DateTime(2024, 6, 10), TwoDaysPenalty);

        await Should.ThrowAsync<InvalidOperationException>(
            () => harness.Calculator.CalculateAsync(RegularContext(ViolationWageType(BillingMethod.FixedAmountPerMonth))));

        harness.PostedLine.ShouldBeNull();
    }

    [Fact]
    public async Task Legacy_Should_Still_Deduct_Fixed_And_Percentage_Penalties_Without_A_Salary_Basis()
    {
        // The basis only enters the Days term (legacy line 2047).
        var harness = new Harness();
        harness.AddViolation(new DateTime(2024, 6, 10), FixedPenalty);
        harness.AddViolation(new DateTime(2024, 6, 11), PercentPenalty);

        await harness.Calculator.CalculateAsync(RegularContext(ViolationWageType(BillingMethod.FixedAmountPerMonth)));

        harness.PostedAmount.ShouldBe(115);
    }

    #endregion

    #region << Off-cycle runs >>

    [Fact]
    public async Task Should_Deduct_On_An_End_Of_Service_Off_Cycle_Run()
    {
        var harness = new Harness();
        harness.AddViolation(new DateTime(2024, 6, 10), TwoDaysPenalty);

        await harness.Calculator.CalculateAsync(OffCycleContext(PayrollOffCycleReasons.EndOfService, JuneEnd));

        harness.PostedAmount.ShouldBe(60);
    }

    [Fact]
    public async Task Legacy_Should_Stop_At_The_Off_Cycle_End_Date_On_End_Of_Service()
    {
        // Program.cs lines 1891-1894 preload violations only up to offCycleEndDate (here the last day in
        // service, 15 June), so the 20 June violation is never deducted.
        var harness = new Harness();
        harness.AddViolation(new DateTime(2024, 6, 10), TwoDaysPenalty);
        harness.AddViolation(new DateTime(2024, 6, 15), FixedPenalty);
        harness.AddViolation(new DateTime(2024, 6, 20), PercentPenalty);

        await harness.Calculator.CalculateAsync(OffCycleContext(PayrollOffCycleReasons.EndOfService, new DateTime(2024, 6, 15)));

        harness.PostedAmount.ShouldBe(85);
    }

    [Fact]
    public async Task Should_Not_Deduct_On_An_Advance_Leave_Off_Cycle_Run_Even_When_Included_In_Advance_Pay()
    {
        // Legacy line 50 has no Advance Leave arm.
        var harness = new Harness();
        harness.AddViolation(new DateTime(2024, 6, 10), TwoDaysPenalty);

        await harness.Calculator.CalculateAsync(OffCycleContext(
            PayrollOffCycleReasons.AdvanceLeave, JuneEnd, ViolationWageType(includeInAdvancePay: true)));

        harness.PostedLine.ShouldBeNull();
        await harness.Escalation.DidNotReceiveWithAnyArgs().ResolvePenaltiesAsync(default);
    }

    [Fact]
    public async Task Should_Not_Deduct_On_A_Leave_Encashment_Off_Cycle_Run()
    {
        var harness = new Harness();
        harness.AddViolation(new DateTime(2024, 6, 10), TwoDaysPenalty);

        await harness.Calculator.CalculateAsync(OffCycleContext(PayrollOffCycleReasons.LeaveEncashment, JuneEnd));

        harness.PostedLine.ShouldBeNull();
    }

    #endregion

    #region << Holds >>

    [Fact]
    public async Task Should_Not_Deduct_Through_The_Resolver_When_All_Deductions_Are_On_Hold()
    {
        // Legacy line 48: IsOnHold, applied here by the dispatcher.
        var harness = new Harness();
        harness.AddViolation(new DateTime(2024, 6, 10), TwoDaysPenalty);
        var context = RegularContext();
        context.OnHold.AllDeductions = true;

        (await BuildResolver(harness.Calculator).TryCalculateAsync(context)).ShouldBeFalse();

        harness.PostedLine.ShouldBeNull();
    }

    [Fact]
    public async Task Should_Still_Deduct_Through_The_Resolver_When_Only_Earnings_Are_On_Hold()
    {
        // The violation wage type is a Deduction, so the earnings hold does not apply to it.
        var harness = new Harness();
        harness.AddViolation(new DateTime(2024, 6, 10), TwoDaysPenalty);
        var context = RegularContext();
        context.OnHold.AllEarnings = true;

        (await BuildResolver(harness.Calculator).TryCalculateAsync(context)).ShouldBeTrue();

        harness.PostedAmount.ShouldBe(60);
    }

    [Fact]
    public async Task Should_Ignore_Every_Specific_Hold_Legacy_Does_Not_Test_Here()
    {
        // Legacy line 48 tests only IsOnHold -- not the loan, basic, leave, indemnity or air-ticket holds.
        var harness = new Harness();
        harness.AddViolation(new DateTime(2024, 6, 10), TwoDaysPenalty);
        var context = RegularContext();
        context.OnHold.LoanDeduction = true;
        context.OnHold.BasicPay = true;
        context.OnHold.LeavePay = true;
        context.OnHold.IndemnityPay = true;
        context.OnHold.AirTicketPay = true;

        (await BuildResolver(harness.Calculator).TryCalculateAsync(context)).ShouldBeTrue();

        harness.PostedAmount.ShouldBe(60);
    }

    #endregion

    #region << Simulation >>

    [Fact]
    public async Task Should_Deduct_The_Same_Into_The_Simulation_Register_In_A_Simulation_Run()
    {
        // Legacy GetViolationDeduction_Simu (lines 5523-5595) is the same body on SimulationSalaryRegister.
        var harness = new Harness();
        harness.AddViolation(new DateTime(2024, 6, 10), TwoDaysPenalty);
        var context = RegularContext();
        context.Register.Target = PayrollRegisterTarget.Simulation;

        using (PayrollSimulationScope.Begin())
        {
            await harness.Calculator.CalculateAsync(context);
        }

        harness.PostedAmount.ShouldBe(60);
        harness.Store.SavedTo.ShouldNotBeEmpty();
        harness.Store.SavedTo.ShouldAllBe(t => t == PayrollRegisterTarget.Simulation);
        harness.DisciplinaryRepository.ReceivedCalls()
            .Select(c => c.GetMethodInfo().Name)
            .ShouldAllBe(name => name.StartsWith("GetAll"));
    }

    #endregion
}
