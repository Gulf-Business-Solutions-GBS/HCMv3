using Abp.Application.Services.Dto;
using Abp.Extensions;
using Abp.Runtime.Validation;

namespace HCMv3.GeneralMasterInfo.Dto;

/// <summary>
/// Paged/sorted input for listing disciplinary type details (pure detail record: no Code/Name filter).
/// </summary>
public class GetAllDisciplinaryTypeDetailsInput : PagedAndSortedResultRequestDto, IShouldNormalize
{
    /// <summary>Only the steps of this violation type -- the Detail tab of its detail screen. All steps when omitted.</summary>
    public int? DisciplinaryTypeId { get; set; }

    public void Normalize()
    {
        if (Sorting.IsNullOrWhiteSpace())
        {
            Sorting = "Id ASC";
        }
    }
}
