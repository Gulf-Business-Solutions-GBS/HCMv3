using System;
using System.ComponentModel.DataAnnotations;
using Abp.Application.Services.Dto;
using Abp.Extensions;
using Abp.Runtime.Validation;

namespace HCMv3.PersonnelAdministration.Dto;

public class EmployeeOnHoldDto : EntityDto<int>
{
    public int EmployeeId { get; set; }
    public string EmployeeCode { get; set; }
    public string EmployeeFullNameEn { get; set; }
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public bool OnHold { get; set; }
    public bool OnHoldBasicPay { get; set; }
    public bool OnHoldLeavePay { get; set; }
    public bool OnHoldIndemnityPay { get; set; }
    public bool OnHoldAirTicketPay { get; set; }
    public bool OnHoldLoanDeduction { get; set; }
    public bool OnHoldAllEarnings { get; set; }
    public bool OnHoldAllDeductions { get; set; }
    public OnHoldStatus BankTransfer { get; set; }
    public string Comments { get; set; }
    public int? EmployeeActionId { get; set; }
}

public class CreateOrEditEmployeeOnHoldDto
{
    public int? Id { get; set; }

    [Range(1, int.MaxValue)]
    public int EmployeeId { get; set; }

    [Required]
    public DateTime StartDate { get; set; }

    [Required]
    public DateTime EndDate { get; set; }

    public bool OnHold { get; set; }

    public bool OnHoldBasicPay { get; set; }

    public bool OnHoldLeavePay { get; set; }

    public bool OnHoldIndemnityPay { get; set; }

    public bool OnHoldAirTicketPay { get; set; }

    public bool OnHoldLoanDeduction { get; set; }

    public bool OnHoldAllEarnings { get; set; }

    public bool OnHoldAllDeductions { get; set; }

    public OnHoldStatus BankTransfer { get; set; }

    [StringLength(500)]
    public string Comments { get; set; }

    public int? EmployeeActionId { get; set; }
}

public class GetEmployeeOnHoldForEditOutput
{
    public CreateOrEditEmployeeOnHoldDto EmployeeOnHold { get; set; }

    /// <summary>The employee's code, so the dialog can show whose record this is without a second call.</summary>
    public string EmployeeCode { get; set; }

    public string EmployeeFullNameEn { get; set; }
}

/// <summary>Input for the employee dropdown of the Personnel Administration "Employee On-Hold" list.</summary>
public class GetEmployeeOnHoldEmployeesInput
{
    /// <summary>Optional text matched against the employee's code and English and Arabic names.</summary>
    public string Filter { get; set; }
}

public class GetAllEmployeeOnHoldsInput : PagedAndSortedResultRequestDto, IShouldNormalize
{
    public int? EmployeeId { get; set; }

    /// <summary>Optional text matched against the employee's code and English and Arabic names.</summary>
    public string Filter { get; set; }

    public void Normalize()
    {
        if (Sorting.IsNullOrWhiteSpace())
        {
            Sorting = "StartDate DESC";
        }
    }
}
