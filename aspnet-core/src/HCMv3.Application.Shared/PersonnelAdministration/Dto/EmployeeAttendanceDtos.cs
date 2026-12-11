using System;
using System.ComponentModel.DataAnnotations;
using Abp.Application.Services.Dto;
using Abp.Extensions;
using Abp.Runtime.Validation;

namespace HCMv3.PersonnelAdministration.Dto;

public class EmployeeAttendanceDto : EntityDto<int>
{
    public int EmployeeId { get; set; }
    public string EmployeeCode { get; set; }
    public string EmployeeFullNameEn { get; set; }
    public int AttendanceTypeId { get; set; }
    public string AttendanceTypeName { get; set; }
    public AttendanceUnit AttendanceUnit { get; set; }
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public DateTime StartTime { get; set; }
    public DateTime EndTime { get; set; }
    public double AttendanceHours { get; set; }
    public double TotalAttendDays { get; set; }
    public string Comments { get; set; }
}

public class CreateOrEditEmployeeAttendanceDto
{
    public int? Id { get; set; }

    [Range(1, int.MaxValue)]
    public int EmployeeId { get; set; }

    [Range(1, int.MaxValue)]
    public int AttendanceTypeId { get; set; }

    public AttendanceUnit AttendanceUnit { get; set; }

    [Required]
    public DateTime StartDate { get; set; }

    [Required]
    public DateTime EndDate { get; set; }

    public DateTime StartTime { get; set; }

    public DateTime EndTime { get; set; }

    public double AttendanceHours { get; set; }

    /// <summary>
    /// Entered by the user for the Day unit and kept as typed (legacy lines 368-371). For Period and Hours it is
    /// ignored on save and recalculated by the server (legacy <c>EmployeeAttendance.UpdateAttendanceQuota</c>,
    /// lines 348-381).
    /// </summary>
    public double TotalAttendDays { get; set; }

    [StringLength(4000)]
    public string Comments { get; set; }

    /// <summary>
    /// Record this as final instead of sending it for approval.
    ///
    /// <para>
    /// Offered only to a user holding <c>RecordWithoutApproval</c>, and only on a type whose catalog row
    /// permits a bypass. The server checks both and refuses otherwise, so this being true is a request
    /// rather than a decision.
    /// </para>
    /// </summary>
    public bool RecordDirectly { get; set; }
}

public class GetEmployeeAttendanceForEditOutput
{
    public CreateOrEditEmployeeAttendanceDto EmployeeAttendance { get; set; }

    /// <summary>The employee's code, so the dialog can show whose record this is without a second call.</summary>
    public string EmployeeCode { get; set; }

    public string EmployeeFullNameEn { get; set; }
}

/// <summary>Input for the employee dropdown of the Personnel Administration "Attendance" list.</summary>
public class GetEmployeeAttendanceEmployeesInput
{
    /// <summary>Optional text matched against the employee's code and English and Arabic names.</summary>
    public string Filter { get; set; }
}

/// <summary>
/// What the server would store for the attendance being typed: the legacy per-unit rules and the Total Attend
/// Days calculation, run without saving, so the form shows the result as it is entered.
/// </summary>
public class EmployeeAttendanceCalculationDto
{
    public DateTime StartDate { get; set; }

    public DateTime EndDate { get; set; }

    public double AttendanceHours { get; set; }

    public double TotalAttendDays { get; set; }

    /// <summary>Why it could not be worked out (no duty on the date, a weekly off, ...); null when it was.</summary>
    public string Error { get; set; }
}

public class GetAllEmployeeAttendancesInput : PagedAndSortedResultRequestDto, IShouldNormalize
{
    public int? EmployeeId { get; set; }

    /// <summary>Optional text matched against the employee's code and names, the attendance type and comments.</summary>
    public string Filter { get; set; }

    public void Normalize()
    {
        if (Sorting.IsNullOrWhiteSpace())
        {
            Sorting = "StartDate DESC";
        }
    }
}
