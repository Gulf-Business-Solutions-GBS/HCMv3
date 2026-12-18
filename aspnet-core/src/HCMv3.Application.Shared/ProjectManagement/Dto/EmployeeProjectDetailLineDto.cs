using System;
using System.ComponentModel.DataAnnotations;

namespace HCMv3.ProjectManagement.Dto;

/// <summary>
/// One Project Detail row edited inside the Employee Project screen (legacy aggregated
/// <c>EmployeeProject.ProjectDetail</c> grid). <c>Id == null</c> means a new row. <see cref="ProjectNameEn"/>,
/// <see cref="CalendarDays"/> and <see cref="WorkDays"/> are read-only: filled on read, ignored on save.
/// </summary>
public class EmployeeProjectDetailLineDto
{
    public int? Id { get; set; }

    [Required]
    public int ProjectId { get; set; }

    public string ProjectCode { get; set; }

    public string ProjectNameEn { get; set; }

    [Required]
    public DateTime StartDate { get; set; }

    [Required]
    public DateTime EndDate { get; set; }

    public double Percentage { get; set; }

    /// <summary>Legacy <c>CalendarDays</c>: EndDate - StartDate + 1. Calculated.</summary>
    public double CalendarDays { get; set; }

    /// <summary>Legacy <c>WorkDays</c> from the time register. Calculated.</summary>
    public double WorkDays { get; set; }
}
