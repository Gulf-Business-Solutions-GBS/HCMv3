using System.Threading.Tasks;
using Abp.Application.Services;
using Abp.Application.Services.Dto;
using HCMv3.TravelManagement.Dto;

namespace HCMv3.TravelManagement;

public interface ITravelCancellationRequestsAppService : IApplicationService
{
    Task<PagedResultDto<TravelCancellationRequestDto>> GetAll(GetAllTravelCancellationRequestsInput input);

    Task<GetTravelCancellationRequestForEditOutput> GetTravelCancellationRequestForEdit(EntityDto input);

    Task CreateOrEdit(CreateOrEditTravelCancellationRequestDto input);

    Task Delete(EntityDto input);

    /// <summary>Approved trips that have no cancellation request yet (legacy lookup on the cancellation form).</summary>
    Task<ListResultDto<TravelForCancellationLookupDto>> GetTravelsForLookup();
}
