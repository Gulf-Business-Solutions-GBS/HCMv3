using System.Threading.Tasks;
using Abp.Application.Services;
using Abp.Application.Services.Dto;
using HCMv3.GeneralMasterInfo.Dto;
using HCMv3.PersonnelAdministration.Dto;

namespace HCMv3.PersonnelAdministration;

public interface IEmployeeEducationsAppService : IApplicationService
{
    Task<PagedResultDto<EmployeeEducationDto>> GetAll(GetAllEmployeeEducationsInput input);

    Task<GetEmployeeEducationForEditOutput> GetEmployeeEducationForEdit(EntityDto input);

    Task CreateOrEdit(CreateOrEditEmployeeEducationDto input);

    Task Delete(EntityDto input);

    /// <summary>Employees to choose from when a record is added from the all-employees Education Details list.</summary>
    Task<ListResultDto<SimpleLookupDto>> GetEmployeesForLookup(GetEmployeeEducationEmployeesInput input);
}
