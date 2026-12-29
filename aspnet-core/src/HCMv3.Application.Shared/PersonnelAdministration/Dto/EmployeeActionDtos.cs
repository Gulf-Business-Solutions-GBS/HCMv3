using System;
using System.ComponentModel.DataAnnotations;
using Abp.Application.Services.Dto;
using Abp.Extensions;
using Abp.Runtime.Validation;

namespace HCMv3.PersonnelAdministration.Dto;

public class EmployeeActionDto : EntityDto<int>
{
    public int EmployeeId { get; set; }
    public string EmployeeCode { get; set; }
    public string EmployeeFullNameEn { get; set; }
    public int PersonalActionId { get; set; }
    public string PersonalActionName { get; set; }
    public int ActionReasonId { get; set; }
    public string ActionReasonName { get; set; }
    public DateTime StartDate { get; set; }
    public string RecommendedBy { get; set; }
    public string Comments { get; set; }
}

public class CreateOrEditEmployeeActionDto
{
    public int? Id { get; set; }

    [Required]
    public int EmployeeId { get; set; }

    [Required]
    public int PersonalActionId { get; set; }

    [Required]
    public int ActionReasonId { get; set; }

    [Required]
    public DateTime StartDate { get; set; }

    [StringLength(256)]
    public string RecommendedBy { get; set; }

    [StringLength(1000)]
    public string Comments { get; set; }
}

public class GetEmployeeActionForEditOutput
{
    public CreateOrEditEmployeeActionDto EmployeeAction { get; set; }
}

public class GetAllEmployeeActionsInput : PagedAndSortedResultRequestDto, IShouldNormalize
{
    public int? EmployeeId { get; set; }

    public void Normalize()
    {
        if (Sorting.IsNullOrWhiteSpace())
        {
            Sorting = "StartDate DESC";
        }
    }
}

/// <summary>What saving an action hands back, so the dialog can go on to the action's data.</summary>
public class SaveEmployeeActionOutput
{
    public int Id { get; set; }

    /// <summary>
    /// True when the action was sent for approval rather than recorded. Its data (org assignment, basic pay and
    /// so on) can only be entered once it is approved.
    /// </summary>
    public bool IsPendingApproval { get; set; }
}

/// <summary>
/// The legacy "Action Data" group of an Employee Action: which of the seven records its personal action asks
/// for, and the record of each kind already entered from this action (null when there is none yet).
/// </summary>
public class EmployeeActionDataDto
{
    public int EmployeeActionId { get; set; }
    public int EmployeeId { get; set; }
    public DateTime StartDate { get; set; }

    public bool ReqOrgAssignment { get; set; }
    public bool ReqBasicPay { get; set; }
    public bool ReqContract { get; set; }
    public bool ReqManager { get; set; }
    public bool ReqOnHold { get; set; }
    public bool ReqSeparation { get; set; }
    public bool ReqFnFPayment { get; set; }

    public int? OrgAssignmentId { get; set; }
    public int? BasicPayId { get; set; }
    public int? ContractId { get; set; }
    public int? ManagerId { get; set; }
    public int? OnHoldId { get; set; }
    public int? SeparationId { get; set; }
    public int? FnFPaymentId { get; set; }
}
