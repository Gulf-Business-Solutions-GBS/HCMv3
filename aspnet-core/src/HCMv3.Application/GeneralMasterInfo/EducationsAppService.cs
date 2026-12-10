using System.Threading.Tasks;
using Abp.Application.Services.Dto;
using Abp.Authorization;
using Abp.Domain.Repositories;
using Abp.UI;
using HCMv3.Authorization;
using HCMv3.PayrollManagement;
using HCMv3.PersonnelAdministration;

namespace HCMv3.GeneralMasterInfo;

[AbpAuthorize(AppPermissions.Pages_GeneralMasterInfo_Educations)]
public class EducationsAppService : SimpleLookupAppServiceBase<Education>, IEducationsAppService
{
    private readonly IRepository<EmployeeEducation> _employeeEducationRepository;
    private readonly IRepository<SocialSecurityEducationAllowance> _educationAllowanceRepository;

    public EducationsAppService(
        IRepository<Education> repository,
        IRepository<EmployeeEducation> employeeEducationRepository,
        IRepository<SocialSecurityEducationAllowance> educationAllowanceRepository) : base(repository)
    {
        _employeeEducationRepository = employeeEducationRepository;
        _educationAllowanceRepository = educationAllowanceRepository;
    }

    protected override string CreatePermissionName => AppPermissions.Pages_GeneralMasterInfo_Educations_Create;
    protected override string EditPermissionName => AppPermissions.Pages_GeneralMasterInfo_Educations_Edit;
    protected override string DeletePermissionName => AppPermissions.Pages_GeneralMasterInfo_Educations_Delete;

    /// <summary>Legacy <c>MyBaseObject.GetValidationMessage</c>: an education still in use cannot be deleted.</summary>
    public override async Task Delete(EntityDto input)
    {
        if (await _employeeEducationRepository.CountAsync(e => e.EducationId == input.Id) > 0)
        {
            throw new UserFriendlyException(L("CannotDeleteRecordLinkedWith", L("Education"), L("EmployeeEducations")));
        }

        if (await _educationAllowanceRepository.CountAsync(e => e.EducationId == input.Id) > 0)
        {
            throw new UserFriendlyException(L("CannotDeleteRecordLinkedWith", L("Education"), L("SocialSecurityEducationAllowances")));
        }

        await base.Delete(input);
    }
}
