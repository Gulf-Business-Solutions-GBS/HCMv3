using System.Threading.Tasks;
using Abp.Application.Services;
using Abp.Application.Services.Dto;
using HCMv3.GeneralMasterInfo.Dto;
using HCMv3.PersonnelAdministration.Dto;

namespace HCMv3.PersonnelAdministration;

public interface IEmployeeExtdWorkLocationsAppService : IApplicationService
{
    Task<PagedResultDto<EmployeeExtdWorkLocationDto>> GetAll(GetAllEmployeeExtdWorkLocationsInput input);

    Task<GetEmployeeExtdWorkLocationForEditOutput> GetEmployeeExtdWorkLocationForEdit(EntityDto input);

    Task CreateOrEdit(CreateOrEditEmployeeExtdWorkLocationDto input);

    Task Delete(EntityDto input);

    /// <summary>The employees the dialog's Employee lookup offers: every employee, as legacy.</summary>
    Task<ListResultDto<SimpleLookupDto>> GetEmployeesForLookup(GetEmployeeExtdWorkLocationEmployeesInput input);

    /// <summary>The work locations the dialog offers: every work location, as legacy.</summary>
    Task<ListResultDto<SimpleLookupDto>> GetWorkLocationsForLookup();
}
