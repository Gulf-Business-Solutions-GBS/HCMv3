using System.ComponentModel.DataAnnotations;
using HCMv3.GeneralMasterInfo;

namespace HCMv3.TimeManagement.Dto;

/// <summary>
/// Input for copying a <see cref="DutyPeriod"/> under a new name (legacy <c>DutyPeriodCopy</c> popup: the
/// source duty period plus the new NameEn / NameAr). The header and every week row are copied, the code is
/// generated.
/// </summary>
public class CopyDutyPeriodInput
{
    [Range(1, int.MaxValue)]
    public int DutyPeriodId { get; set; }

    [Required]
    [StringLength(SimpleLookupConsts.MaxNameLength)]
    public string NameEn { get; set; }

    /// <summary>
    /// Optional. Falls back to <see cref="NameEn"/> when blank, as the legacy NameEn setter did.
    /// </summary>
    [StringLength(SimpleLookupConsts.MaxNameLength)]
    public string NameAr { get; set; }
}
