using System.Threading.Tasks;
using Abp.Application.Services.Dto;
using Abp.Authorization;
using Abp.Domain.Repositories;
using Abp.UI;
using HCMv3.Authorization;
using HCMv3.PersonnelAdministration;

namespace HCMv3.GeneralMasterInfo;

[AbpAuthorize(AppPermissions.Pages_GeneralMasterInfo_Universities)]
public class UniversitiesAppService : SimpleLookupAppServiceBase<University>, IUniversitiesAppService
{
    private readonly IRepository<EmployeeEducation> _employeeEducationRepository;
    private readonly IRepository<Institution> _institutionRepository;

    public UniversitiesAppService(
        IRepository<University> repository,
        IRepository<EmployeeEducation> employeeEducationRepository,
        IRepository<Institution> institutionRepository) : base(repository)
    {
        _employeeEducationRepository = employeeEducationRepository;
        _institutionRepository = institutionRepository;
    }

    protected override string CreatePermissionName => AppPermissions.Pages_GeneralMasterInfo_Universities_Create;
    protected override string EditPermissionName => AppPermissions.Pages_GeneralMasterInfo_Universities_Edit;
    protected override string DeletePermissionName => AppPermissions.Pages_GeneralMasterInfo_Universities_Delete;

    /// <summary>Legacy <c>MyBaseObject.GetValidationMessage</c>: a university still in use cannot be deleted.</summary>
    public override async Task Delete(EntityDto input)
    {
        if (await _employeeEducationRepository.CountAsync(e => e.UniversityId == input.Id) > 0)
        {
            throw new UserFriendlyException(L("CannotDeleteRecordLinkedWith", L("University"), L("EmployeeEducations")));
        }

        if (await _institutionRepository.CountAsync(e => e.UniversityId == input.Id) > 0)
        {
            throw new UserFriendlyException(L("CannotDeleteRecordLinkedWith", L("University"), L("Institutions")));
        }

        await base.Delete(input);
    }
}
