using System;
using System.Threading.Tasks;
using Abp.Domain.Services;

namespace HCMv3.TimeManagement.Services;

/// <summary>
/// The two limits the Skip Punch tab of Workflow Settings puts on a missing punch request -- the port of
/// legacy <c>SkipPunchRequest.ValidateSkipPunchRestriction</c> (#6085).
///
/// <list type="bullet">
/// <item><b>Allow Back Dated Days</b> (<c>SK_AllowBackDatedDays</c>): the punch date may be at most that many
/// days before the day the request is raised. 0 means a back dated request is not allowed at all.</item>
/// <item><b>No Of Times Per Month</b> (<c>SK_NoOfTimesPerMonth</c>): an employee may have at most that many
/// requests for one calendar month, counted on the punch date; rejected requests do not count. 0 means no
/// limit.</item>
/// </list>
/// </summary>
public interface ISkipPunchRestrictionValidator : IDomainService
{
    /// <summary>
    /// Throws a <c>UserFriendlyException</c> when a new missing punch request by
    /// <paramref name="employeeId"/> for <paramref name="punchDate"/> breaks either limit.
    /// </summary>
    Task ValidateNewRequestAsync(int employeeId, DateTime punchDate);
}
