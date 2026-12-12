using System;
using System.ComponentModel.DataAnnotations;
using Abp.Application.Services.Dto;
using Abp.Extensions;
using Abp.Runtime.Validation;

namespace HCMv3.PersonnelAdministration.Dto;

public class EmployeeBenefitExceptionDto : EntityDto<int>
{
    public int EmployeeId { get; set; }
    public string EmployeeCode { get; set; }
    public string EmployeeFullNameEn { get; set; }
    public ExceptionBenefitType ExceptionBenefitType { get; set; }
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public double Amount { get; set; }
    public string Comments { get; set; }
}

public class CreateOrEditEmployeeBenefitExceptionDto
{
    public int? Id { get; set; }

    [Required]
    public int EmployeeId { get; set; }

    public ExceptionBenefitType ExceptionBenefitType { get; set; }

    [Required]
    public DateTime StartDate { get; set; }

    [Required]
    public DateTime EndDate { get; set; }

    public double Amount { get; set; }

    [StringLength(4000)]
    public string Comments { get; set; }
}

public class GetEmployeeBenefitExceptionForEditOutput
{
    public CreateOrEditEmployeeBenefitExceptionDto EmployeeBenefitException { get; set; }

    /// <summary>The employee the exception belongs to, shown in the dialog.</summary>
    public string EmployeeCode { get; set; }
    public string EmployeeFullNameEn { get; set; }
}

/// <summary>The employees the dialog's Employee lookup offers (legacy: every employee).</summary>
public class GetEmployeeBenefitExceptionEmployeesInput
{
    /// <summary>Optional text matched against the employee's code and English and Arabic names.</summary>
    public string Filter { get; set; }
}

public class GetAllEmployeeBenefitExceptionsInput : PagedAndSortedResultRequestDto, IShouldNormalize
{
    public int? EmployeeId { get; set; }

    /// <summary>Optional text matched against the employee's code and names, and the comments.</summary>
    public string Filter { get; set; }

    public void Normalize()
    {
        if (Sorting.IsNullOrWhiteSpace())
        {
            Sorting = "StartDate DESC";
        }
    }
}
