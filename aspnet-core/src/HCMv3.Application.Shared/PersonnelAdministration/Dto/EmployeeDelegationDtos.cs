using System;
using System.ComponentModel.DataAnnotations;
using Abp.Application.Services.Dto;
using Abp.Extensions;
using Abp.Runtime.Validation;

namespace HCMv3.PersonnelAdministration.Dto;

public class EmployeeDelegationDto : EntityDto<int>
{
    public int EmployeeId { get; set; }
    public string EmployeeCode { get; set; }
    public string EmployeeFullNameEn { get; set; }
    public int DelegateToId { get; set; }
    public string DelegateToCode { get; set; }
    public string DelegateToFullNameEn { get; set; }
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public string Comments { get; set; }
}

public class CreateOrEditEmployeeDelegationDto
{
    public int? Id { get; set; }

    [Required]
    public int EmployeeId { get; set; }

    [Required]
    public int DelegateToId { get; set; }

    [Required]
    public DateTime StartDate { get; set; }

    [Required]
    public DateTime EndDate { get; set; }

    [StringLength(1000)]
    public string Comments { get; set; }
}

public class GetEmployeeDelegationForEditOutput
{
    public CreateOrEditEmployeeDelegationDto EmployeeDelegation { get; set; }

    /// <summary>The employee being covered and the covering colleague, shown in the dialog.</summary>
    public string EmployeeCode { get; set; }
    public string EmployeeFullNameEn { get; set; }
    public string DelegateToCode { get; set; }
    public string DelegateToFullNameEn { get; set; }
}

/// <summary>The employees the dialog's Employee and Delegate To lookups offer (legacy: every employee).</summary>
public class GetEmployeeDelegationEmployeesInput
{
    /// <summary>Optional text matched against the employee's code and English and Arabic names.</summary>
    public string Filter { get; set; }
}

public class GetAllEmployeeDelegationsInput : PagedAndSortedResultRequestDto, IShouldNormalize
{
    public int? EmployeeId { get; set; }

    /// <summary>Optional text matched against the codes and names of the employee and the delegate, and the comments.</summary>
    public string Filter { get; set; }

    public void Normalize()
    {
        if (Sorting.IsNullOrWhiteSpace())
        {
            Sorting = "StartDate DESC";
        }
    }
}
