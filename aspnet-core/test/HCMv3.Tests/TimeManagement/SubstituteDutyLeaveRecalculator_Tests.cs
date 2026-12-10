using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Abp.Domain.Repositories;
using Abp.Localization;
using Abp.UI;
using HCMv3.PayrollManagement;
using HCMv3.PersonnelAdministration;
using HCMv3.PersonnelAdministration.Services;
using HCMv3.TimeManagement.Services;
using HCMv3.Workflow;
using NSubstitute;
using Shouldly;
using Xunit;

namespace HCMv3.Tests.TimeManagement;

/// <summary>
/// The legacy leave recalculation a substitute duty triggers, with the day count, the balance and the quota
/// ledger stubbed: what is under test is which leaves are reworked and what is done with the new figure.
/// </summary>
// ReSharper disable once InconsistentNaming
public class SubstituteDutyLeaveRecalculator_Tests : AppTestBase
{
    private const int EmployeeId = 7;
    private const int AbsenceTypeId = 3;

    private readonly List<EmployeeAbsence> _leaves = new();
    private readonly IRepository<EmployeeAbsence> _absenceRepository = Substitute.For<IRepository<EmployeeAbsence>>();
    private readonly IEmployeeAbsenceCalculationService _calculation = Substitute.For<IEmployeeAbsenceCalculationService>();
    private readonly ILeaveRuleValidator _validator = Substitute.For<ILeaveRuleValidator>();
    private readonly ILeaveQuotaLedger _ledger = Substitute.For<ILeaveQuotaLedger>();

    private SubstituteDutyLeaveRecalculator CreateRecalculator()
    {
        _absenceRepository.GetAll().Returns(_ => _leaves.AsQueryable());

        var absenceTypes = Substitute.For<IRepository<AbsenceType>>();
        absenceTypes.GetAll().Returns(_ => new List<AbsenceType> { new AbsenceType { Id = AbsenceTypeId, NameEn = "Annual" } }.AsQueryable());

        _validator.GetQuotaAvailabilityAsync(Arg.Any<LeaveRuleContext>())
            .Returns(new LeaveQuotaAvailability { Kind = LeaveQuotaKind.QuotaRow, Available = 100 });

        return new SubstituteDutyLeaveRecalculator(_absenceRepository, absenceTypes, _calculation, _validator, _ledger)
        {
            LocalizationManager = LocalIocManager.Resolve<ILocalizationManager>()
        };
    }

    private EmployeeAbsence AddLeave(int id, DateTime start, DateTime end, double days, RequestStatus? status = null, int employeeId = EmployeeId)
    {
        var leave = new EmployeeAbsence
        {
            Id = id,
            EmployeeId = employeeId,
            AbsenceTypeId = AbsenceTypeId,
            StartDate = start,
            EndDate = end,
            TotalLeaveDays = days,
            WorkflowStatus = status
        };
        _leaves.Add(leave);
        return leave;
    }

    [Fact]
    public async Task Should_Update_Leave_Days_And_Move_The_Quota_When_The_Count_Changes()
    {
        var leave = AddLeave(1, new DateTime(2026, 3, 1), new DateTime(2026, 3, 5), 5);
        _calculation.CalculateTotalLeaveDaysAsync(leave).Returns(4d);
        var recalculator = CreateRecalculator();

        await recalculator.RecalculateAsync(EmployeeId, new DateTime(2026, 3, 3));

        leave.TotalLeaveDays.ShouldBe(4);
        await _ledger.Received(1).MoveAsync(EmployeeId, AbsenceTypeId, 5, leave.StartDate, AbsenceTypeId, 4, leave.StartDate);
        await _absenceRepository.Received(1).UpdateAsync(leave);
    }

    [Fact]
    public async Task Should_Leave_The_Leave_Alone_When_The_Count_Is_Unchanged()
    {
        var leave = AddLeave(1, new DateTime(2026, 3, 1), new DateTime(2026, 3, 5), 5);
        _calculation.CalculateTotalLeaveDaysAsync(leave).Returns(5d);
        var recalculator = CreateRecalculator();

        await recalculator.RecalculateAsync(EmployeeId, new DateTime(2026, 3, 3));

        await _ledger.DidNotReceiveWithAnyArgs().MoveAsync(default, default, default, default, default, default, default);
        await _absenceRepository.DidNotReceive().UpdateAsync(Arg.Any<EmployeeAbsence>());
    }

    [Fact]
    public async Task Should_Only_Rework_Effective_Leaves_Of_The_Employee_That_Cover_The_Date()
    {
        var covering = AddLeave(1, new DateTime(2026, 3, 1), new DateTime(2026, 3, 5), 5);
        var elsewhere = AddLeave(2, new DateTime(2026, 4, 1), new DateTime(2026, 4, 5), 5);
        var pending = AddLeave(3, new DateTime(2026, 3, 1), new DateTime(2026, 3, 5), 5, RequestStatus.Open);
        var otherEmployee = AddLeave(4, new DateTime(2026, 3, 1), new DateTime(2026, 3, 5), 5, employeeId: 99);
        _calculation.CalculateTotalLeaveDaysAsync(Arg.Any<EmployeeAbsence>()).Returns(4d);
        var recalculator = CreateRecalculator();

        await recalculator.RecalculateAsync(EmployeeId, new DateTime(2026, 3, 3));

        covering.TotalLeaveDays.ShouldBe(4);
        elsewhere.TotalLeaveDays.ShouldBe(5);
        pending.TotalLeaveDays.ShouldBe(5);
        otherEmployee.TotalLeaveDays.ShouldBe(5);
    }

    [Fact]
    public async Task Should_Rework_Leaves_On_Both_The_Old_And_The_New_Date()
    {
        var first = AddLeave(1, new DateTime(2026, 3, 1), new DateTime(2026, 3, 5), 5);
        var second = AddLeave(2, new DateTime(2026, 4, 1), new DateTime(2026, 4, 5), 5, RequestStatus.Approved);
        _calculation.CalculateTotalLeaveDaysAsync(first).Returns(6d);
        _calculation.CalculateTotalLeaveDaysAsync(second).Returns(4d);
        var recalculator = CreateRecalculator();

        await recalculator.RecalculateAsync(EmployeeId, new DateTime(2026, 3, 3), new DateTime(2026, 4, 2));

        first.TotalLeaveDays.ShouldBe(6);
        second.TotalLeaveDays.ShouldBe(4);
    }

    [Fact]
    public async Task Should_Refuse_When_The_Extra_Days_Do_Not_Fit_The_Quota()
    {
        var leave = AddLeave(1, new DateTime(2026, 3, 1), new DateTime(2026, 3, 5), 4);
        _calculation.CalculateTotalLeaveDaysAsync(leave).Returns(5d);
        var recalculator = CreateRecalculator();
        _validator.GetQuotaAvailabilityAsync(Arg.Any<LeaveRuleContext>())
            .Returns(new LeaveQuotaAvailability { Kind = LeaveQuotaKind.QuotaRow, Available = 4.5 });

        await Should.ThrowAsync<UserFriendlyException>(async () =>
            await recalculator.RecalculateAsync(EmployeeId, new DateTime(2026, 3, 3)));

        leave.TotalLeaveDays.ShouldBe(4);
        await _ledger.DidNotReceiveWithAnyArgs().MoveAsync(default, default, default, default, default, default, default);
    }

    [Fact]
    public async Task Should_Credit_The_Days_Already_Held_When_Checking_The_Quota()
    {
        var leave = AddLeave(1, new DateTime(2026, 3, 1), new DateTime(2026, 3, 5), 4);
        _calculation.CalculateTotalLeaveDaysAsync(leave).Returns(5d);
        var recalculator = CreateRecalculator();

        await recalculator.RecalculateAsync(EmployeeId, new DateTime(2026, 3, 3));

        await _validator.Received(1).GetQuotaAvailabilityAsync(Arg.Is<LeaveRuleContext>(c =>
            c.DaysAlreadyCounted == 4 && c.TotalLeaveDays == 5 && c.ExcludeEmployeeAbsenceId == 1 && !c.IsNew));
        leave.TotalLeaveDays.ShouldBe(5);
    }

    [Fact]
    public async Task Should_Not_Check_The_Quota_When_The_Leave_Gets_Shorter()
    {
        var leave = AddLeave(1, new DateTime(2026, 3, 1), new DateTime(2026, 3, 5), 5);
        _calculation.CalculateTotalLeaveDaysAsync(leave).Returns(4d);
        var recalculator = CreateRecalculator();

        await recalculator.RecalculateAsync(EmployeeId, new DateTime(2026, 3, 3));

        await _validator.DidNotReceive().GetQuotaAvailabilityAsync(Arg.Any<LeaveRuleContext>());
    }

    [Fact]
    public async Task Should_Do_Nothing_Without_A_Date()
    {
        AddLeave(1, new DateTime(2026, 3, 1), new DateTime(2026, 3, 5), 5);
        var recalculator = CreateRecalculator();

        await recalculator.RecalculateAsync(EmployeeId);
        await recalculator.RecalculateAsync(EmployeeId, default(DateTime));

        await _calculation.DidNotReceive().CalculateTotalLeaveDaysAsync(Arg.Any<EmployeeAbsence>());
    }
}
