using System;
using Abp.Application.Services.Dto;

namespace HCMv3.Recruitment.Dto;

/// <summary>
/// Read/list DTO for <see cref="InterviewDetails"/>.
/// </summary>
public class InterviewDetailsDto : EntityDto<int>
{
    public int ApplicationStatusId { get; set; }

    public DateTime InterviewDate { get; set; }

    public DateTime InterviewTime { get; set; }

    public string Place { get; set; }

    public int? Interviewer1Id { get; set; }

    public int? Interviewer2Id { get; set; }

    public int? Interviewer3Id { get; set; }

    // Legacy shows each interviewer as Employee.CodeWithFullNameEn in the grid.
    public string Interviewer1Code { get; set; }
    public string Interviewer1FullNameEn { get; set; }
    public string Interviewer1FullNameAr { get; set; }
    public string Interviewer2Code { get; set; }
    public string Interviewer2FullNameEn { get; set; }
    public string Interviewer2FullNameAr { get; set; }
    public string Interviewer3Code { get; set; }
    public string Interviewer3FullNameEn { get; set; }
    public string Interviewer3FullNameAr { get; set; }
    public string Comments1 { get; set; }

    public string Comments2 { get; set; }

    public string Comments3 { get; set; }
}
