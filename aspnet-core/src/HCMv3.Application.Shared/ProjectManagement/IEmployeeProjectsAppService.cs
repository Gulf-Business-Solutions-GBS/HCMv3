using System.Threading.Tasks;
using Abp.Application.Services;
using Abp.Application.Services.Dto;
using HCMv3.ProjectManagement.Dto;

namespace HCMv3.ProjectManagement;

public interface IEmployeeProjectsAppService : IApplicationService
{
    Task<PagedResultDto<EmployeeProjectDto>> GetAll(GetAllEmployeeProjectsInput input);

    /// <summary>Header plus its Project Detail rows, each with Calendar Days and Work Days calculated.</summary>
    Task<GetEmployeeProjectForEditOutput> GetEmployeeProjectForEdit(EntityDto input);

    /// <summary>Saves the header and its full set of Project Detail rows together.</summary>
    Task CreateOrEdit(CreateOrEditEmployeeProjectDto input);

    Task Delete(EntityDto input);

    /// <summary>
    /// Calendar Days and Work Days for the date ranges of Project Detail rows being edited (saved or not),
    /// one result per line in the same order.
    /// </summary>
    Task<ListResultDto<CalculateWorkDaysOutput>> CalculateDetailDays(CalculateEmployeeProjectDaysInput input);
}
