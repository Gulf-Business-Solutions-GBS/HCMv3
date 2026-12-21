namespace HCMv3.Workflow.Dto;

/// <summary>
/// A request type a workflow group detail line can be written for, with what the form needs to know about
/// it: whether it has sub types, what to call them, and whether it has a custom sub type.
/// </summary>
public class WorkflowGroupRequestTypeDto
{
    /// <summary>The value stored in <c>WorkflowGroupDetail.RequestTypeName</c>.</summary>
    public string Code { get; set; }

    public string NameEn { get; set; }

    public string NameAr { get; set; }

    /// <summary>The table the sub types come from; empty when the type has none.</summary>
    public string SubTypeSource { get; set; }

    /// <summary>Localization key of the Request SubType caption for this type ("LeaveType", "DocumentType" ...).</summary>
    public string SubTypeCaptionKey { get; set; }

    /// <summary>The table the custom sub types come from; empty when the type has none, and the field is hidden.</summary>
    public string CustomSubTypeSource { get; set; }
}
