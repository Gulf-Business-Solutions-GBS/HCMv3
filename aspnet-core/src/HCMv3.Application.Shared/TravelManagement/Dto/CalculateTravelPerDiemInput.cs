using System;

namespace HCMv3.TravelManagement.Dto;

/// <summary>
/// Input for <c>TravelsAppService.CalculatePerDiem</c>: a leg as it stands on the Travel form, saved or not.
/// Legacy showed <c>PerDiemRate</c>/<c>PerDiemAmount</c> live as Departure, Arrival, DepartureDate and
/// TotalNights changed (<c>ImmediatePostData</c>); this is the same lookup for a leg still being typed.
/// </summary>
public class CalculateTravelPerDiemInput
{
    /// <summary>The traveller. Empty for an applicant's trip, which has no per diem.</summary>
    public int? EmployeeId { get; set; }

    public int DepartureId { get; set; }

    public int ArrivalId { get; set; }

    public DateTime DepartureDate { get; set; }

    public int TotalNights { get; set; }

    public double PerDiemPayPercentage { get; set; } = 100;
}
