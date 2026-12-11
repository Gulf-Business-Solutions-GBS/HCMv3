using System;
using System.ComponentModel.DataAnnotations;
using Abp.Application.Services.Dto;
using Abp.Extensions;
using Abp.Runtime.Validation;

namespace HCMv3.PersonnelAdministration.Dto;

public class EmployeeHealthReimburseDto : EntityDto<int>
{
    public int EmployeeId { get; set; }
    public string EmployeeCode { get; set; }
    public string EmployeeFullNameEn { get; set; }
    public DateTime PaymentDate { get; set; }
    public double Amount { get; set; }
    public string Comments { get; set; }
}

public class CreateOrEditEmployeeHealthReimburseDto
{
    public int? Id { get; set; }

    [Range(1, int.MaxValue)]
    public int EmployeeId { get; set; }

    [Required]
    public DateTime PaymentDate { get; set; }

    public double Amount { get; set; }

    [StringLength(500)]
    public string Comments { get; set; }
}

public class GetEmployeeHealthReimburseForEditOutput
{
    public CreateOrEditEmployeeHealthReimburseDto EmployeeHealthReimburse { get; set; }

    /// <summary>The employee's code, so the dialog can show whose claim this is without a second call.</summary>
    public string EmployeeCode { get; set; }

    public string EmployeeFullNameEn { get; set; }
}

/// <summary>Input for the employee dropdown of the Benefits Management "Health Reimburse" list.</summary>
public class GetEmployeeHealthReimburseEmployeesInput
{
    /// <summary>Optional text matched against the employee's code and English and Arabic names.</summary>
    public string Filter { get; set; }
}

/// <summary>Which employee, payment date and (when editing) claim to work the health reimburse figures out for.</summary>
public class GetEmployeeHealthReimburseBalanceInput
{
    [Range(1, int.MaxValue)]
    public int EmployeeId { get; set; }

    public DateTime PaymentDate { get; set; }

    /// <summary>The claim being edited, left out of Used and Pending so it does not compete with itself.</summary>
    public int? ExcludeClaimId { get; set; }
}

/// <summary>
/// The legacy HR screen's health reimburse calculation (EmployeeHealthReimburse.CheckQuotaBalance), shown on the
/// form instead of only inside a refusal.
/// </summary>
public class EmployeeHealthReimburseBalanceDto
{
    /// <summary>False when nothing can be claimed: <see cref="FromSalaryProfile"/> says why.</summary>
    public bool HasEntitlement { get; set; }

    /// <summary>True: worked out from the salary profile (sub-group tiers). False: from benefit exceptions only.</summary>
    public bool FromSalaryProfile { get; set; }

    public string EmployeeSubGroupNameEn { get; set; }

    public string EmployeeSubGroupNameAr { get; set; }

    /// <summary>Deduction start date; null when there is no window (exception-only, no employee exception).</summary>
    public DateTime? PeriodFrom { get; set; }

    /// <summary>Deduction end date; null when there is no window.</summary>
    public DateTime? PeriodTo { get; set; }

    /// <summary>Health reimburse amount: the eligible amount (salary profile) or the total exception amount.</summary>
    public double HealthReimburseAmount { get; set; }

    public double EmployeeExceptionAmount { get; set; }

    public double DependantExceptionAmount { get; set; }

    public double CarriedForward { get; set; }

    /// <summary>The sub-group's Max Health Reimburse Amount; zero means no cap.</summary>
    public double MaxHealthReimburseAmount { get; set; }

    /// <summary>Health reimburse amount plus carried forward, capped.</summary>
    public double Allowance { get; set; }

    public double Used { get; set; }

    /// <summary>Claims awaiting approval in the same window.</summary>
    public double Pending { get; set; }

    /// <summary>Allowance less used.</summary>
    public double Remaining { get; set; }

    /// <summary>Allowance less used and pending: the most this claim may be.</summary>
    public double Claimable { get; set; }
}

public class GetAllEmployeeHealthReimbursesInput : PagedAndSortedResultRequestDto, IShouldNormalize
{
    public int? EmployeeId { get; set; }

    /// <summary>Optional text matched against the employee's code and names and the comments.</summary>
    public string Filter { get; set; }

    public void Normalize()
    {
        if (Sorting.IsNullOrWhiteSpace())
        {
            Sorting = "PaymentDate DESC";
        }
    }
}
