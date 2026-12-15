namespace HCMv3.PayrollManagement;

/// <summary>
/// What the "Copy WageAccount Assignment" action copies (legacy <c>EmployeeWageAccountCopy.CopyType</c>).
/// </summary>
public enum EmployeeWageAccountCopyType
{
    /// <summary>One employee's open rows to another employee, from a new effective date.</summary>
    Employee = 0,

    /// <summary>Every employee's open rows of one wage type to another wage type (and its arrear wage type).</summary>
    WageType = 1
}
