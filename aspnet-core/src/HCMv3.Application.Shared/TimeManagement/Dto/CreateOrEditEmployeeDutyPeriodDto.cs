using System;
using System.ComponentModel.DataAnnotations;

namespace HCMv3.TimeManagement.Dto;

/// <summary>
/// Create/Update input DTO for <see cref="EmployeeDutyPeriod"/>. <c>Id == null</c> means create;
/// otherwise update. <c>EndDate</c> is server-computed by the EndDate auto-chaining logic, so it is not
/// part of this input (matches <c>CreateOrEditEmployeeOrgAssignmentDto</c> convention).
/// </summary>
public class CreateOrEditEmployeeDutyPeriodDto
{
    public int? Id { get; set; }

    [Required]
    public int EmployeeId { get; set; }

    [Required]
    public int DutyPeriodId { get; set; }

    [Required]
    public DateTime StartDate { get; set; }

    /// <summary>
    /// Legacy <c>StartPoint</c>: the day position (1-based) in the duty period week rotation that falls on
    /// <see cref="StartDate"/>. Only used when roster duty is enabled; 0 means no rotation.
    /// </summary>
    [Range(0, int.MaxValue)]
    public int StartPoint { get; set; }
}
