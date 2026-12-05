using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace HCMv3.PersonnelAdministration.Services;

/// <summary>
/// Resolves the disciplinary escalation ladder (ported from legacy <c>DisciplinaryRequest</c>'s
/// <c>CurrentDeductionCount</c> / <c>DisciplinaryDeductionType</c> computed properties).
///
/// <para>
/// The penalty is never stored on the record. Legacy LHRMS had no column for it -- its
/// <c>ViolationDeductionType</c> was a non-persistent property worked out each time the record was shown --
/// and HCMv3 follows that. Every screen, report and approval summary that shows a penalty asks this service,
/// so they cannot disagree with one another.
/// </para>
/// </summary>
public interface IDisciplinaryEscalationService
{
    /// <summary>
    /// Counts the employee's prior offences of this type inside the type's repeat window and reads the
    /// resulting penalty off the type's detail tiers.
    ///
    /// <para>
    /// The count deliberately runs with the <c>ApprovedOnly</c> filter DISABLED, so a record that is still
    /// awaiting approval counts towards the ladder. That is the conservative direction and the correct one:
    /// two offences raised in the same week must escalate even if the first has not been signed off yet,
    /// otherwise the ladder could be defeated simply by raising both before either is approved. Records that
    /// were REJECTED are excluded -- an accusation somebody refused is not an offence.
    /// </para>
    /// </summary>
    /// <param name="employeeId">The employee the record is about.</param>
    /// <param name="disciplinaryTypeId">The offence type whose ladder is being read.</param>
    /// <param name="disciplinaryDate">The date of the offence being assessed. The window ends here.</param>
    /// <param name="excludeDisciplinaryId">
    /// The record being assessed, so it does not count itself. <c>null</c> when previewing a record that
    /// does not exist yet.
    /// </param>
    Task<DisciplinaryEscalation> ResolveAsync(
        int employeeId,
        int disciplinaryTypeId,
        DateTime disciplinaryDate,
        int? excludeDisciplinaryId = null);

    /// <summary>
    /// The penalty of each given violation, worked out in a fixed number of queries however many there are,
    /// so a list page or a report can show the column without asking once per row. Same rules as
    /// <see cref="ResolveAsync"/>: the same window, the same exclusion of refused records, the same tiers.
    /// </summary>
    /// <returns>Keyed by <see cref="DisciplinaryPenaltyQuery.Id"/>; every requested id is present.</returns>
    Task<IReadOnlyDictionary<int, DisciplinaryPenalty>> ResolvePenaltiesAsync(IReadOnlyCollection<DisciplinaryPenaltyQuery> violations);
}
