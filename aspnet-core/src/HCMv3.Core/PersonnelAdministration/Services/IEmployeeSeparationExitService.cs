using System;
using System.Threading.Tasks;
using Abp.Domain.Services;

namespace HCMv3.PersonnelAdministration.Services;

/// <summary>
/// The rest of legacy <c>EmployeeSeparation</c>'s save/delete logic (the on-hold part lives in
/// <see cref="ISeparationOnHoldService"/>): the "exit already settled" and "exit already entered" refusals, the
/// side effects on contract, time register and payroll retro date, and reactivating the employee when an exit is
/// revoked or deleted.
/// </summary>
public interface IEmployeeSeparationExitService : IDomainService
{
    /// <summary>
    /// Legacy <c>RecomputeNoticePeriod</c>: days from submission to last day in service, counting the submission
    /// day unless <c>NoticePeriodDaysExcludingSubmissionDate</c> is on. An exit ending the day it was submitted
    /// (or with no last day yet) has a notice period of 1.
    /// </summary>
    Task<int> CalculateNoticePeriodDaysAsync(DateTime submissionDate, DateTime? lastDayInService);

    /// <summary>
    /// Legacy <c>PerformValidations</c>/<c>ValidatePreviousEntry</c>: refuses when a Full &amp; Final payment has been
    /// made since the employee's current period of service started (joining date, the earliest evaluation date, or
    /// the latest same-code rejoin on or before <paramref name="submissionDate"/>, whichever is latest).
    /// </summary>
    Task EnsureNotSettledAsync(int employeeId, DateTime submissionDate);

    /// <summary>
    /// Legacy <c>PerformValidations</c>: refuses a second un-revoked exit in the employee's current period of
    /// service. <paramref name="separationId"/> is the exit being saved, which does not count.
    /// </summary>
    Task EnsureNoOtherActiveExitAsync(int employeeId, DateTime submissionDate, int? separationId);

    /// <summary>
    /// Legacy <c>SaveOtherInfo</c>: the latest contract ends on the last day in service (or is reopened to
    /// 31/12/9999 when the exit is revoked), the employee's time register days after the last day in service are
    /// deleted, and payroll recalculates from the last day in service.
    /// </summary>
    Task ApplyAsync(EmployeeSeparation separation);

    /// <summary>
    /// Legacy <c>ReactivateAfterExitRemoval</c>: when an exit whose last day in service has already passed is
    /// revoked or deleted, and the employee has no other valid exit, the employee and their login become active
    /// again.
    /// </summary>
    Task ReactivateAfterExitRemovalAsync(int employeeId, int separationId, DateTime previousLastDayInService);
}
