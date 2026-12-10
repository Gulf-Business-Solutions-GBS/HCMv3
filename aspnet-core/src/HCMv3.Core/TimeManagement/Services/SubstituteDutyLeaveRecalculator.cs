using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Abp.Domain.Repositories;
using Abp.UI;
using HCMv3.PayrollManagement;
using HCMv3.PersonnelAdministration;
using HCMv3.PersonnelAdministration.Services;

namespace HCMv3.TimeManagement.Services;

/// <inheritdoc cref="ISubstituteDutyLeaveRecalculator"/>
/// <remarks>
/// The day count itself is <see cref="IEmployeeAbsenceCalculationService.CalculateTotalLeaveDaysAsync(EmployeeAbsence)"/>
/// -- the same formula legacy repeated inline (full-day: calendar days less excluded days; hourly: the
/// duty-day fraction less excluded days, floored at zero). The balance check is the leave rule validator's,
/// with the days the leave already holds credited back, exactly as legacy added <c>prevTotalLeaveDays</c> to
/// the balance before comparing. Only leave that is in effect is touched: leave still awaiting approval has
/// not been charged to the quota and is worked out again when it is approved.
/// </remarks>
public class SubstituteDutyLeaveRecalculator : HCMv3DomainServiceBase, ISubstituteDutyLeaveRecalculator
{
    private readonly IRepository<EmployeeAbsence> _absenceRepository;
    private readonly IRepository<AbsenceType> _absenceTypeRepository;
    private readonly IEmployeeAbsenceCalculationService _calculationService;
    private readonly ILeaveRuleValidator _leaveRuleValidator;
    private readonly ILeaveQuotaLedger _quotaLedger;

    public SubstituteDutyLeaveRecalculator(
        IRepository<EmployeeAbsence> absenceRepository,
        IRepository<AbsenceType> absenceTypeRepository,
        IEmployeeAbsenceCalculationService calculationService,
        ILeaveRuleValidator leaveRuleValidator,
        ILeaveQuotaLedger quotaLedger)
    {
        _absenceRepository = absenceRepository;
        _absenceTypeRepository = absenceTypeRepository;
        _calculationService = calculationService;
        _leaveRuleValidator = leaveRuleValidator;
        _quotaLedger = quotaLedger;
    }

    public async Task RecalculateAsync(int employeeId, params DateTime[] dates)
    {
        var days = (dates ?? Array.Empty<DateTime>())
            .Where(d => d != default)
            .Select(d => d.Date)
            .Distinct()
            .ToList();

        if (employeeId <= 0 || days.Count == 0)
        {
            return;
        }

        var first = days.Min();
        var last = days.Max();

        // Narrowed in the database to the span of the dates, then to the exact dates in memory.
        var candidates = _absenceRepository.GetAll()
            .Where(a => a.EmployeeId == employeeId && a.StartDate <= last.AddDays(1) && a.EndDate >= first)
            .ToList();

        var leaves = candidates
            .Where(a => IsEffective(a) && days.Any(d => a.StartDate.Date <= d && a.EndDate.Date >= d))
            .OrderBy(a => a.StartDate)
            .ToList();

        foreach (var leave in leaves)
        {
            var previousDays = leave.TotalLeaveDays;
            var currentDays = await _calculationService.CalculateTotalLeaveDaysAsync(leave);

            if (Math.Abs(currentDays - previousDays) < 0.0005)
            {
                continue;
            }

            if (currentDays > previousDays)
            {
                await EnsureQuotaIsAvailableAsync(leave, previousDays, currentDays);
            }

            await _quotaLedger.MoveAsync(
                leave.EmployeeId, leave.AbsenceTypeId, previousDays, leave.StartDate,
                leave.AbsenceTypeId, currentDays, leave.StartDate);

            leave.TotalLeaveDays = currentDays;
            await _absenceRepository.UpdateAsync(leave);
        }
    }

    /// <summary>Legacy <c>CheckQuotaBalance</c>: "Absence Quota not available" / "Not Enough Quota".</summary>
    private async Task EnsureQuotaIsAvailableAsync(EmployeeAbsence leave, double previousDays, double currentDays)
    {
        var availability = await _leaveRuleValidator.GetQuotaAvailabilityAsync(new LeaveRuleContext
        {
            EmployeeId = leave.EmployeeId,
            AbsenceTypeId = leave.AbsenceTypeId,
            StartDate = leave.StartDate,
            EndDate = leave.EndDate,
            TotalLeaveDays = currentDays,
            AbsenceHours = leave.AbsenceHours,
            ExcludeEmployeeAbsenceId = leave.Id,
            EmployeeAbsenceId = leave.Id,
            IsNew = false,
            DaysAlreadyCounted = previousDays,
            ExcludeWorkflowRequestId = leave.WorkflowRequestId,
        });

        if (availability.Kind == LeaveQuotaKind.NotControlled || currentDays <= availability.Available)
        {
            return;
        }

        var typeName = _absenceTypeRepository.GetAll()
            .Where(t => t.Id == leave.AbsenceTypeId)
            .Select(t => t.NameEn)
            .FirstOrDefault();

        throw new UserFriendlyException(L(
            "SubstituteDutyLeavesNotEnoughQuota",
            typeName,
            leave.StartDate.ToString("dd/MM/yyyy"),
            leave.EndDate.ToString("dd/MM/yyyy"),
            $"{availability.Available:0.###}",
            $"{currentDays:0.###}"));
    }

    private static bool IsEffective(EmployeeAbsence leave)
    {
        return leave.WorkflowStatus is null
            or HCMv3.Workflow.RequestStatus.Approved
            or HCMv3.Workflow.RequestStatus.Closed;
    }
}
