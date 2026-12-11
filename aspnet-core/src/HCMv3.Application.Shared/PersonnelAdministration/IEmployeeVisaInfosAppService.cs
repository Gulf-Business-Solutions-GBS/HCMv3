using System.Threading.Tasks;
using Abp.Application.Services;
using Abp.Application.Services.Dto;
using HCMv3.GeneralMasterInfo.Dto;
using HCMv3.PersonnelAdministration.Dto;

namespace HCMv3.PersonnelAdministration;

public interface IEmployeeVisaInfosAppService : IApplicationService
{
    Task<PagedResultDto<EmployeeVisaInfoDto>> GetAll(GetAllEmployeeVisaInfosInput input);

    Task<GetEmployeeVisaInfoForEditOutput> GetEmployeeVisaInfoForEdit(EntityDto input);

    Task CreateOrEdit(CreateOrEditEmployeeVisaInfoDto input);

    Task Delete(EntityDto input);

    /// <summary>The employees the dialog's Employee lookup offers: every employee, as legacy.</summary>
    Task<ListResultDto<SimpleLookupDto>> GetEmployeesForLookup(GetEmployeeVisaInfoEmployeesInput input);
}
