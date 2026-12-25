using System.Collections.Generic;
using System.Linq;
using System.Linq.Dynamic.Core;
using System.Threading.Tasks;
using Abp.Application.Services.Dto;
using Abp.Authorization;
using Abp.Domain.Repositories;
using Abp.Extensions;
using Abp.Linq.Extensions;
using Abp.UI;
using HCMv3.Authorization;
using HCMv3.GeneralMasterInfo.Dto;
using HCMv3.OrganizationManagement;
using HCMv3.SystemSettings.Dto;
using HCMv3.SystemSettings.Services;
using Microsoft.EntityFrameworkCore;

namespace HCMv3.SystemSettings;

/// <summary>
/// Application service for <see cref="ManageWorkflowSettings"/> (ported from legacy XAF
/// <c>HCM10.Module.BusinessObjects.SysSettings.ManageWorkflowSettings</c>). Legacy <c>OnDeleting</c>
/// unconditionally throws -- ported to <see cref="DeleteWorkflowSettings"/>.
///
/// <para>
/// Legacy keeps ONE record per tenant: <c>SysService.GetWorkflowSettings</c> creates it on the first read
/// (seeding it from <c>SysTenantConfig</c>) and <c>CustomizeAllActionController</c> switches New and Delete
/// off for the settings screens. So the list read creates the record when it is missing, and a second
/// record is refused.
/// </para>
/// </summary>
[AbpAuthorize(AppPermissions.Pages_SystemSettings_WorkflowSettings)]
public class ManageWorkflowSettingsAppService : HCMv3AppServiceBase, IManageWorkflowSettingsAppService
{
    private readonly IRepository<ManageWorkflowSettings> _repository;
    private readonly IRepository<OrganizationUnitType> _organizationUnitTypeRepository;
    private readonly ISysSettingsAccessor _sysSettingsAccessor;

    public ManageWorkflowSettingsAppService(
        IRepository<ManageWorkflowSettings> repository,
        IRepository<OrganizationUnitType> organizationUnitTypeRepository,
        ISysSettingsAccessor sysSettingsAccessor)
    {
        _repository = repository;
        _organizationUnitTypeRepository = organizationUnitTypeRepository;
        _sysSettingsAccessor = sysSettingsAccessor;
    }

    public async Task<PagedResultDto<WorkflowSettingsListDto>> GetWorkflowSettingsList(PagedAndSortedResultRequestDto input)
    {
        // Legacy GetWorkflowSettings: the first read creates the tenant's record.
        await _sysSettingsAccessor.GetWorkflowSettingsAsync();

        var query = _repository.GetAll();

        var totalCount = await query.CountAsync();

        var items = await query
            .OrderBy(input.Sorting.IsNullOrWhiteSpace() ? "Id" : input.Sorting)
            .PageBy(input)
            .ToListAsync();

        return new PagedResultDto<WorkflowSettingsListDto>(totalCount, items.Select(ToListDto).ToList());
    }

    public async Task<WorkflowSettingsEditDto> GetWorkflowSettingsForEdit(EntityDto input)
    {
        var entity = await _repository.GetAsync(input.Id);
        return ToEditDto(entity);
    }

    [AbpAuthorize(AppPermissions.Pages_SystemSettings_WorkflowSettings_Create, AppPermissions.Pages_SystemSettings_WorkflowSettings_Edit)]
    public async Task CreateOrEditWorkflowSettings(WorkflowSettingsEditDto input)
    {
        if (input.Id == 0)
        {
            await CreateAsync(input);
        }
        else
        {
            await UpdateAsync(input);
        }
    }

    [AbpAuthorize(AppPermissions.Pages_SystemSettings_WorkflowSettings_Delete)]
    public Task DeleteWorkflowSettings(EntityDto input)
    {
        throw new UserFriendlyException(L("CannotDeleteSystemSettingsRecord"));
    }

    /// <summary>
    /// The organization levels to pick from for "Delegate Employee List By" (legacy shows a lookup). Served
    /// here so that the screen needs only its own permission, not the organization master-data one.
    /// </summary>
    public async Task<List<SimpleLookupDto>> GetOrganizationUnitTypesForLookup()
    {
        var types = await _organizationUnitTypeRepository.GetAll()
            .OrderBy(t => t.Code)
            .ToListAsync();

        return types
            .Select(t => new SimpleLookupDto { Id = t.Id, Code = t.Code, NameEn = t.NameEn, NameAr = t.NameAr })
            .ToList();
    }

    private async Task CreateAsync(WorkflowSettingsEditDto input)
    {
        if (await _repository.GetAll().AnyAsync())
        {
            throw new UserFriendlyException(L("SystemSettingsRecordAlreadyExists"));
        }

        var entity = MapToEntity(input, new ManageWorkflowSettings());
        entity.TenantId = AbpSession.TenantId ?? 0;

        await _repository.InsertAsync(entity);
    }

    private async Task UpdateAsync(WorkflowSettingsEditDto input)
    {
        var entity = await _repository.GetAsync(input.Id);
        MapToEntity(input, entity);

        await _repository.UpdateAsync(entity);
    }

    private static ManageWorkflowSettings MapToEntity(WorkflowSettingsEditDto input, ManageWorkflowSettings entity)
    {
        entity.EnableWorkflowGroup = input.EnableWorkflowGroup;
        entity.EnableOrgUnitTypeInWorkflow = input.EnableOrgUnitTypeInWorkflow;
        entity.HideLeavePayDetailsInWorkflow = input.HideLeavePayDetailsInWorkflow;
        entity.EnableTravelCostOnWorkflowstep = input.EnableTravelCostOnWorkflowstep;
        entity.OvertimeRequestModificationStep = input.OvertimeRequestModificationStep;
        entity.DynamicWorkflowSteps = input.DynamicWorkflowSteps;
        entity.SendBackToCreator = input.SendBackToCreator;
        entity.DelegateEmployeeListByOrganizationUnitTypeId = input.DelegateEmployeeListByOrganizationUnitTypeId;
        entity.SkipIfSameApprover = input.SkipIfSameApprover;
        entity.SkipPunchNoOfTimesPerMonth = input.SkipPunchNoOfTimesPerMonth;
        entity.SkipPunchAllowBackDatedDays = input.SkipPunchAllowBackDatedDays;

        return entity;
    }

    private static WorkflowSettingsListDto ToListDto(ManageWorkflowSettings entity)
    {
        return new WorkflowSettingsListDto
        {
            Id = entity.Id,
            EnableWorkflowGroup = entity.EnableWorkflowGroup,
            EnableOrgUnitTypeInWorkflow = entity.EnableOrgUnitTypeInWorkflow,
            HideLeavePayDetailsInWorkflow = entity.HideLeavePayDetailsInWorkflow,
            EnableTravelCostOnWorkflowstep = entity.EnableTravelCostOnWorkflowstep,
            OvertimeRequestModificationStep = entity.OvertimeRequestModificationStep,
            DynamicWorkflowSteps = entity.DynamicWorkflowSteps,
            SendBackToCreator = entity.SendBackToCreator,
            DelegateEmployeeListByOrganizationUnitTypeId = entity.DelegateEmployeeListByOrganizationUnitTypeId,
            SkipIfSameApprover = entity.SkipIfSameApprover,
            SkipPunchNoOfTimesPerMonth = entity.SkipPunchNoOfTimesPerMonth,
            SkipPunchAllowBackDatedDays = entity.SkipPunchAllowBackDatedDays
        };
    }

    private static WorkflowSettingsEditDto ToEditDto(ManageWorkflowSettings entity)
    {
        return new WorkflowSettingsEditDto
        {
            Id = entity.Id,
            EnableWorkflowGroup = entity.EnableWorkflowGroup,
            EnableOrgUnitTypeInWorkflow = entity.EnableOrgUnitTypeInWorkflow,
            HideLeavePayDetailsInWorkflow = entity.HideLeavePayDetailsInWorkflow,
            EnableTravelCostOnWorkflowstep = entity.EnableTravelCostOnWorkflowstep,
            OvertimeRequestModificationStep = entity.OvertimeRequestModificationStep,
            DynamicWorkflowSteps = entity.DynamicWorkflowSteps,
            SendBackToCreator = entity.SendBackToCreator,
            DelegateEmployeeListByOrganizationUnitTypeId = entity.DelegateEmployeeListByOrganizationUnitTypeId,
            SkipIfSameApprover = entity.SkipIfSameApprover,
            SkipPunchNoOfTimesPerMonth = entity.SkipPunchNoOfTimesPerMonth,
            SkipPunchAllowBackDatedDays = entity.SkipPunchAllowBackDatedDays
        };
    }
}
