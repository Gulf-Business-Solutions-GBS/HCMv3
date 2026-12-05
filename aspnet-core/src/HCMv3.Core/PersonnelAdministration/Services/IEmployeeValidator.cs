using System;
using Abp.Domain.Services;

namespace HCMv3.PersonnelAdministration.Services;

/// <summary>
/// Save-time checks every new or changed <see cref="Employee"/> must pass, whichever path writes it. See
/// <see cref="EmployeeValidator"/>.
/// </summary>
public interface IEmployeeValidator : IDomainService
{
    /// <summary>Throws <c>UserFriendlyException</c> on the first rule the employee breaks.</summary>
    void Validate(Employee employee);

    /// <summary>
    /// Legacy <c>Employee.ValidateJoiningDate</c> guard: once a salary register exists for the employee the
    /// joining date is frozen. Throws <c>UserFriendlyException</c> when <paramref name="newJoiningDate"/>
    /// differs from <paramref name="previousJoiningDate"/> and the employee has any salary register row.
    /// No-op when the date is unchanged.
    /// </summary>
    void EnsureJoiningDateCanChange(int employeeId, DateTime previousJoiningDate, DateTime newJoiningDate);
}
