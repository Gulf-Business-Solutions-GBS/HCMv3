using System;
using System.ComponentModel.DataAnnotations;

namespace HCMv3.TrainingManagement.Dto;

/// <summary>
/// One attendance row edited inside the Training Schedule screen (legacy aggregated
/// <c>TrainingSchedule.TrainingAttendance</c> grid: Emp Code, Employee, DayDate, Attendance). <c>Id == null</c>
/// means a new row. <see cref="EmployeeCode"/> and <see cref="EmployeeFullNameEn"/> are filled on read and
/// ignored on save.
/// </summary>
public class TrainingScheduleAttendanceLineDto
{
    public int? Id { get; set; }

    [Required]
    public int EmployeeId { get; set; }

    public string EmployeeCode { get; set; }

    public string EmployeeFullNameEn { get; set; }

    [Required]
    public DateTime DayDate { get; set; }

    public TrainingAttendanceStatus Attendance { get; set; }
}
