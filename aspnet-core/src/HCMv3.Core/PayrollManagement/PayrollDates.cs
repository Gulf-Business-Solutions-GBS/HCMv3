using System;
using HCMv3.Timing;

namespace HCMv3.PayrollManagement;

/// <summary>
/// The one definition of an UNSET payroll date, for the engines' "is this date set" checks.
///
/// <para>Legacy compared against <c>new DateTime(1, 1, 1)</c> exactly. An empty date that has passed through a
/// browser can come back a few minutes or hours off midnight on 01/01/0001 (see <see cref="HCMv3ClockProvider"/>),
/// and an exact comparison then takes it for a real date -- which made the payroll engine silently skip every
/// period of an employee. Any date in year 1 is unset here, so stored data from before the clock provider was
/// added is read correctly too.</para>
/// </summary>
public static class PayrollDates
{
    public static bool IsUnset(DateTime value)
    {
        return HCMv3ClockProvider.IsEmptyDate(value);
    }

    public static bool IsSet(DateTime value)
    {
        return !IsUnset(value);
    }
}
