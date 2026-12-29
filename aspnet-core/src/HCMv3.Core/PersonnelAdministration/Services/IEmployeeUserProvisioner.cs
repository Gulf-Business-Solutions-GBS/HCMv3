using System.Threading.Tasks;
using Abp.Domain.Services;

namespace HCMv3.PersonnelAdministration.Services;

/// <summary>
/// Gives a NEW employee a login: legacy <c>Employee.AddSystemUser</c>. Shared by every path that creates an
/// employee (employee screen, recruitment Joined hand-off, rejoin with a new code), as legacy ran it from
/// <c>Employee.OnSaving</c>. See <see cref="EmployeeUserProvisioner"/>.
/// </summary>
public interface IEmployeeUserProvisioner : IDomainService
{
    /// <summary>
    /// A blank <see cref="Employee.LoginID"/> becomes the employee's <see cref="Employee.Code"/>. Call after the
    /// code is assigned and BEFORE <see cref="IEmployeeValidator.Validate"/>, so the duplicate Login ID rule sees
    /// the value that will be saved.
    /// </summary>
    void AssignLoginIdIfEmpty(Employee employee);

    /// <summary>
    /// Creates the user named by <see cref="Employee.LoginID"/> when there is none, and sets
    /// <see cref="Employee.UserId"/>. Call after validation and before the employee is inserted.
    /// </summary>
    Task EnsureUserAsync(Employee employee);
}
