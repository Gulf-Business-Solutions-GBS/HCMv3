using System.Collections.Generic;
using System.Linq;

namespace HCMv3.TimeManagement;

/// <summary>
/// Legacy <c>DutyPeriod.CheckWeek</c>: with roster duty enabled, the week rows of a duty period must be
/// numbered 1..N with no gap, because <c>RosterService</c> walks the rotation by week number. Kept as a
/// pure helper so the header save, the week-row save and the week-row delete all apply the same rule.
/// </summary>
public static class DutyPeriodWeekRules
{
    /// <summary>
    /// Returns the first week number (highest first, as legacy reports it) that breaks the 1..N sequence,
    /// or <c>null</c> when the weeks are contiguous. <paramref name="totalWeeks"/> is the row count.
    /// </summary>
    public static int? FindInvalidWeek(IEnumerable<int> weeks, out int totalWeeks)
    {
        var ordered = weeks.OrderByDescending(w => w).ToList();
        totalWeeks = ordered.Count;

        var expected = totalWeeks;
        foreach (var week in ordered)
        {
            if (week != expected)
            {
                return week;
            }

            expected--;
        }

        return null;
    }
}
