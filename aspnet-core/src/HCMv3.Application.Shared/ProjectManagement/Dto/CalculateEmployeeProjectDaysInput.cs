using System;
using System.Collections.Generic;

namespace HCMv3.ProjectManagement.Dto;

/// <summary>
/// Input for <c>EmployeeProjectsAppService.CalculateDetailDays</c>: the employee and the date ranges of the
/// Project Detail rows being edited (saved or not), so Calendar Days and Work Days show live in the grid.
/// </summary>
public class CalculateEmployeeProjectDaysInput
{
    public int EmployeeId { get; set; }

    public List<EmployeeProjectDayRangeDto> Lines { get; set; } = new();
}

public class EmployeeProjectDayRangeDto
{
    public DateTime? StartDate { get; set; }

    public DateTime? EndDate { get; set; }
}
