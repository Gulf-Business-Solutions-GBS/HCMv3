using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace HCMv3.TrainingManagement.Dto;

/// <summary>
/// Create/Update input DTO for <see cref="TrainingSchedule"/>. <c>Id == null</c> means create; otherwise
/// update.
/// </summary>
public class CreateOrEditTrainingScheduleDto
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
    public int TrainingCourseId { get; set; }

    [Required]
    public DateTime StartDate { get; set; }

    [Required]
    public DateTime EndDate { get; set; }

    /// <summary>Legacy default: Hours.</summary>
    public TrainingDurationUnit Unit { get; set; } = TrainingDurationUnit.Hours;

    public double Number { get; set; }

    /// <summary>
    /// The full set of attendance rows (legacy aggregated <c>TrainingSchedule.TrainingAttendance</c> grid,
    /// saved with the schedule). Rows already saved but missing from this list are deleted on save.
    /// </summary>
    public List<TrainingScheduleAttendanceLineDto> TrainingAttendances { get; set; } = new();
}
