using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace HCMv3.AccommodationManagement.Dto;

/// <summary>
/// Create/Update input DTO for <see cref="EmployeeAccommodation"/>. <c>Id == null</c> means create;
/// otherwise update.
/// </summary>
public class CreateOrEditEmployeeAccommodationDto
{
    public int? Id { get; set; }

    [Required]
    public int EmployeeId { get; set; }

    [Required]
    public DateTime StartDate { get; set; }

    [Required]
    public DateTime EndDate { get; set; }

    [Required]
    public int AccommodationTypeId { get; set; }

    public double DeductionAmount { get; set; }

    public int? LocationId { get; set; }

    public int? BuildingId { get; set; }

    public int? FloorId { get; set; }

    public int? FlatId { get; set; }

    public int? RoomId { get; set; }

    public int? BedId { get; set; }

    public string Comments { get; set; }

    /// <summary>
    /// The services of this accommodation, saved with it (legacy aggregated <c>Services</c> collection).
    /// <c>null</c> leaves the stored services untouched. A list replaces them: rows without an Id are added,
    /// rows with an Id are updated, and stored rows missing from the list are deleted.
    /// </summary>
    public List<CreateOrEditAccommodationServicesDto> Services { get; set; }
}
