using System.Threading.Tasks;
using Abp.Application.Services;
using Abp.Application.Services.Dto;
using HCMv3.GeneralMasterInfo.Dto;
using HCMv3.PersonnelAdministration.Dto;

namespace HCMv3.PersonnelAdministration;

public interface IEmployeeNonPayrollTransAppService : IApplicationService
{
    Task<PagedResultDto<EmployeeNonPayrollTransDto>> GetAll(GetAllEmployeeNonPayrollTransInput input);

    Task<GetEmployeeNonPayrollTransForEditOutput> GetEmployeeNonPayrollTransForEdit(EntityDto input);

    Task CreateOrEdit(CreateOrEditEmployeeNonPayrollTransDto input);

    Task Delete(EntityDto input);

    Task<ListResultDto<NonPayrollWageTypeDto>> GetNonPayrollWageTypes();

    /// <summary>What a new transaction starts with, and whether the user may lock and unlock.</summary>
    Task<EmployeeNonPayrollTransDefaultsDto> GetDefaults();

    /// <summary>The legacy Lock and Unlock actions: sets Is Locked on every given transaction.</summary>
    Task SetLocked(SetEmployeeNonPayrollTransLockedInput input);

    /// <summary>Employees for the dropdown of the Non Payroll Transaction list.</summary>
    Task<ListResultDto<SimpleLookupDto>> GetEmployeesForLookup(GetEmployeeNonPayrollTransEmployeesInput input);
}
