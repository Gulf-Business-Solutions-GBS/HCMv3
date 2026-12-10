using System;
using System.Threading.Tasks;
using Abp.Domain.Services;

namespace HCMv3.TimeManagement.Services;

/// <summary>
/// Legacy <c>EmployeeSubstituteDuty.RecalculateTotalLeaveDays</c> / <c>CheckQuotaBalance</c>. A substitute
/// duty can turn a working day into a day off (or the reverse), which changes how many days a leave covering
/// that date is charged. Legacy reworked every such leave whenever a substitute duty was saved or deleted;
/// this does the same once the change to the substitute duty has been written.
/// </summary>
public interface ISubstituteDutyLeaveRecalculator : IDomainService
{
    /// <summary>
    /// Recalculates <c>TotalLeaveDays</c> of every effective leave of the employee that covers one of
    /// <paramref name="dates"/> (the substitute date before and after the change), moves the leave quota by
    /// the difference, and refuses the change when the leave would no longer fit the quota. Call it AFTER the
    /// substitute duty change has been flushed, so the leave-day count sees the new set of substitute duties.
    /// </summary>
    Task RecalculateAsync(int employeeId, params DateTime[] dates);
}
