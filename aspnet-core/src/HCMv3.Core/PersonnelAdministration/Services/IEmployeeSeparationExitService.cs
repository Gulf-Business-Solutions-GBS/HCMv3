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
    /// Legacy #6007 (<c>PerformValidations</c>, "Check if Employee has any pending Return From Leave"). Does nothing
    /// for a revoked exit. Otherwise, when "Exit Without Leave Return" is not ticked, refuses while the employee
    /// has a leave that still needs its return date (<see cref="GetPendingLeaveReturnAsync"/>). When it is ticked
    /// and <c>EnableNotReturnFromLeaveLogic</c> is on, the employee must have such a leave, and the submission
    /// date and last day in service must both be that leave's end date.
    /// </summary>
    Task EnsureLeaveReturnHandledAsync(EmployeeSeparation separation);

    /// <summary>
    /// Legacy <c>GetPendingLeaveReturnInfo</c>: the first leave with a mandatory return date from which the
    /// employee has not returned and cannot return before <paramref name="lastDayInService"/> (it has already
    /// ended, or it ends on or after that day). <c>null</c> when there is none or
    /// <c>EnableNotReturnFromLeaveLogic</c> is off. Hourly leave is ignored, as in the payroll engine.
    /// </summary>
    Task<PendingLeaveReturn> GetPendingLeaveReturnAsync(int employeeId, DateTime lastDayInService);

    /// <summary>
    /// Legacy <c>EmployeeFnFPayment</c> #6007: an exit cannot be edited once the Full &amp; Final exists, so a new
    /// Full &amp; Final is refused while the employee's current exit (un-revoked, latest submission) has a leave
    /// pending its return date and "Exit Without Leave Return" is not ticked.
    /// </summary>
    Task EnsureLeaveReturnHandledBeforeFullAndFinalAsync(int employeeId);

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

/// <summary>A leave that still needs its return date (legacy #6007).</summary>
public class PendingLeaveReturn
{
    public string LeaveType { get; set; }

    public DateTime StartDate { get; set; }

    public DateTime EndDate { get; set; }
}
