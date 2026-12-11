using System;
using System.ComponentModel.DataAnnotations;
using Abp.Application.Services.Dto;
using Abp.Extensions;
using Abp.Runtime.Validation;

namespace HCMv3.PersonnelAdministration.Dto;

public class EmployeeRejoinDto : EntityDto<int>
{
    public int EmployeeId { get; set; }
    public string EmployeeCode { get; set; }
    public string EmployeeFullNameEn { get; set; }
    public DateTime RejoinDate { get; set; }
    public string Comments { get; set; }
    public bool CarryForwardLeaveBalance { get; set; }
    public bool CarryForwardTicketBalance { get; set; }
    public bool CarryForwardIndemnityBalance { get; set; }
    public bool CarryForwardLoanBalance { get; set; }
    public bool CreateNewEmployeeCode { get; set; }

    /// <summary>The employee this rejoin created (new-code rejoins only), for the link on the list.</summary>
    public int? NewEmployeeId { get; set; }
    public string NewEmployeeCode { get; set; }
}

public class CreateOrEditEmployeeRejoinDto
{
    public int? Id { get; set; }

    [Required]
    public int EmployeeId { get; set; }

    [Required]
    public DateTime RejoinDate { get; set; }

    [StringLength(2000)]
    public string Comments { get; set; }

    public bool CarryForwardLeaveBalance { get; set; }

    public bool CarryForwardTicketBalance { get; set; }

    public bool CarryForwardIndemnityBalance { get; set; }

    public bool CarryForwardLoanBalance { get; set; }

    /// <summary>
    /// Rejoin as a NEW employee with a new code (legacy CreateNewEmployeeCode) instead of reactivating this one.
    /// </summary>
    public bool CreateNewEmployeeCode { get; set; }
}

public class GetEmployeeRejoinForEditOutput
{
    public CreateOrEditEmployeeRejoinDto EmployeeRejoin { get; set; }

    /// <summary>The rejoining employee, shown read-only in the dialog.</summary>
    public string EmployeeCode { get; set; }
    public string EmployeeFullNameEn { get; set; }

    /// <summary>
    /// The balances as they were before this rejoin set any to zero, so the dialog shows what a re-save zeroes.
    /// </summary>
    public EmployeeRejoinBalancesDto Balances { get; set; }
}

/// <summary>Legacy <c>EmployeeRejoin.AllowedEmployeeList</c>: the employees the Employee lookup offers.</summary>
public class GetEmployeeRejoinEmployeesInput
{
    /// <summary>Optional text matched against the employee's code and English and Arabic names.</summary>
    public string Filter { get; set; }
}

/// <summary>
/// The old employee's balances the rejoin carries forward or sets to zero, as the save reads them. A null balance
/// means the employee has no such quota, so the save does nothing for it.
/// </summary>
public class EmployeeRejoinBalancesDto
{
    public int EmployeeId { get; set; }
    public string EmployeeCode { get; set; }
    public string EmployeeFullNameEn { get; set; }
    public DateTime JoiningDate { get; set; }
    public EmployeeStatus Status { get; set; }
    public double? LeaveBalance { get; set; }
    public double? TicketBalance { get; set; }
    public double? IndemnityBalance { get; set; }
    public int OpenLoanCount { get; set; }
    public double OpenLoanBalance { get; set; }
    public double OpenLoanInstallment { get; set; }
}

public class GetAllEmployeeRejoinsInput : PagedAndSortedResultRequestDto, IShouldNormalize
{
    public int? EmployeeId { get; set; }

    /// <summary>Optional text matched against the employee's code and English and Arabic names.</summary>
    public string Filter { get; set; }

    public void Normalize()
    {
        if (Sorting.IsNullOrWhiteSpace())
        {
            Sorting = "RejoinDate DESC";
        }
    }
}
