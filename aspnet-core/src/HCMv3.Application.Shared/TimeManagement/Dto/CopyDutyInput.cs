using System.ComponentModel.DataAnnotations;
using HCMv3.GeneralMasterInfo;

namespace HCMv3.TimeManagement.Dto;

/// <summary>
/// Input for copying a <see cref="Duty"/> under a new name (legacy <c>DutyCopy</c> popup: the source duty
/// plus the new NameEn / NameAr; every other field is copied, the code is generated).
/// </summary>
public class CopyDutyInput
{
    [Range(1, int.MaxValue)]
    public int DutyId { get; set; }

    [Required]
    [StringLength(SimpleLookupConsts.MaxNameLength)]
    public string NameEn { get; set; }

    /// <summary>
    /// Optional. Falls back to <see cref="NameEn"/> when blank, as the legacy NameEn setter did.
    /// </summary>
    [StringLength(SimpleLookupConsts.MaxNameLength)]
    public string NameAr { get; set; }
}
