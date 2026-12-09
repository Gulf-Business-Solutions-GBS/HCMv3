using System.Threading.Tasks;
using Abp.Application.Services;
using Abp.Application.Services.Dto;
using HCMv3.PayrollManagement.Dto;

namespace HCMv3.PayrollManagement;

public interface ISocialSecuritiesAppService : IApplicationService
{
    Task<PagedResultDto<SocialSecurityDto>> GetAll(GetAllSocialSecuritiesInput input);

    Task<GetSocialSecurityForEditOutput> GetSocialSecurityForEdit(EntityDto input);

    /// <summary>Saves the record and returns its id, so the screen can add tab rows under a new record.</summary>
    Task<int> CreateOrEdit(CreateOrEditSocialSecurityDto input);

    Task Delete(EntityDto input);
}
