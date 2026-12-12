using System;
using System.ComponentModel.DataAnnotations;
using Abp.Domain.Entities;
using Abp.Domain.Entities.Auditing;

namespace HCMv3.PersonnelAdministration;

/// <summary>
/// Employee prior-employment work experience record (ported from legacy XAF
/// <c>HCM10.Module.BusinessObjects.PersonnelAdministration.EmployeeWorkExperience</c>). Note:
/// <see cref="Position"/> here is free text (job title at the previous employer), NOT a FK to the
/// (unported, Wave B/ManpowerPlanning) Position entity.
/// </summary>
public class EmployeeWorkExperience : FullAuditedEntity, IMustHaveTenant
{
    public int TenantId { get; set; }

    public virtual int EmployeeId { get; set; }

    public virtual Employee Employee { get; set; }

    public virtual DateTime StartDate { get; set; }

    public virtual DateTime EndDate { get; set; }

    [Required]
    [StringLength(256)]
    public virtual string Company { get; set; }

    [StringLength(256)]
    public virtual string Position { get; set; }

    [StringLength(256)]
    public virtual string Location { get; set; }

    [StringLength(1000)]
    public virtual string ReasonForLeaving { get; set; }

    /// <summary>
    /// Time spent in the job, in whole years and months (legacy ESS <c>EmployeesRepository.CalculateExperience</c>,
    /// its "Total Experience"). Counted between the two dates as they stand: the end date itself is not added as a
    /// worked day, and an open-ended record (31/12/9999) is counted to that date, both as legacy. Legacy failed on
    /// an end date in January falling on an earlier day of the month than the start date; that case is counted here
    /// like any other month.
    /// </summary>
    public static (int Years, int Months) CalculateTotalExperience(DateTime startDate, DateTime endDate)
    {
        var months = (endDate.Year - startDate.Year) * 12 + endDate.Month - startDate.Month;
        if (endDate.Day < startDate.Day)
        {
            months--;
        }

        return months < 0 ? (0, 0) : (months / 12, months % 12);
    }
}
