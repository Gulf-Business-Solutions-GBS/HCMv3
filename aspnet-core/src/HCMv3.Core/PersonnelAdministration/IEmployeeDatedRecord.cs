using System;

namespace HCMv3.PersonnelAdministration;

/// <summary>
/// An employee's dated history record (contract, org assignment, basic pay, ...): belongs to one employee and
/// starts on a date. Lets <c>EmployeeJoiningDateChangeService</c> move "the first record of each kind" with one
/// query shape, as legacy <c>Employee.ValidateJoiningDate</c> did one block per type.
/// </summary>
public interface IEmployeeDatedRecord
{
    int EmployeeId { get; }

    DateTime StartDate { get; set; }
}
