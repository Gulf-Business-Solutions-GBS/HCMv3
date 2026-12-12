using System.Threading.Tasks;
using Abp.Application.Services;
using Abp.Application.Services.Dto;
using HCMv3.GeneralMasterInfo.Dto;
using HCMv3.PersonnelAdministration.Dto;

namespace HCMv3.PersonnelAdministration;

public interface IEmployeeRelationshipsAppService : IApplicationService
{
    Task<PagedResultDto<EmployeeRelationshipDto>> GetAll(GetAllEmployeeRelationshipsInput input);

    Task<GetEmployeeRelationshipForEditOutput> GetEmployeeRelationshipForEdit(EntityDto input);

    Task CreateOrEdit(CreateOrEditEmployeeRelationshipDto input);

    Task Delete(EntityDto input);

    /// <summary>The employees the dialog's Employee and Related Employee lookups offer: every employee, as legacy.</summary>
    Task<ListResultDto<SimpleLookupDto>> GetEmployeesForLookup(GetEmployeeRelationshipEmployeesInput input);

    /// <summary>Every relationship type, for users who may not open the Relationship Types master itself.</summary>
    Task<ListResultDto<SimpleLookupDto>> GetRelationshipTypesForLookup();
}
