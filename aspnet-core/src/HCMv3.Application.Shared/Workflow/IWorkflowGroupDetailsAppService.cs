using System.Threading.Tasks;
using Abp.Application.Services;
using Abp.Application.Services.Dto;
using HCMv3.Workflow.Dto;

namespace HCMv3.Workflow;

public interface IWorkflowGroupDetailsAppService : IApplicationService
{
    Task<PagedResultDto<WorkflowGroupDetailDto>> GetAll(GetAllWorkflowGroupDetailsInput input);

    Task<GetWorkflowGroupDetailForEditOutput> GetWorkflowGroupDetailForEdit(EntityDto input);

    Task CreateOrEdit(CreateOrEditWorkflowGroupDetailDto input);

    Task Delete(EntityDto input);

    /// <summary>The request types a line can be written for.</summary>
    Task<System.Collections.Generic.List<WorkflowGroupRequestTypeDto>> GetRequestTypes();

    /// <summary>The sub types of a request type (leave types for leave ...); empty when it has none.</summary>
    Task<System.Collections.Generic.List<WorkflowSubTypeOptionDto>> GetRequestSubTypeOptions(string requestTypeName);

    /// <summary>The custom sub types of a request type; empty when it has none.</summary>
    Task<System.Collections.Generic.List<WorkflowSubTypeOptionDto>> GetCustomSubTypeOptions(string requestTypeName);
}
