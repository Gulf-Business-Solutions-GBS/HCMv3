using System;
using System.Threading.Tasks;
using Abp.Domain.Services;

namespace HCMv3.TimeManagement.Services;

/// <summary>
/// Saves and removes holiday dates, with everything legacy did when one changed
/// (<c>HolidayPeriod.PerformValidations</c>, <c>OnSaving</c> and <c>OnDeleting</c>): a date is unique within its
/// holiday calendar, and adding, moving or removing one reworks the leave, leave quota, attendance, payroll
/// recalculation dates and probation end dates it touches.
///
/// <para>Every door that changes a holiday date goes through here -- the Holiday Calendar form, and the cascade
/// when a holiday or a whole calendar is deleted -- so the rules cannot be skipped by using another screen.</para>
/// </summary>
public interface IHolidayPeriodManager : IDomainService
{
    /// <summary>Adds a holiday date. <paramref name="period"/> carries the holiday and the date.</summary>
    Task CreateAsync(HolidayPeriod period);

    /// <summary>Moves an existing holiday date to another day and/or another holiday.</summary>
    Task UpdateAsync(HolidayPeriod period, int holidayId, DateTime holidayDate);

    /// <summary>Removes a holiday date.</summary>
    Task DeleteAsync(HolidayPeriod period);
}
