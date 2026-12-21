using System.ComponentModel.DataAnnotations;

namespace HCMv3.Workflow.Dto;

/// <summary>Legacy <c>WorkflowGroupCopy</c>: the group to copy and the names of the new one.</summary>
public class CopyWorkflowGroupInput
{
    [Range(1, int.MaxValue)]
    public int WorkflowGroupId { get; set; }

    [Required]
    [StringLength(GeneralMasterInfo.SimpleLookupConsts.MaxNameLength)]
    public string NameEn { get; set; }

    /// <summary>Left empty it takes the English name, as on the group itself.</summary>
    [StringLength(GeneralMasterInfo.SimpleLookupConsts.MaxNameLength)]
    public string NameAr { get; set; }
}
