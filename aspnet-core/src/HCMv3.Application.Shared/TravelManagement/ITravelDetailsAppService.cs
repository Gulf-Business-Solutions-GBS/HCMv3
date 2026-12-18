using System.Threading.Tasks;
using Abp.Application.Services;
using Abp.Application.Services.Dto;
using HCMv3.TravelManagement.Dto;

namespace HCMv3.TravelManagement;

public interface ITravelDetailsAppService : IApplicationService
{
    Task<PagedResultDto<TravelDetailDto>> GetAll(GetAllTravelDetailsInput input);

    Task<GetTravelDetailForEditOutput> GetTravelDetailForEdit(EntityDto input);

    Task CreateOrEdit(CreateOrEditTravelDetailDto input);

    Task Delete(EntityDto input);

    /// <summary>
    /// The per-diem rate and amount of a saved leg (legacy <c>TravelDetail.PerDiemRate</c>/<c>PerDiemAmount</c>):
    /// the rate for the leg's departure/arrival and the group/sub-group of the traveller's org assignment
    /// covering the departure date.
    /// </summary>
    Task<CalculateExpectedPerDiemOutput> CalculateExpectedPerDiemAsync(CalculateExpectedPerDiemInput input);
}
