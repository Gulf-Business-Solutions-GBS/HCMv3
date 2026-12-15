using System;
using System.Collections.Generic;
using HCMv3.GeneralMasterInfo.Dto;

namespace HCMv3.PayrollManagement.Dto;

/// <summary>
/// Input of the "Copy WageAccount Assignment" action (legacy <c>EmployeeWageAccountCopy</c> popup). By
/// <see cref="EmployeeWageAccountCopyType.Employee"/>: From Employee, To Employee and To Effective Date. By
/// <see cref="EmployeeWageAccountCopyType.WageType"/>: From Wage Type and To Wage Type.
/// </summary>
public class CopyEmployeeWageAccountsInput
{
    public EmployeeWageAccountCopyType CopyType { get; set; }

    public int? FromEmployeeId { get; set; }

    public int? ToEmployeeId { get; set; }

    public DateTime? ToEffectiveDate { get; set; }

    public int? FromWageTypeId { get; set; }

    public int? ToWageTypeId { get; set; }
}

/// <summary>Result of the copy: how many rows were added (rows already there are skipped, as legacy does).</summary>
public class CopyEmployeeWageAccountsOutput
{
    public int CreatedCount { get; set; }
}

/// <summary>Search text for the employee lookup of the WageAccount Assignment screen.</summary>
public class GetEmployeeWageAccountEmployeesInput
{
    public string Filter { get; set; }
}

/// <summary>
/// The wage types the copy popup offers (legacy <c>EmployeeWageAccountCopy</c> data sources). From: wage types that
/// have a wage account row and are not arrear wage types. To: wage types that are not arrear wage types, not time
/// types and are included in FI posting.
/// </summary>
public class GetEmployeeWageAccountCopyLookupsOutput
{
    public List<SimpleLookupDto> FromWageTypes { get; set; } = new();

    public List<SimpleLookupDto> ToWageTypes { get; set; } = new();
}
