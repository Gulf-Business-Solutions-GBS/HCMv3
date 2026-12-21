using System.ComponentModel.DataAnnotations;

namespace HCMv3.SurveyManagement.Dto;

/// <summary>
/// Create/Update input DTO for <see cref="EmployeeSurvey"/>. <c>Id == null</c> means create; otherwise
/// update.
/// </summary>
public class CreateOrEditEmployeeSurveyDto
{
    public int? Id { get; set; }

    [Required]
    public int EmployeeId { get; set; }

    [Required]
    public int SurveyId { get; set; }

    /// <summary>
    /// The employee's answers, edited inside the employee survey form as in legacy
    /// (<c>EmployeeSurvey_EmployeeSurveyDetail_ListView</c>). <c>null</c> means the caller did not send the
    /// list, so the stored answers are left alone.
    /// </summary>
    public System.Collections.Generic.List<CreateOrEditEmployeeSurveyDetailDto> Answers { get; set; }
}
