using System;
using System.Linq;
using System.Threading.Tasks;

namespace HCMv3.PersonnelAdministration.Services;

/// <summary>Which announcements a person is shown on their dashboard, and may therefore open the files of.</summary>
public interface INewsAudienceService
{
    /// <summary>
    /// Announcements in their issue-to-expiry window at <paramref name="now"/> that reach this employee.
    /// </summary>
    /// <param name="employeeId">The employee, or null for a user with no employee record.</param>
    Task<IQueryable<News>> GetVisibleNewsAsync(int? employeeId, DateTime now);
}
