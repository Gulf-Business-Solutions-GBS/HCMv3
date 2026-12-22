using System.Threading.Tasks;
using Abp.Application.Services;
using Abp.Application.Services.Dto;
using HCMv3.GeneralMasterInfo.Dto;
using HCMv3.PersonnelAdministration.Dto;

namespace HCMv3.PersonnelAdministration;

public interface IEmployeeDocumentsAppService : IApplicationService
{
    Task<PagedResultDto<EmployeeDocumentDto>> GetAll(GetAllEmployeeDocumentsInput input);

    Task<GetEmployeeDocumentForEditOutput> GetEmployeeDocumentForEdit(EntityDto input);

    /// <summary>Returns the document's id, so files chosen before the first save can be attached to it.</summary>
    Task<int> CreateOrEdit(CreateOrEditEmployeeDocumentDto input);

    Task Delete(EntityDto input);

    Task<ListResultDto<SimpleLookupDto>> GetEmployeesForLookup(GetEmployeeDocumentEmployeesInput input);
}
