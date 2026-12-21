using System;
using System.ComponentModel.DataAnnotations;

namespace HCMv3.SurveyManagement.Dto;

/// <summary>
/// Create/Update input DTO for <see cref="Survey"/>. <c>Id == null</c> means create; otherwise update.
/// </summary>
public class CreateOrEditSurveyDto
{
    public int? Id { get; set; }

    [StringLength(GeneralMasterInfo.SimpleLookupConsts.MaxCodeLength)]
    public string Code { get; set; }

    [Required]
    [StringLength(GeneralMasterInfo.SimpleLookupConsts.MaxNameLength)]
    public string NameEn { get; set; }

    [Required]
    [StringLength(GeneralMasterInfo.SimpleLookupConsts.MaxNameLength)]
    public string NameAr { get; set; }

    [Required]
    public DateTime StartDate { get; set; }

    [Required]
    public DateTime EndDate { get; set; }

    /// <summary>
    /// The survey's questions, edited inside the survey form as in legacy
    /// (<c>Survey_SurveyDetail_ListView</c>). <c>null</c> means the caller did not send the list, so the
    /// stored questions are left alone.
    /// </summary>
    public System.Collections.Generic.List<CreateOrEditSurveyDetailDto> Questions { get; set; }
}
