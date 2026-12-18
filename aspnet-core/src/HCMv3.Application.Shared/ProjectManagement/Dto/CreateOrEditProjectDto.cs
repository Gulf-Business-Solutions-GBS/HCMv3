using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace HCMv3.ProjectManagement.Dto;

/// <summary>
/// Create/Update input DTO for <see cref="Project"/>. <c>Id == null</c> means create; otherwise update.
/// </summary>
public class CreateOrEditProjectDto
{
    public int? Id { get; set; }

    [StringLength(GeneralMasterInfo.SimpleLookupConsts.MaxCodeLength)]
    public string Code { get; set; }

    [Required]
    [StringLength(GeneralMasterInfo.SimpleLookupConsts.MaxNameLength)]
    public string NameEn { get; set; }

    [Required]
    [StringLength(GeneralMasterInfo.SimpleLookupConsts.MaxNameLength)]
    public string NameAr { get; set; }

    [Required]
    public int ProjectTypeId { get; set; }

    [Required]
    public DateTime StartDate { get; set; }

    [Required]
    public DateTime EndDate { get; set; }

    [StringLength(500)]
    public string Comments { get; set; }

    /// <summary>
    /// The project's wage types (legacy aggregated <c>Project.ProjectWageType</c> grid), saved with the
    /// project. <c>null</c> leaves the saved wage types unchanged; a list replaces them.
    /// </summary>
    public List<int> WageTypeIds { get; set; }
}
