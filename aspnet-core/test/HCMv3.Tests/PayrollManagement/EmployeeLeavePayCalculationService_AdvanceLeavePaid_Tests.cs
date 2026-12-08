using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Abp.Domain.Repositories;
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
/// How an Advance Leave off-cycle flags the leave <see cref="EmployeeAbsence.AdvanceLeavePaid"/>. Legacy
/// <c>HCM10.PayrollEngine/EmployeeLeavePayService.cs</c> line 235 uses raw SQL on purpose so no business logic
/// fires (comment at lines 237-241). The port must therefore go through <see cref="IAdvanceLeavePaidFlagWriter"/>
/// (a set-based EF update) and must NOT touch the entity: neither <c>IRepository.UpdateAsync</c> nor a property
/// change on the tracked object, either of which would raise <c>EntityUpdating</c> at <c>SaveChanges</c> and run
/// <c>EmployeeAbsenceBusinessRuleHook</c> with the tenant's leave rules.
/// </summary>
public class EmployeeLeavePayCalculationService_AdvanceLeavePaid_Tests
{
    private const int EmployeeId = 7;
    private const int RegisterId = 500;
    private const int LeavePayWageTypeId = 300;
    private const int LeaveAbsenceTypeId = 200;
    private const int AbsenceId = 41;

    private static readonly DateTime PayDate = new DateTime(2025, 3, 31);

    private readonly IAdvanceLeavePaidFlagWriter _flagWriter = Substitute.For<IAdvanceLeavePaidFlagWriter>();

    /// <summary>Minimal in-memory register store (kept nested; sibling files are being edited concurrently).</summary>
    private sealed class RegisterStoreFake : IPayrollRegisterStore
    {
        private int _nextId = 100;

        private List<PayrollRegisterLine> Lines { get; } = new List<PayrollRegisterLine>();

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

    private static WageType LeaveWage() => new WageType
    {
        Id = LeavePayWageTypeId,
        TenantId = 1,
        Code = "2000",
        NameEn = "Leave Pay",
        BillingType = BillingType.Earning,
        BillingMethod = BillingMethod.CalendarDaysPerMonth,
        FixedDays = 26,
        IncludeInAdvancePay = true,
        Status = true
    };

    private static AbsenceType LeaveType() => new AbsenceType
    {
        Id = LeaveAbsenceTypeId,
        TenantId = 1,
        Code = "10",
        NameEn = "Absence 10",
        NameAr = "Absence 10",
        WageTypeId = LeavePayWageTypeId,
        IsActive = true
    };

    private static EmployeeAbsence AdvanceLeave(bool alreadyPaid) => new EmployeeAbsence
    {
        Id = AbsenceId,
        TenantId = 1,
        EmployeeId = EmployeeId,
        AbsenceTypeId = LeaveAbsenceTypeId,
        LeavePaymentType = LeavePaymentType.PayInAdvance,
        PaymentDate = default,
        StartDate = new DateTime(2025, 3, 10),
        EndDate = new DateTime(2025, 3, 12),
        AdvanceLeavePaid = alreadyPaid
    };

    private static List<TimeRegister> ThreeLeaveDays()
        => Enumerable.Range(10, 3)
            .Select(day => new TimeRegister
            {
                TenantId = 1,
                EmployeeId = EmployeeId,
                DayDate = new DateTime(2025, 3, day),
                LeaveTypeId = LeaveAbsenceTypeId,
                LeaveDay = 1
            })
            .ToList();

    private EmployeeLeavePayCalculationService Build(IRepository<EmployeeAbsence> absenceRepository, bool injectWriter = true)
    {
        var subGroupResolver = Substitute.For<IEmployeeSubGroupResolver>();
        subGroupResolver.GetEmployeeSubGroupIdAsync(default, default)
            .ReturnsForAnyArgs(Task.FromResult((int?)null));

        var service = new EmployeeLeavePayCalculationService(
            Repo(LeaveType()),
            Repo(LeaveWage()),
            Repo(Enumerable.Empty<WageTypeLeave>()),
            absenceRepository,
            Repo(Enumerable.Empty<EmployeeAbsAdjustment>()),
            Repo(Enumerable.Empty<EmployeeSubGroupAbsence>()),
            Repo(Enumerable.Empty<AbsenceDedRuleDetail>()),
            Repo(Enumerable.Empty<EmployeeDutyPeriod>()),
            Repo(Enumerable.Empty<TimeRegister>()),
            new RegisterStoreFake(),
            Substitute.For<IPayrollDayCountService>(),
            Substitute.For<IAccrualService>(),
            Substitute.For<IRosterService>(),
            subGroupResolver,
            Substitute.For<IPayrollAdvancePaymentService>());

        if (injectWriter)
        {
            service.AdvanceLeavePaidFlagWriter = _flagWriter;
        }

        return service;
    }

    private static PayrollCalculationContext AdvanceLeaveOffCycle()
    {
        var rows = ThreeLeaveDays();

        return new PayrollCalculationContext
        {
            EmployeeId = EmployeeId,
            Employee = new Employee { Id = EmployeeId },
            PayDate = PayDate,
            PayStartDate = new DateTime(2025, 3, 1),
            PayInDate = PayDate,
            OffCycleEndDate = PayDate,
            OffCycleReason = PayrollOffCycleReasons.AdvanceLeave,
            PayrollRunType = PayrollRunType.OffCycle,
            WageType = LeaveWage(),
            TimeRegisterQuery = rows.AsQueryable(),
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

    [Fact]
    public async Task Should_Set_AdvanceLeavePaid_Through_The_Flag_Writer()
    {
        var service = Build(Repo(AdvanceLeave(alreadyPaid: false)));

        await service.CalculateAsync(AdvanceLeaveOffCycle());

        await _flagWriter.Received(1).MarkAdvanceLeavePaidAsync(
            Arg.Is<IReadOnlyCollection<int>>(ids => ids.SequenceEqual(new[] { AbsenceId })));
    }

    [Fact]
    public async Task Should_Not_Update_The_Absence_Through_The_Repository()
    {
        var absenceRepository = Repo(AdvanceLeave(alreadyPaid: false));
        var service = Build(absenceRepository);

        await service.CalculateAsync(AdvanceLeaveOffCycle());

        await absenceRepository.DidNotReceive().UpdateAsync(Arg.Any<EmployeeAbsence>());
        absenceRepository.DidNotReceive().Update(Arg.Any<EmployeeAbsence>());
    }

    /// <summary>
    /// A changed property on the tracked entity is enough for EF to write it at <c>SaveChanges</c> and raise
    /// <c>EntityUpdating</c> -- the hook path. The entity must come out of the run untouched.
    /// </summary>
    [Fact]
    public async Task Should_Not_Modify_The_Loaded_Absence_Entity()
    {
        var absence = AdvanceLeave(alreadyPaid: false);
        var service = Build(Repo(absence));

        await service.CalculateAsync(AdvanceLeaveOffCycle());

        absence.AdvanceLeavePaid.ShouldBeFalse();
    }

    [Fact]
    public async Task Should_Not_Write_When_The_Absence_Is_Already_Flagged()
    {
        var service = Build(Repo(AdvanceLeave(alreadyPaid: true)));

        await service.CalculateAsync(AdvanceLeaveOffCycle());

        await _flagWriter.DidNotReceiveWithAnyArgs().MarkAdvanceLeavePaidAsync(default);
    }

    /// <summary>
    /// Hand-built services (no DI) have no writer and no change tracker: the in-memory flip is the whole write,
    /// and the repository is still never asked to update.
    /// </summary>
    [Fact]
    public async Task Should_Set_The_InMemory_Flag_Without_A_Repository_Update_When_No_Writer_Is_Injected()
    {
        var absence = AdvanceLeave(alreadyPaid: false);
        var absenceRepository = Repo(absence);
        var service = Build(absenceRepository, injectWriter: false);

        await service.CalculateAsync(AdvanceLeaveOffCycle());

        absence.AdvanceLeavePaid.ShouldBeTrue();
        await absenceRepository.DidNotReceive().UpdateAsync(Arg.Any<EmployeeAbsence>());
    }
}
