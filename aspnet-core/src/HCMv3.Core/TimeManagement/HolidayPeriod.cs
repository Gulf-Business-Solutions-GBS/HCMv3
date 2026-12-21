using System;
using Abp.Domain.Entities;
using Abp.Domain.Entities.Auditing;

namespace HCMv3.TimeManagement;

/// <summary>
/// Holiday Period (dated occurrence of a <see cref="Holiday"/>) — ported from legacy XAF
/// <c>HCM10.Module.BusinessObjects.TimeManagement.HolidayPeriod</c>.
///
/// The legacy <c>PerformValidations</c>/<c>OnSaving</c>/<c>OnDeleting</c> rules (a date is unique within its
/// holiday calendar; adding, moving or removing one reworks leave, leave quota, attendance, payroll
/// recalculation dates and probation end dates) live in <c>Services.HolidayPeriodManager</c>, which every
/// change to a holiday date must go through.
/// </summary>
public class HolidayPeriod : FullAuditedEntity, IMustHaveTenant
{
    public int TenantId { get; set; }

    public virtual int HolidayId { get; set; }

    public virtual Holiday Holiday { get; set; }

    public virtual DateTime HolidayDate { get; set; }
}
