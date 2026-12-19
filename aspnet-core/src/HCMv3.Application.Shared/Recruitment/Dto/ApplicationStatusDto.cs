using Abp.Application.Services.Dto;

namespace HCMv3.Recruitment.Dto;

/// <summary>
/// Read/list DTO for <see cref="ApplicationStatus"/>.
/// </summary>
public class ApplicationStatusDto : EntityDto<int>
{
    public int? VacancyId { get; set; }

    public string VacancyTitle { get; set; }

    /// <summary>The vacancy's job title: what legacy shows for the vacancy on this screen.</summary>
    public string VacancyJobTitleNameEn { get; set; }

    public string VacancyJobTitleNameAr { get; set; }

    public string CVName { get; set; }

    /// <summary>Legacy <c>ApplicantCV.EmailCVName</c>: what legacy shows for the CV on this screen.</summary>
    public string EmailCVName { get; set; }

    public string ApplicantFullNameAr { get; set; }

    public int? ApplicantCVId { get; set; }

    public string ApplicantFullNameEn { get; set; }

    public AppStatus AppStatus { get; set; }

    public string CoverLetter { get; set; }
}
