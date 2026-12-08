using System.ComponentModel.DataAnnotations;

namespace HCMv3.PayrollManagement.Dto;

/// <summary>
/// Input for "Copy Grade" (legacy <c>EmployeeSubGroupCopy</c>): creates a new grade in
/// <see cref="TargetEmployeeGroupId"/> from <see cref="SourceEmployeeSubGroupId"/>, copying the header fields
/// and each setting tab whose flag is set. All flags default to true, as in legacy.
/// </summary>
public class CopyEmployeeSubGroupInput
{
    [Range(1, int.MaxValue)]
    public int SourceEmployeeSubGroupId { get; set; }

    [Range(1, int.MaxValue)]
    public int TargetEmployeeGroupId { get; set; }

    [Required]
    public string NameEn { get; set; }

    /// <summary>
    /// Optional: when blank the English name is used (legacy NameEn mirror).
    /// </summary>
    public string NameAr { get; set; }

    public bool CopyLeave { get; set; } = true;
    public bool CopyIndemnity { get; set; } = true;
    public bool CopyAirTicket { get; set; } = true;
    public bool CopyHealthReimburse { get; set; } = true;
    public bool CopyBenefit { get; set; } = true;
    public bool CopyFund { get; set; } = true;
    public bool CopyPayment { get; set; } = true;
    public bool CopyAssetAllowance { get; set; } = true;
    public bool CopyBonus { get; set; } = true;
    public bool CopyCommission { get; set; } = true;
    public bool CopyWageType { get; set; } = true;
    public bool CopyLeaveTypes { get; set; } = true;
}
