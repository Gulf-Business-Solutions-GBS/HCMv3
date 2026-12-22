using System.ComponentModel.DataAnnotations;

namespace HCMv3.TimeManagement.Dto;

/// <summary>
/// Create/Update input DTO for <see cref="TimeEventDataSource"/>. <c>Id == null</c> means create.
/// </summary>
public class CreateOrEditTimeEventDataSourceDto
{
    public int? Id { get; set; }

    [Required]
    [StringLength(TimeEventDataSourceConsts.MaxCodeLength)]
    public string Code { get; set; }

    [Required]
    [StringLength(TimeEventDataSourceConsts.MaxNameEnLength)]
    public string NameEn { get; set; }

    /// <summary>Optional. Filled from <see cref="NameEn"/> when left blank (legacy parity).</summary>
    [StringLength(TimeEventDataSourceConsts.MaxNameArLength)]
    public string NameAr { get; set; }

    public bool IsActive { get; set; }

    public TimeAttendanceSourceType SourceType { get; set; }

    public int? TimeAttAPIId { get; set; }
}
