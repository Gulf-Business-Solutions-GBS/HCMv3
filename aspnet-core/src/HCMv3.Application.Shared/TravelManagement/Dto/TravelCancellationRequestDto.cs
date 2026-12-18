using System;
using Abp.Application.Services.Dto;
using HCMv3.Workflow;

namespace HCMv3.TravelManagement.Dto;

/// <summary>
/// Read/list DTO for <see cref="TravelCancellationRequest"/>. The trip's own fields are shown read-only, as
/// on the legacy form (RequestEmployee, Applicant, TravelType, StartDate, EndDate copied from the request).
/// </summary>
public class TravelCancellationRequestDto : EntityDto<int>
{
    public int TravelId { get; set; }

    public string TravelCode { get; set; }

    public int? EmployeeId { get; set; }

    public string EmployeeCode { get; set; }

    public string EmployeeFullNameEn { get; set; }

    public string ApplicantFullNameEn { get; set; }

    public string TravelTypeNameEn { get; set; }

    public DateTime? StartDate { get; set; }

    public DateTime? EndDate { get; set; }

    public int? TravelCancelReasonId { get; set; }

    public string TravelCancelReasonNameEn { get; set; }

    public string RequestComments { get; set; }

    public RequestStatus? WorkflowStatus { get; set; }

    public int? WorkflowRequestId { get; set; }

    public DateTime CreationTime { get; set; }
}
