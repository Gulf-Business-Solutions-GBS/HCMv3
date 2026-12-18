using System.Threading.Tasks;
using Abp.Application.Services;
using Abp.Application.Services.Dto;
using HCMv3.TravelManagement.Dto;

namespace HCMv3.TravelManagement;

public interface ITravelTypesAppService : IApplicationService
{
    Task<PagedResultDto<TravelTypeDto>> GetAll(GetAllTravelTypesInput input);

    Task<GetTravelTypeForEditOutput> GetTravelTypeForEdit(EntityDto input);

    Task CreateOrEdit(CreateOrEditTravelTypeDto input);

    Task Delete(EntityDto input);

    /// <summary>
    /// The wage types a travel type may be linked to (legacy <c>TravelType.TravelTypeWageType</c>), plus the
    /// one the travel type being edited already has.
    /// </summary>
    Task<ListResultDto<TravelTypeWageTypeLookupDto>> GetWageTypesForLookup(NullableIdDto input);
}
