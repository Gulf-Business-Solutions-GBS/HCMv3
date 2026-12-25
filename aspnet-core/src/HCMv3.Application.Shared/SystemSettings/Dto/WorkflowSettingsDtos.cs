using Abp.Application.Services.Dto;

namespace HCMv3.SystemSettings.Dto;

public class WorkflowSettingsListDto : EntityDto
{
    public bool EnableWorkflowGroup { get; set; }

    public bool EnableOrgUnitTypeInWorkflow { get; set; }

    public bool HideLeavePayDetailsInWorkflow { get; set; }

    public int EnableTravelCostOnWorkflowstep { get; set; }

    public int OvertimeRequestModificationStep { get; set; }

    public bool DynamicWorkflowSteps { get; set; }

    public bool SendBackToCreator { get; set; }

    public int? DelegateEmployeeListByOrganizationUnitTypeId { get; set; }

    public bool SkipIfSameApprover { get; set; }

    public int SkipPunchNoOfTimesPerMonth { get; set; }

    public int SkipPunchAllowBackDatedDays { get; set; }
}

public class WorkflowSettingsEditDto : EntityDto
{
    public bool EnableWorkflowGroup { get; set; }

    public bool EnableOrgUnitTypeInWorkflow { get; set; }

    public bool HideLeavePayDetailsInWorkflow { get; set; }

    public int EnableTravelCostOnWorkflowstep { get; set; }

    public int OvertimeRequestModificationStep { get; set; }

    public bool DynamicWorkflowSteps { get; set; }

    public bool SendBackToCreator { get; set; }

    public int? DelegateEmployeeListByOrganizationUnitTypeId { get; set; }

    public bool SkipIfSameApprover { get; set; }

    /// <summary>Legacy <c>SK_NoOfTimesPerMonth</c>; 0 means no limit.</summary>
    public int SkipPunchNoOfTimesPerMonth { get; set; }

    /// <summary>Legacy <c>SK_AllowBackDatedDays</c>; 0 means a back dated request is not allowed.</summary>
    public int SkipPunchAllowBackDatedDays { get; set; }
}
