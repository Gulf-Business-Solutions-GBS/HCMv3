using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using HCMv3.GeneralMasterInfo;

namespace HCMv3.AccommodationManagement.Dto;

/// <summary>
/// Create/Update input DTO for <see cref="Building"/>. <c>Id == null</c> means create; otherwise update.
/// </summary>
public class CreateOrEditBuildingDto
{
    public int? Id { get; set; }

    [StringLength(SimpleLookupConsts.MaxCodeLength)]
    public string Code { get; set; }

    [Required]
    [StringLength(SimpleLookupConsts.MaxNameLength)]
    public string NameEn { get; set; }

    [StringLength(SimpleLookupConsts.MaxNameLength)]
    public string NameAr { get; set; }

    public int? LocationId { get; set; }

    public string Comments { get; set; }

    /// <summary>
    /// The contracts of this building, saved with it (legacy aggregated <c>Contract</c> collection).
    /// <c>null</c> leaves the stored contracts untouched. A list replaces them: rows without an Id are added,
    /// rows with an Id are updated, and stored rows missing from the list are deleted.
    /// </summary>
    public List<CreateOrEditBuildingContractDto> Contracts { get; set; }
}
