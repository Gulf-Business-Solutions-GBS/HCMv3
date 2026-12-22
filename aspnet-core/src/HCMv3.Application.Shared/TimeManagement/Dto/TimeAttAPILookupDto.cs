using Abp.Application.Services.Dto;

namespace HCMv3.TimeManagement.Dto;

/// <summary>
/// One Time Attendance API as offered in the Time Event Data Source form. Legacy shows the token URL there.
/// </summary>
public class TimeAttAPILookupDto : EntityDto<int>
{
    public string TokenUrl { get; set; }
}
