using HCMv3.SystemSettings;
using HCMv3.SystemSettings.Services;
using NSubstitute;

namespace HCMv3.Tests.TimeManagement;

/// <summary>
/// A settings accessor that answers only the question the duty-period services ask: is roster duty enabled.
/// </summary>
public static class RosterDutySettings
{
    public static ISysSettingsAccessor With(bool enableRosterDuty)
    {
        var accessor = Substitute.For<ISysSettingsAccessor>();
        accessor.GetTimeSettingsAsync().Returns(new ManageTimeSettings { EnableRosterDuty = enableRosterDuty });
        return accessor;
    }
}
