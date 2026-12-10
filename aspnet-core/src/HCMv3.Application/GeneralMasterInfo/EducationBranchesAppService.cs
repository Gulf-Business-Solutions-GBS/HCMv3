using System.Threading.Tasks;
using Abp.Application.Services.Dto;
using Abp.Authorization;
using Abp.Domain.Repositories;
using Abp.UI;
using HCMv3.Authorization;
using HCMv3.PayrollManagement;
using HCMv3.PersonnelAdministration;

namespace HCMv3.GeneralMasterInfo;

[AbpAuthorize(AppPermissions.Pages_GeneralMasterInfo_EducationBranches)]
public class EducationBranchesAppService : SimpleLookupAppServiceBase<EducationBranch>, IEducationBranchesAppService
{
    private readonly IRepository<EmployeeEducation> _employeeEducationRepository;
    private readonly IRepository<SocialSecurityEducationAllowance> _educationAllowanceRepository;
    private readonly IRepository<SocialSecurityMaritalAllowance> _maritalAllowanceRepository;

    public EducationBranchesAppService(
        IRepository<EducationBranch> repository,
        IRepository<EmployeeEducation> employeeEducationRepository,
        IRepository<SocialSecurityEducationAllowance> educationAllowanceRepository,
        IRepository<SocialSecurityMaritalAllowance> maritalAllowanceRepository) : base(repository)
    {
        _employeeEducationRepository = employeeEducationRepository;
        _educationAllowanceRepository = educationAllowanceRepository;
        _maritalAllowanceRepository = maritalAllowanceRepository;
    }

    protected override string CreatePermissionName => AppPermissions.Pages_GeneralMasterInfo_EducationBranches_Create;
    protected override string EditPermissionName => AppPermissions.Pages_GeneralMasterInfo_EducationBranches_Edit;
    protected override string DeletePermissionName => AppPermissions.Pages_GeneralMasterInfo_EducationBranches_Delete;

    /// <summary>Legacy <c>MyBaseObject.GetValidationMessage</c>: a branch still in use cannot be deleted.</summary>
    public override async Task Delete(EntityDto input)
    {
        if (await _employeeEducationRepository.CountAsync(e => e.EducationBranchId == input.Id) > 0)
        {
            throw new UserFriendlyException(L("CannotDeleteRecordLinkedWith", L("EducationBranch"), L("EmployeeEducations")));
        }

        if (await _educationAllowanceRepository.CountAsync(e => e.EducationBranchId == input.Id) > 0)
        {
            throw new UserFriendlyException(L("CannotDeleteRecordLinkedWith", L("EducationBranch"), L("SocialSecurityEducationAllowances")));
        }

        if (await _maritalAllowanceRepository.CountAsync(e => e.EducationBranchId == input.Id) > 0)
        {
            throw new UserFriendlyException(L("CannotDeleteRecordLinkedWith", L("EducationBranch"), L("SocialSecurityMaritalAllowances")));
        }

        await base.Delete(input);
    }
}
