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
using HCMv3.SystemSettings.Dto;
using HCMv3.SystemSettings.Services;
using Microsoft.EntityFrameworkCore;

namespace HCMv3.SystemSettings;

/// <summary>
/// Application service for <see cref="ManageOrgSettings"/>. Legacy <c>OnDeleting</c> unconditionally
/// throws ("You can't delete record. Please contact administrator."), so <see cref="DeleteOrgSettings"/>
/// always throws here too. Legacy <c>PerformValidation</c> was empty (no real business rule to replicate).
///
/// <para>
/// ONE RECORD PER TENANT, as legacy: its screen had New and Delete switched off
/// (<c>CustomizeAllActionController</c>) and <c>SysService.GetOrgSettings</c> created the record from the
/// tenant's config keys (ENABLE_POSTINGGROUP, ENABLE_BUDGETINGGROUP, ENABLE_POSITION) the first time
/// anything read it. So the list creates it through <see cref="ISysSettingsAccessor"/> when it is missing,
/// and a second record is refused.
/// </para>
///
/// <para>
/// What each switch drives lives with its consumer, not here: <c>EnablePostingGroup</c>,
/// <c>EnableBudgetingGroup</c> and <c>EnablePosition</c> show or hide those fields on the employee's org
/// assignment (<c>EmployeeOrgAssignmentsAppService.GetFieldSettings</c>); <c>EnablePosition</c> also makes
/// the position mandatory there and keeps the position's holder rows in step
/// (<c>PositionOccupancyService</c>); <c>EnableOrgChart3Levels</c> opens the employee org chart on the
/// signed-in employee and keeps non-administrators to their own three levels
/// (<c>EmployeeOrgChartAppService</c>).
/// </para>
/// </summary>
[AbpAuthorize(AppPermissions.Pages_SystemSettings_OrgSettings)]
public class ManageOrgSettingsAppService : HCMv3AppServiceBase, IManageOrgSettingsAppService
{
    private readonly IRepository<ManageOrgSettings> _repository;

    private readonly ISysSettingsAccessor _sysSettingsAccessor;

    public ManageOrgSettingsAppService(
        IRepository<ManageOrgSettings> repository,
        ISysSettingsAccessor sysSettingsAccessor)
    {
        _repository = repository;
        _sysSettingsAccessor = sysSettingsAccessor;
    }

    public async Task<PagedResultDto<OrgSettingsListDto>> GetOrgSettingsList(PagedAndSortedResultRequestDto input)
    {
        // Legacy GetOrgSettings: the first read creates the tenant's record from its config keys.
        await _sysSettingsAccessor.GetOrgSettingsAsync();

        var query = _repository.GetAll();

        var totalCount = await query.CountAsync();

        var items = await query
            .OrderBy(input.Sorting.IsNullOrWhiteSpace() ? "Id" : input.Sorting)
            .PageBy(input)
            .ToListAsync();

        return new PagedResultDto<OrgSettingsListDto>(
            totalCount,
            items.Select(ToListDto).ToList());
    }

    public async Task<OrgSettingsEditDto> GetOrgSettingsForEdit(EntityDto input)
    {
        var entity = await _repository.GetAsync(input.Id);
        return ToEditDto(entity);
    }

    public async Task CreateOrEditOrgSettings(OrgSettingsEditDto input)
    {
        if (input.Id != 0)
        {
            await UpdateAsync(input);
        }
        else
        {
            await CreateAsync(input);
        }
    }

    [AbpAuthorize(AppPermissions.Pages_SystemSettings_OrgSettings_Delete)]
    public Task DeleteOrgSettings(EntityDto input)
    {
        throw new UserFriendlyException(L("CannotDeleteSystemSettingsRecord"));
    }

    [AbpAuthorize(AppPermissions.Pages_SystemSettings_OrgSettings_Create)]
    protected virtual async Task CreateAsync(OrgSettingsEditDto input)
    {
        if (await _repository.GetAll().AnyAsync())
        {
            throw new UserFriendlyException(L("SystemSettingsRecordAlreadyExists"));
        }

        var entity = new ManageOrgSettings
        {
            EnablePostingGroup = input.EnablePostingGroup,
            EnableBudgetingGroup = input.EnableBudgetingGroup,
            EnablePosition = input.EnablePosition,
            EnableOrgChart3Levels = input.EnableOrgChart3Levels,
            TenantId = AbpSession.TenantId ?? 0
        };

        await _repository.InsertAsync(entity);
    }

    [AbpAuthorize(AppPermissions.Pages_SystemSettings_OrgSettings_Edit)]
    protected virtual async Task UpdateAsync(OrgSettingsEditDto input)
    {
        var entity = await _repository.GetAsync(input.Id);

        entity.EnablePostingGroup = input.EnablePostingGroup;
        entity.EnableBudgetingGroup = input.EnableBudgetingGroup;
        entity.EnablePosition = input.EnablePosition;
        entity.EnableOrgChart3Levels = input.EnableOrgChart3Levels;

        await _repository.UpdateAsync(entity);
    }

    private static OrgSettingsListDto ToListDto(ManageOrgSettings entity)
    {
        return new OrgSettingsListDto
        {
            Id = entity.Id,
            EnablePostingGroup = entity.EnablePostingGroup,
            EnableBudgetingGroup = entity.EnableBudgetingGroup,
            EnablePosition = entity.EnablePosition,
            EnableOrgChart3Levels = entity.EnableOrgChart3Levels
        };
    }

    private static OrgSettingsEditDto ToEditDto(ManageOrgSettings entity)
    {
        return new OrgSettingsEditDto
        {
            Id = entity.Id,
            EnablePostingGroup = entity.EnablePostingGroup,
            EnableBudgetingGroup = entity.EnableBudgetingGroup,
            EnablePosition = entity.EnablePosition,
            EnableOrgChart3Levels = entity.EnableOrgChart3Levels
        };
    }
}
