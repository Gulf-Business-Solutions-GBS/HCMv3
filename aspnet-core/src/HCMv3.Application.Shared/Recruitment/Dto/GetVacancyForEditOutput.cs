namespace HCMv3.Recruitment.Dto;

/// <summary>
/// Output of <c>GetVacancyForEdit</c>.
/// </summary>
public class GetVacancyForEditOutput
{
    public CreateOrEditVacancyDto Vacancy { get; set; }

    /// <summary>
    /// Legacy computed <c>Vacancy.ActualDaysToFill</c>, shown read-only on the form. See
    /// <see cref="VacancyDto.ActualDaysToFill"/>.
    /// </summary>
    public double ActualDaysToFill { get; set; }
}
