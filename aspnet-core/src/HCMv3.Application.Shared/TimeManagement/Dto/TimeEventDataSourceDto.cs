using Abp.Application.Services.Dto;

namespace HCMv3.TimeManagement.Dto;

/// <summary>
/// Read/list DTO for <see cref="TimeEventDataSource"/>.
/// </summary>
public class TimeEventDataSourceDto : EntityDto<int>
{
    public string Code { get; set; }

    public string NameEn { get; set; }

    public string NameAr { get; set; }

    public bool IsActive { get; set; }

    public TimeAttendanceSourceType SourceType { get; set; }

    public int? TimeAttAPIId { get; set; }

    /// <summary>Token URL of the linked Time Attendance API, which is what legacy shows in this lookup.</summary>
    public string TimeAttAPITokenUrl { get; set; }
}
