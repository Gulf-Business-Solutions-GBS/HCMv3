using System;
using System.Collections.Generic;
using System.Linq;
using Abp.Domain.Repositories;
using HCMv3.PersonnelAdministration;

namespace HCMv3.PayrollManagement.Services;

/// <summary>
/// The three LHRMS rules deciding how a leaver is treated by employee selection. Shared by the engine
/// (<see cref="PayrollEngineService"/>) and the screen's employee picker (<see cref="PayrollRunCandidateSelector"/>),
/// so the two cannot disagree about who is due.
/// </summary>
public static class PayrollSeparationRules
{
    /// <summary>
    /// Employees with a non-revoked separation whose <c>LastDayInService</c> is on or after the 1st of
    /// <paramref name="payrollDate"/>'s month: a leaver stays in REGULAR payroll through the last month worked.
    /// Legacy <c>Program.GetEmployeeList</c> / <c>uscPayrollEngine.BuildEmployeePopupList</c> (LHRMS 62bf08847).
    /// </summary>
    public static HashSet<int> GetEmployeeIdsInServiceDuring(
        IRepository<EmployeeSeparation> separationRepository,
        List<int> employeeIds,
        DateTime payrollDate)
    {
        if (employeeIds.Count == 0)
        {
            return new HashSet<int>();
        }

        var monthStart = PayrollRunGates.MonthStart(payrollDate);

        return new HashSet<int>(separationRepository.GetAll()
            .Where(s => employeeIds.Contains(s.EmployeeId)
                        && s.RevokeDate == null
                        && s.LastDayInService >= monthStart)
            .Select(s => s.EmployeeId)
            .ToList());
    }

    /// <summary>
    /// Legacy <c>EmployeeSeparation.GetEmployeeOidsWithCurrentSeparation</c> (lines 730-758): those with a
    /// NON-REVOKED separation that is not superseded by a rejoin -- no rejoin at all, or the latest one starting
    /// on or before that separation's <c>SubmissionDate</c>.
    /// </summary>
    /// <param name="rejoinRepository">When null, no rejoin is seen.</param>
    public static HashSet<int> GetEmployeeIdsWithCurrentSeparation(
        IRepository<EmployeeSeparation> separationRepository,
        IRepository<EmployeeRejoin> rejoinRepository,
        List<int> employeeIds)
    {
        if (employeeIds.Count == 0)
        {
            return new HashSet<int>();
        }

        var separations = separationRepository.GetAll()
            .Where(r => employeeIds.Contains(r.EmployeeId) && r.RevokeDate == null)
            .Select(r => new { r.EmployeeId, r.SubmissionDate })
            .ToList();

        var latestRejoin = GetLatestRejoinDates(rejoinRepository, separations.Select(r => r.EmployeeId));

        return new HashSet<int>(separations
            .Where(r => !latestRejoin.TryGetValue(r.EmployeeId, out var rejoinDate) || rejoinDate <= r.SubmissionDate)
            .Select(r => r.EmployeeId));
    }

    /// <summary>
    /// Legacy <c>Program.GetEmployeeOidsWithProcessedEndOfService</c> (LHRMS c195da547): those already settled by
    /// an End Of Service off-cycle in <paramref name="payrollDate"/>'s month. A regular run must leave them out or
    /// it pays the final month a second time. A rejoin after the settlement starts a new service cycle, so it
    /// lifts the exclusion.
    /// </summary>
    /// <param name="rejoinRepository">When null, no rejoin is seen.</param>
    public static HashSet<int> GetEmployeeIdsWithProcessedEndOfService(
        IRepository<SalaryRegister> salaryRegisterRepository,
        IRepository<PayrollReasonType> reasonTypeRepository,
        IRepository<EmployeeRejoin> rejoinRepository,
        List<int> employeeIds,
        DateTime payrollDate)
    {
        if (employeeIds.Count == 0)
        {
            return new HashSet<int>();
        }

        var reasonIds = reasonTypeRepository.GetAll()
            .Where(r => r.NameEn == PayrollOffCycleReasons.EndOfService)
            .Select(r => (int?)r.Id)
            .ToList();

        if (reasonIds.Count == 0)
        {
            return new HashSet<int>();
        }

        var monthStart = PayrollRunGates.MonthStart(payrollDate);
        var nextMonthStart = monthStart.AddMonths(1);

        var settled = salaryRegisterRepository.GetAll()
            .Where(r => employeeIds.Contains(r.EmployeeId)
                        && r.PayrollRunType == PayrollRunType.OffCycle
                        && reasonIds.Contains(r.PayrollReasonTypeId)
                        && r.ForPeriod == r.InPeriod
                        && r.InPeriod >= monthStart
                        && r.InPeriod < nextMonthStart)
            .Select(r => new { r.EmployeeId, r.OffCyclePaymentDate })
            .ToList();

        var latestRejoin = GetLatestRejoinDates(rejoinRepository, settled.Select(r => r.EmployeeId));

        return new HashSet<int>(settled
            .Where(r => !latestRejoin.TryGetValue(r.EmployeeId, out var rejoinDate) || rejoinDate <= r.OffCyclePaymentDate)
            .Select(r => r.EmployeeId));
    }

    private static Dictionary<int, DateTime> GetLatestRejoinDates(
        IRepository<EmployeeRejoin> rejoinRepository,
        IEnumerable<int> employeeIds)
    {
        var ids = employeeIds.Distinct().ToList();

        return rejoinRepository == null || ids.Count == 0
            ? new Dictionary<int, DateTime>()
            : rejoinRepository.GetAll()
                .Where(r => ids.Contains(r.EmployeeId))
                .Select(r => new { r.EmployeeId, r.RejoinDate })
                .ToList()
                .GroupBy(r => r.EmployeeId)
                .ToDictionary(g => g.Key, g => g.Max(r => r.RejoinDate));
    }
}
