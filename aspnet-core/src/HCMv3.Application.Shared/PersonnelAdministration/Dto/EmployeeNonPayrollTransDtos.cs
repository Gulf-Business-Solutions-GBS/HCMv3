using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using Abp.Application.Services.Dto;
using Abp.Extensions;
using Abp.Runtime.Validation;

namespace HCMv3.PersonnelAdministration.Dto;

public class EmployeeNonPayrollTransDto : EntityDto<int>
{
    public int EmployeeId { get; set; }
    public string EmployeeCode { get; set; }
    public string EmployeeFullNameEn { get; set; }
    public int WageTypeId { get; set; }
    public string WageTypeNameEn { get; set; }
    public double Amount { get; set; }
    public int? CurrencyId { get; set; }
    public string CurrencyNameEn { get; set; }
    public DateTime PaymentDate { get; set; }
    public bool IsLocked { get; set; }
    public string Comments { get; set; }
    public bool NotificationSent { get; set; }
    public string PayableBy { get; set; }
    public string PaymentMethod { get; set; }
}

public class CreateOrEditEmployeeNonPayrollTransDto
{
    public int? Id { get; set; }

    [Range(1, int.MaxValue)]
    public int EmployeeId { get; set; }

    [Range(1, int.MaxValue)]
    public int WageTypeId { get; set; }

    public double Amount { get; set; }

    /// <summary>Required, as legacy refused a save without one ("Currency Cannot be blank.").</summary>
    [Required]
    public int? CurrencyId { get; set; }

    [Required]
    public DateTime PaymentDate { get; set; }

    /// <summary>
    /// Shown read-only. A save never changes it: legacy disabled the field and set it only through the Lock and
    /// Unlock actions (<c>SetLocked</c>).
    /// </summary>
    public bool IsLocked { get; set; }

    [StringLength(500)]
    public string Comments { get; set; }

    /// <summary>Not shown and never changed by a save (legacy kept it off the form).</summary>
    public bool NotificationSent { get; set; }

    [StringLength(256)]
    public string PayableBy { get; set; }

    [StringLength(256)]
    public string PaymentMethod { get; set; }
}

public class GetEmployeeNonPayrollTransForEditOutput
{
    public CreateOrEditEmployeeNonPayrollTransDto EmployeeNonPayrollTrans { get; set; }

    /// <summary>The employee's code, so the dialog can show whose record this is without a second call.</summary>
    public string EmployeeCode { get; set; }

    public string EmployeeFullNameEn { get; set; }
}

/// <summary>What a new non-payroll transaction starts with (legacy <c>AfterConstruction</c>), and what the user may do.</summary>
public class EmployeeNonPayrollTransDefaultsDto
{
    /// <summary>The default currency (KWD), or null when the tenant has none.</summary>
    public int? CurrencyId { get; set; }

    /// <summary>Today.</summary>
    public DateTime PaymentDate { get; set; }

    /// <summary>
    /// Whether the signed-in user may lock and unlock transactions: legacy showed the Lock and Unlock actions only
    /// to a user holding a role whose Row Level Security data has Show Unlocked ticked.
    /// </summary>
    public bool CanLockUnlock { get; set; }
}

/// <summary>Input of the Lock and Unlock actions of the Non Payroll Transaction list.</summary>
public class SetEmployeeNonPayrollTransLockedInput
{
    [Required]
    public List<int> Ids { get; set; }

    public bool IsLocked { get; set; }
}

/// <summary>Input for the employee dropdown of the Non Payroll Transaction list.</summary>
public class GetEmployeeNonPayrollTransEmployeesInput
{
    /// <summary>Optional text matched against the employee's code and English and Arabic names.</summary>
    public string Filter { get; set; }
}

public class GetAllEmployeeNonPayrollTransInput : PagedAndSortedResultRequestDto, IShouldNormalize
{
    public int? EmployeeId { get; set; }

    /// <summary>Optional text matched against the employee's code and names, the wage type and the comments.</summary>
    public string Filter { get; set; }

    public void Normalize()
    {
        if (Sorting.IsNullOrWhiteSpace())
        {
            Sorting = "PaymentDate DESC";
        }
    }
}

/// <summary>A wage type a non-payroll transaction may use (legacy <c>NonPayrollWageType</c>).</summary>
public class NonPayrollWageTypeDto : EntityDto
{
    public string Code { get; set; }

    public string NameEn { get; set; }

    public string NameAr { get; set; }
}
