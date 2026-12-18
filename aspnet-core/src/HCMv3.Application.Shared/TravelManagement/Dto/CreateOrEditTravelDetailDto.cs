using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace HCMv3.TravelManagement.Dto;

/// <summary>
/// Create/Update input DTO for <see cref="TravelDetail"/>. <c>Id == null</c> means create; otherwise update.
/// <see cref="TravelDetail.TotalAmount"/> is intentionally NOT settable here -- see that entity's remarks.
/// </summary>
public class CreateOrEditTravelDetailDto
{
    public int? Id { get; set; }

    [Required]
    public int TravelId { get; set; }

    [Required]
    public int DepartureId { get; set; }

    [Required]
    public int ArrivalId { get; set; }

    [Required]
    public DateTime DepartureDate { get; set; }

    public DateTime DepartureTime { get; set; }

    [Required]
    public DateTime ArrivalDate { get; set; }

    public DateTime ArrivalTime { get; set; }

    public int? HotelId { get; set; }

    public int? TravelAirlineId { get; set; }

    public bool NightStay { get; set; }

    public int TotalNights { get; set; }

    /// <summary>Legacy "Per Diem Pay (%)": 0-100, default 100. See <c>TravelDetail.PerDiemPayPercentage</c>.</summary>
    [Range(0, 100)]
    public double PerDiemPayPercentage { get; set; } = 100;

    /// <summary>Does this leg need a visa arranged? See <c>TravelDetail.IsVisaRequired</c>.</summary>
    public bool IsVisaRequired { get; set; }

    [StringLength(500)]
    public string VisaComments { get; set; }

    public bool IsHotelRequired { get; set; }

    [StringLength(500)]
    public string HotelComments { get; set; }

    public bool AnyOtherExpense { get; set; }

    [StringLength(500)]
    public string OtherComments { get; set; }

    [StringLength(500)]
    public string Comments { get; set; }

    /// <summary>Read-only, for display: legacy <c>TravelDetail.PerDiemRate</c>. Ignored when posted.</summary>
    public double PerDiemRate { get; set; }

    /// <summary>Read-only, for display: legacy <c>TravelDetail.PerDiemAmount</c>. Ignored when posted.</summary>
    public double PerDiemAmount { get; set; }

    /// <summary>Read-only, for display: the leg's stored total of its cost lines. Ignored when posted.</summary>
    public double TotalAmount { get; set; }

    /// <summary>
    /// The cost lines, only when this leg arrives as part of a whole trip via
    /// <c>CreateOrEditTravelDto.TravelDetails</c>. On update of the trip the list is the leg's complete set of
    /// cost lines: a line with an Id is updated, one without is added, and a stored line that is missing is
    /// deleted. Null leaves the leg's cost lines as they are. Ignored by <c>ITravelDetailsAppService</c>.
    /// </summary>
    public List<CreateOrEditTravelDetailCostDto> TravelDetailCosts { get; set; }
}
