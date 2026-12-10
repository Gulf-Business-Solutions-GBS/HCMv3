using System.ComponentModel.DataAnnotations;
using HCMv3.GeneralMasterInfo;

namespace HCMv3.TimeManagement.Dto;

/// <summary>
/// Input for copying a <see cref="TimePolicy"/> under a new name (legacy <c>TimePolicyCopy</c> popup:
/// the source policy plus the new NameEn / NameAr; every setting is copied, the code is generated).
/// </summary>
public class CopyTimePolicyInput
{
    [Range(1, int.MaxValue)]
    public int TimePolicyId { get; set; }

    [Required]
    [StringLength(SimpleLookupConsts.MaxNameLength)]
    public string NameEn { get; set; }

    /// <summary>
    /// Optional. Falls back to <see cref="NameEn"/> when blank, as the legacy NameEn setter did.
    /// </summary>
    [StringLength(SimpleLookupConsts.MaxNameLength)]
    public string NameAr { get; set; }
}
