using System.Collections.Generic;
using System.Threading.Tasks;
using Abp.Application.Services;
using Abp.Application.Services.Dto;
using HCMv3.GeneralMasterInfo.Dto;
using HCMv3.PayrollManagement.Dto;

namespace HCMv3.PayrollManagement;

public interface IAbsenceViolationRuleDetailsAppService : IApplicationService
{
    Task<PagedResultDto<AbsenceViolationRuleDetailDto>> GetAll(GetAllAbsenceViolationRuleDetailsInput input);

    Task<GetAbsenceViolationRuleDetailForEditOutput> GetAbsenceViolationRuleDetailForEdit(EntityDto input);

    Task CreateOrEdit(CreateOrEditAbsenceViolationRuleDetailDto input);

    Task Delete(EntityDto input);

    /// <summary>
    /// The choices for a step's Action Type: absence types for <see cref="AbsenceViolationAction.Leave"/>,
    /// disciplinary types for <see cref="AbsenceViolationAction.Violation"/>, none for a notification.
    /// </summary>
    Task<List<SimpleLookupDto>> GetActionTypeOptions(GetActionTypeOptionsInput input);
}
