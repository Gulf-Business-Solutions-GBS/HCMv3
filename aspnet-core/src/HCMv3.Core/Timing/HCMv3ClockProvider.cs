using System;
using Abp.Timing;

namespace HCMv3.Timing;

/// <summary>
/// The application's <see cref="IClockProvider"/>: ABP's <see cref="ClockProviders.Unspecified"/> behaviour
/// (no time-zone conversion anywhere) plus ONE rule, applied to every date that enters the server through
/// JSON or model binding: a date in year 1 is an empty date and is stored as exactly
/// <see cref="DateTime.MinValue"/> (01/01/0001 00:00:00).
///
/// <para><b>Why.</b> Browsers send dates with the user's zone offset. For modern dates the browser and the
/// server agree on the offset (+03:00 for Kuwait) and nothing moves. For year 1 the browser uses the historical
/// local-mean-time offset (+03:11:52 for Kuwait) while the server still removes +03:00, so an "empty" date
/// arrives as 31/12/0000 23:48 and is stored as 01/01/0001 23:48. Every engine decides "is this date set" by
/// comparing against the exact minimum, so a shifted empty date counts as a REAL date: a shifted
/// <c>DoNoAccountAfter</c>, for one, made the payroll engine skip every period of an employee while reporting
/// success (employee 1001, December 2026). Normalising here fixes it for every DTO at once, with no change to
/// any screen or DTO.</para>
///
/// <para>Hooked in with one line in <c>HCMv3CoreModule.PreInitialize</c>, so the ASP.NET Zero template stays
/// untouched otherwise.</para>
/// </summary>
public class HCMv3ClockProvider : IClockProvider
{
    public DateTime Now => DateTime.Now;

    public DateTimeKind Kind => DateTimeKind.Unspecified;

    public bool SupportsMultipleTimezone => false;

    public DateTime Normalize(DateTime dateTime)
    {
        return IsEmptyDate(dateTime) ? DateTime.MinValue : dateTime;
    }

    /// <summary>A date anywhere in year 1 is an empty date, whatever time-of-day the zone shift gave it.</summary>
    public static bool IsEmptyDate(DateTime dateTime)
    {
        return dateTime.Year == 1;
    }
}
