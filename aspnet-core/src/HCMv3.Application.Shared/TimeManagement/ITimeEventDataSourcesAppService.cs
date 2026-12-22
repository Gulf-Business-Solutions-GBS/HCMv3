using System.Collections.Generic;
using System.Threading.Tasks;
using Abp.Application.Services;
using Abp.Application.Services.Dto;
using HCMv3.TimeManagement.Dto;

namespace HCMv3.TimeManagement;

public interface ITimeEventDataSourcesAppService : IApplicationService
{
    Task<PagedResultDto<TimeEventDataSourceDto>> GetAll(GetAllTimeEventDataSourcesInput input);

    Task<GetTimeEventDataSourceForEditOutput> GetTimeEventDataSourceForEdit(EntityDto input);

    Task CreateOrEdit(CreateOrEditTimeEventDataSourceDto input);

    Task Delete(EntityDto input);

    Task<List<TimeAttAPILookupDto>> GetTimeAttAPIsForLookup();
}
