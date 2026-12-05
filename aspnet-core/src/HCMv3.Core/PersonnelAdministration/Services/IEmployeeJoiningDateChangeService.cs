using System;
using System.Threading.Tasks;
using Abp.Domain.Services;

namespace HCMv3.PersonnelAdministration.Services;

/// <summary>
/// Legacy <c>Employee.ValidateJoiningDate</c>, the part that runs once the salary-register guard has passed: when an
/// existing employee's joining date changes, every "first" record that was created on hire follows the new date.
/// See <see cref="EmployeeJoiningDateChangeService"/> for the exact list.
/// </summary>
public interface IEmployeeJoiningDateChangeService : IDomainService
{
    /// <summary>
    /// Cascades a joining-date change for <paramref name="employee"/> from <paramref name="previousJoiningDate"/>
    /// to <c>employee.JoiningDate</c>. No-op when the two dates are the same day. The caller must already have run
    /// <see cref="IEmployeeValidator.EnsureJoiningDateCanChange"/>.
    /// </summary>
    Task ApplyAsync(Employee employee, DateTime previousJoiningDate);
}
