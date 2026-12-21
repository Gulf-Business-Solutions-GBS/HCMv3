using Abp.Application.Services.Dto;

namespace HCMv3.Workflow.Dto;

public class WorkflowGroupDetailDto : EntityDto<int>
{
    public int WorkflowGroupId { get; set; }

    public int RequestMasterId { get; set; }

    public string RequestMasterNameEn { get; set; }

    public string RequestTypeName { get; set; }

    /// <summary>The request type's display names from the transaction type catalog; the code when it has no entry.</summary>
    public string RequestTypeNameEn { get; set; }

    public string RequestTypeNameAr { get; set; }

    public int? RequestSubTypeId { get; set; }

    /// <summary>Name of the sub type (the leave type, the document type ...), so the grid shows it instead of an id.</summary>
    public string RequestSubTypeName { get; set; }

    public int? CustomSubTypeId { get; set; }

    public string CustomSubTypeName { get; set; }

    /// <summary>The action this line applies to (amendment, cancellation, return); empty means every action.</summary>
    public WorkflowRequestAction? RequestAction { get; set; }
}
