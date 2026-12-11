using System.Threading.Tasks;
using Abp.Application.Services;
using Abp.Application.Services.Dto;
using HCMv3.GeneralMasterInfo.Dto;
using HCMv3.PersonnelAdministration.Dto;

namespace HCMv3.PersonnelAdministration;

public interface IEmployeeFnFPaymentsAppService : IApplicationService
{
    Task<PagedResultDto<EmployeeFnFPaymentDto>> GetAll(GetAllEmployeeFnFPaymentsInput input);

    Task<GetEmployeeFnFPaymentForEditOutput> GetEmployeeFnFPaymentForEdit(EntityDto input);

    Task CreateOrEdit(CreateOrEditEmployeeFnFPaymentDto input);

    Task Delete(EntityDto input);

    /// <summary>
    /// The balances and suggested indemnity for the EMPLOYEE whose id is <c>input.Id</c> (not an F&amp;F id) --
    /// what the screen shows before an entry is saved.
    /// </summary>
    Task<FullAndFinalBalancesDto> GetFullAndFinalBalances(EntityDto input);

    /// <summary>
    /// Legacy's calculated amounts (expected leave amount, suggested / compensate indemnity amount, total indemnity
    /// pay) for the compensation date and days entered in the dialog.
    /// </summary>
    Task<FullAndFinalAmountsDto> GetFullAndFinalAmounts(GetFullAndFinalAmountsInput input);

    /// <summary>
    /// Legacy <c>EmpEmployee</c>: the employees an F&amp;F may be entered for -- an un-revoked exit, and no F&amp;F on or
    /// after that exit's submission date.
    /// </summary>
    Task<ListResultDto<SimpleLookupDto>> GetEmployeesForLookup(GetEmployeeFnFPaymentEmployeesInput input);
}
