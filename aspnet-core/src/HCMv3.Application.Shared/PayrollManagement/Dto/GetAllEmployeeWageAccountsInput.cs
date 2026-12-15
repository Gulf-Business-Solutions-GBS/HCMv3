using Abp.Application.Services.Dto;
using Abp.Extensions;
using Abp.Runtime.Validation;

namespace HCMv3.PayrollManagement.Dto;

/// <summary>
/// Paged/sorted/filtered input for listing employee wage accounts.
/// </summary>
public class GetAllEmployeeWageAccountsInput : PagedAndSortedResultRequestDto, IShouldNormalize
{
    /// <summary>Set inside an employee's record; empty on the Finance Posting list of every employee.</summary>
    public int? EmployeeId { get; set; }

    /// <summary>Employee code or name, wage type, or account code or name.</summary>
    public string Filter { get; set; }

    public int? WageTypeId { get; set; }

    public void Normalize()
    {
        if (Sorting.IsNullOrWhiteSpace())
        {
            Sorting = "StartDate ASC";
        }
    }
}
