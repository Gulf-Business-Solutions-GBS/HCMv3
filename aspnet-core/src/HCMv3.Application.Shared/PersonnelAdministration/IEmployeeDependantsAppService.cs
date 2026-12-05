using System.Threading.Tasks;
using Abp.Application.Services;
using Abp.Application.Services.Dto;
using HCMv3.GeneralMasterInfo.Dto;
using HCMv3.PersonnelAdministration.Dto;

namespace HCMv3.PersonnelAdministration;

public interface IEmployeeDependantsAppService : IApplicationService
{
    Task<PagedResultDto<EmployeeDependantDto>> GetAll(GetAllEmployeeDependantsInput input);

    Task<GetEmployeeDependantForEditOutput> GetEmployeeDependantForEdit(EntityDto input);

    /// <summary>
    /// Saves the dependant and returns its id, so a dependant just added can go on to have exceptions recorded
    /// under it without closing the dialog.
    /// </summary>
    Task<int> CreateOrEdit(CreateOrEditEmployeeDependantDto input);

    /// <summary>Deletes the dependant together with its exceptions, as legacy did.</summary>
    Task Delete(EntityDto input);

    /// <summary>Employees to pick from when a dependant is added from the all-employees list.</summary>
    Task<ListResultDto<SimpleLookupDto>> GetEmployeesForLookup(GetEmployeeDependantEmployeesInput input);

    /// <summary>
    /// Ticket types a dependant can have. Code "1" is the employee's own ticket and is left out, as in legacy.
    /// </summary>
    Task<ListResultDto<SimpleLookupDto>> GetTicketTypesForLookup();
}
