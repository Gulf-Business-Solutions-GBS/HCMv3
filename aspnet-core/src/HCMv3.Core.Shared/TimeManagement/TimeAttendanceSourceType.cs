namespace HCMv3.TimeManagement;

/// <summary>
/// How a <c>TimeEventDataSource</c> delivers its punches (ported from legacy XAF
/// <c>HCM10.Module.BusinessObjects.TimeManagement.TimeAttendanceSourceType</c>).
/// </summary>
public enum TimeAttendanceSourceType
{
    Database = 0,
    BioTimeAPI = 1
}
