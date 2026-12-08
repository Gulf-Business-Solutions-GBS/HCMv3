namespace HCMv3.PayrollManagement;

/// <summary>
/// Which Grade (EmployeeSubGroup) tab a wage-type dropdown is filling. Each one lists a different subset of
/// wage types, matching the legacy XAF <c>DataSourceProperty</c> lookups. <see cref="None"/> means no filter.
/// </summary>
public enum WageTypeLookupPurpose
{
    None = 0,
    SubGroupPayment = 1,
    SubGroupAssetAllowance = 2,
    SubGroupCommission = 3,
    SubGroupWageType = 4
}
