namespace HCMv3.PayrollManagement.Dto;

/// <summary>
/// Input for the wage-type dropdown of a Grade tab: <see cref="Purpose"/> picks the legacy lookup filter.
/// </summary>
public class GetWageTypeLookupInput
{
    public WageTypeLookupPurpose Purpose { get; set; }
}
