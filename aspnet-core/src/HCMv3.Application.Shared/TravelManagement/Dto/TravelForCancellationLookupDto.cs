using System;

namespace HCMv3.TravelManagement.Dto;

/// <summary>
/// A trip that can be cancelled, with the fields the legacy cancellation form showed read-only once the
/// request was picked: employee, applicant, travel type, start and end date.
/// </summary>
public class TravelForCancellationLookupDto
{
    public int Id { get; set; }

    public string Code { get; set; }

    public string EmployeeCode { get; set; }

    public string EmployeeFullNameEn { get; set; }

    public string ApplicantFullNameEn { get; set; }

    public string TravelTypeNameEn { get; set; }

    public DateTime StartDate { get; set; }

    public DateTime EndDate { get; set; }
}
