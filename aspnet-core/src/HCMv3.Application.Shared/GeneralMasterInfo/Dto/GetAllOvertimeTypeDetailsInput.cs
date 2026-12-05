using Abp.Application.Services.Dto;
using Abp.Extensions;
using Abp.Runtime.Validation;

namespace HCMv3.GeneralMasterInfo.Dto;

/// <summary>
/// Paged/sorted input for listing overtime type details (pure detail record: no Code/Name filter).
/// </summary>
public class GetAllOvertimeTypeDetailsInput : PagedAndSortedResultRequestDto, IShouldNormalize
{
    /// <summary>Only the details of this overtime type: the Detail tab of the Overtime Type page.</summary>
    public int? OvertimeTypeId { get; set; }

    public void Normalize()
    {
        if (Sorting.IsNullOrWhiteSpace())
        {
            Sorting = "Id ASC";
        }
    }
}
