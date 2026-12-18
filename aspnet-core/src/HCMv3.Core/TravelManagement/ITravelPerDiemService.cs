using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Abp.Domain.Services;

namespace HCMv3.TravelManagement;

/// <summary>
/// The per-diem side of a travel leg, ported from legacy XAF
/// <c>HCM10.Module.BusinessObjects.TravelManagement.TravelDetail</c>: the non-persistent <c>PerDiemRate</c> and
/// <c>PerDiemAmount</c> getters (lines 107-143) and <c>SavePerDiemAmount()</c> (lines 280-320), which adds a
/// "PerDiem Expense" cost line to a NEW leg.
/// </summary>
public interface ITravelPerDiemService : IDomainService
{
    /// <summary>
    /// Legacy <c>TravelDetail.PerDiemRate</c>: the employee's org assignment covering
    /// <paramref name="departureDate"/> that has both a group and a sub-group, then the
    /// <see cref="TravelPerDiem"/> amount for departure/arrival and that group/sub-group. 0 when there is no
    /// employee (an applicant's trip), no such assignment, or no rate row.
    /// </summary>
    Task<double> GetRateAsync(int? employeeId, int departureId, int arrivalId, DateTime departureDate);

    /// <summary>The id of the "PerDiem Expense" expense type, created when the tenant does not have it yet.</summary>
    Task<int> GetOrCreatePerDiemExpenseTypeIdAsync(int tenantId);

    /// <summary>The id of the "PerDiem Expense" expense type, or null when the tenant does not have it.</summary>
    Task<int?> FindPerDiemExpenseTypeIdAsync();

    /// <summary>
    /// Legacy <c>SavePerDiemAmount()</c> for a new leg: when none of the leg's cost lines is a "PerDiem
    /// Expense" line, returns one with <c>Amount = Round(TotalNights * rate, 3)</c> (0 for an applicant's
    /// trip). Returns null when the leg already carries such a line. The line is NOT attached or inserted.
    /// </summary>
    Task<TravelDetailCost> BuildPerDiemCostLineAsync(int? employeeId, TravelDetail leg, int tenantId);

    /// <summary>
    /// <see cref="BuildPerDiemCostLineAsync"/> for every leg of an unsaved graph, adding the line to the leg's
    /// <see cref="TravelDetail.TravelDetailCosts"/>.
    /// </summary>
    Task AddPerDiemCostLinesAsync(int? employeeId, IEnumerable<TravelDetail> newLegs, int tenantId);
}
