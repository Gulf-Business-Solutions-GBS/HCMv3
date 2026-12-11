using System.Threading.Tasks;
using Abp.Application.Services;
using Abp.Application.Services.Dto;
using HCMv3.GeneralMasterInfo.Dto;
using HCMv3.PersonnelAdministration.Dto;

namespace HCMv3.PersonnelAdministration;

public interface IEmployeeRejoinsAppService : IApplicationService
{
    Task<PagedResultDto<EmployeeRejoinDto>> GetAll(GetAllEmployeeRejoinsInput input);

    Task<GetEmployeeRejoinForEditOutput> GetEmployeeRejoinForEdit(EntityDto input);

    Task CreateOrEdit(CreateOrEditEmployeeRejoinDto input);

    Task Delete(EntityDto input);

    /// <summary>Legacy <c>AllowedEmployeeList</c>: employees with a Full &amp; Final payment.</summary>
    Task<ListResultDto<SimpleLookupDto>> GetEmployeesForLookup(GetEmployeeRejoinEmployeesInput input);

    /// <summary>The balances a rejoin of the employee (<c>input.Id</c>) would carry forward or zero.</summary>
    Task<EmployeeRejoinBalancesDto> GetRejoinBalances(EntityDto input);
}
