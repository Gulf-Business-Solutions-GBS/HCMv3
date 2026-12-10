namespace HCMv3.TimeManagement.Dto;

/// <summary>
/// What the Duty Period and Employee Duty Period screens need to know about the tenant's time settings:
/// legacy switched both screens on <c>ManageTimeSettings.EnableRosterDuty</c> (weekly duties versus the
/// rotating week grid, and whether Start Point is shown).
/// </summary>
public class DutyPeriodSettingsDto
{
    public bool EnableRosterDuty { get; set; }
}
