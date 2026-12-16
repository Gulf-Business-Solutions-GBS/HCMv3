using Abp.Application.Services.Dto;
using Abp.Extensions;
using Abp.Runtime.Validation;

namespace HCMv3.PayrollManagement.Dto;

/// <summary>
/// Paged/sorted/filtered input for listing cost registers.
/// </summary>
public class GetAllCostRegistersInput : PagedAndSortedResultRequestDto, IShouldNormalize
{
    /// <summary>
    /// Optional filter by Employee.
    /// </summary>
    public int? EmployeeId { get; set; }

    public void Normalize()
    {
        if (Sorting.IsNullOrWhiteSpace())
        {
            Sorting = "Period DESC";
        }
    }
}

/// <summary>Input of the employee lookup offered in the cost register dialog.</summary>
public class GetCostRegisterEmployeesInput
{
    /// <summary>Optional text matched against the employee's code and English and Arabic names.</summary>
    public string Filter { get; set; }
}
