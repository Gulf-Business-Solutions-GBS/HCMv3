using System.Threading.Tasks;
using Abp.Application.Services;
using Abp.Application.Services.Dto;
using HCMv3.PersonnelAdministration.Dto;

namespace HCMv3.PersonnelAdministration;

public interface IEmployeeActionsAppService : IApplicationService
{
    Task<PagedResultDto<EmployeeActionDto>> GetAll(GetAllEmployeeActionsInput input);

    Task<GetEmployeeActionForEditOutput> GetEmployeeActionForEdit(EntityDto input);

    /// <summary>The records this action asks for and the ones already entered from it.</summary>
    Task<EmployeeActionDataDto> GetEmployeeActionData(EntityDto input);

    Task<SaveEmployeeActionOutput> CreateOrEdit(CreateOrEditEmployeeActionDto input);

    Task Delete(EntityDto input);
}
