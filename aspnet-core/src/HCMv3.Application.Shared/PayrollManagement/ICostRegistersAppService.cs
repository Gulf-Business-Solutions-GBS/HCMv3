using System.Threading.Tasks;
using Abp.Application.Services;
using Abp.Application.Services.Dto;
using HCMv3.GeneralMasterInfo.Dto;
using HCMv3.PayrollManagement.Dto;

namespace HCMv3.PayrollManagement;

public interface ICostRegistersAppService : IApplicationService
{
    Task<PagedResultDto<CostRegisterDto>> GetAll(GetAllCostRegistersInput input);

    Task<CostRegisterDto> GetCostRegister(EntityDto input);

    Task<GetCostRegisterForEditOutput> GetCostRegisterForEdit(EntityDto input);

    Task CreateOrEdit(CreateOrEditCostRegisterDto input);

    Task Delete(EntityDto input);

    Task<ListResultDto<SimpleLookupDto>> GetEmployeesForLookup(GetCostRegisterEmployeesInput input);
}
