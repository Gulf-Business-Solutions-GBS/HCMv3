namespace HCMv3.TimeManagement;

/// <summary>
/// Field length constants for <c>TimeEventDataSource</c>. Kept in Core.Shared so both the entity and the DTO
/// validation can reference them.
/// </summary>
public static class TimeEventDataSourceConsts
{
    /// <summary>Legacy <c>[Size(20)]</c> on Code.</summary>
    public const int MaxCodeLength = 20;
    public const int MaxNameEnLength = 200;
    public const int MaxNameArLength = 200;
}
