using Abp.Application.Services.Dto;
using Abp.Extensions;
using Abp.Runtime.Validation;

namespace HCMv3.PayrollManagement.Dto;

/// <summary>
/// Paged/sorted/filtered input for listing payroll calendars.
/// </summary>
public class GetAllPayrollCalendarsInput : PagedAndSortedResultRequestDto, IShouldNormalize
{
    /// <summary>Free-text search over payroll area code/name, month, year and the start/end dates (yyyy-MM-dd).</summary>
    public string Filter { get; set; }

    public int? PayrollAreaId { get; set; }

    public void Normalize()
    {
        if (Sorting.IsNullOrWhiteSpace())
        {
            Sorting = "StartDate ASC";
        }
    }
}
