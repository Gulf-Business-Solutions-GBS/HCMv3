using System.Threading.Tasks;
using Abp.Application.Services;
using Abp.Application.Services.Dto;
using HCMv3.GeneralMasterInfo.Dto;
using HCMv3.PersonnelAdministration.Dto;

namespace HCMv3.PersonnelAdministration;

public interface IEmployeeSeparationsAppService : IApplicationService
{
    Task<PagedResultDto<EmployeeSeparationDto>> GetAll(GetAllEmployeeSeparationsInput input);

    Task<GetEmployeeSeparationForEditOutput> GetEmployeeSeparationForEdit(EntityDto input);

    Task CreateOrEdit(CreateOrEditEmployeeSeparationDto input);

    Task Delete(EntityDto input);

    Task<ListResultDto<SimpleLookupDto>> GetEmployeesForLookup(GetEmployeeSeparationEmployeesInput input);

    Task<int> GetNoticePeriodDays(GetEmployeeSeparationNoticePeriodInput input);
}
