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
/// Application service for <see cref="ManageNotificationSettings"/>. Legacy <c>OnDeleting</c>
/// unconditionally throws ("You can't delete record. Please contact administrator."), so
/// <see cref="DeleteNotificationSettings"/> always throws here too. Legacy <c>PerformValidation</c> was
/// empty (no real business rule to replicate).
///
/// <para>
/// ONE RECORD PER TENANT, as legacy: its screen had New and Delete switched off
/// (<c>CustomizeAllActionController</c>) and <c>SysService.GetNotificationSettings</c> created the record
/// (notification window enabled) the first time anything read it. So the list creates it through
/// <see cref="ISysSettingsAccessor"/> when it is missing, and a second record is refused.
/// </para>
///
/// <para>
/// What each setting drives lives with its consumer, not here: <c>DisableNotificationWindow</c> in
/// <c>SessionAppService</c> and the Angular <c>UserNotificationHelper</c> (legacy
/// <c>NotificationsModule.ShowNotificationsWindow</c>, read at logon: notifications no longer pop up by
/// themselves, the bell still lists them), and <c>AdvancePaymentReminderDateType</c> in
/// <c>NotificationDispatchService.SendAdvancePaymentNotificationsAsync</c> (the reminder is counted back
/// from the leave's payment date instead of its start date).
/// </para>
/// </summary>
[AbpAuthorize(AppPermissions.Pages_SystemSettings_NotificationSettings)]
public class ManageNotificationSettingsAppService : HCMv3AppServiceBase, IManageNotificationSettingsAppService
{
    private readonly IRepository<ManageNotificationSettings> _repository;
    private readonly ISysSettingsAccessor _sysSettingsAccessor;

    public ManageNotificationSettingsAppService(
        IRepository<ManageNotificationSettings> repository,
        ISysSettingsAccessor sysSettingsAccessor)
    {
        _repository = repository;
        _sysSettingsAccessor = sysSettingsAccessor;
    }

    public async Task<PagedResultDto<NotificationSettingsListDto>> GetNotificationSettingsList(PagedAndSortedResultRequestDto input)
    {
        // Legacy GetNotificationSettings: the first read creates the tenant's record.
        await _sysSettingsAccessor.GetNotificationSettingsAsync();

        var query = _repository.GetAll();

        var totalCount = await query.CountAsync();

        var items = await query
            .OrderBy(input.Sorting.IsNullOrWhiteSpace() ? "Id" : input.Sorting)
            .PageBy(input)
            .ToListAsync();

        return new PagedResultDto<NotificationSettingsListDto>(
            totalCount,
            items.Select(ToListDto).ToList());
    }

    public async Task<NotificationSettingsEditDto> GetNotificationSettingsForEdit(EntityDto input)
    {
        var entity = await _repository.GetAsync(input.Id);
        return ToEditDto(entity);
    }

    public async Task CreateOrEditNotificationSettings(NotificationSettingsEditDto input)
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

    [AbpAuthorize(AppPermissions.Pages_SystemSettings_NotificationSettings_Delete)]
    public Task DeleteNotificationSettings(EntityDto input)
    {
        throw new UserFriendlyException(L("CannotDeleteSystemSettingsRecord"));
    }

    [AbpAuthorize(AppPermissions.Pages_SystemSettings_NotificationSettings_Create)]
    protected virtual async Task CreateAsync(NotificationSettingsEditDto input)
    {
        if (await _repository.GetAll().AnyAsync())
        {
            throw new UserFriendlyException(L("SystemSettingsRecordAlreadyExists"));
        }

        var entity = new ManageNotificationSettings
        {
            DisableNotificationWindow = input.DisableNotificationWindow,
            AdvancePaymentReminderDateType = input.AdvancePaymentReminderDateType,
            TenantId = AbpSession.TenantId ?? 0
        };

        await _repository.InsertAsync(entity);
    }

    [AbpAuthorize(AppPermissions.Pages_SystemSettings_NotificationSettings_Edit)]
    protected virtual async Task UpdateAsync(NotificationSettingsEditDto input)
    {
        var entity = await _repository.GetAsync(input.Id);

        entity.DisableNotificationWindow = input.DisableNotificationWindow;
        entity.AdvancePaymentReminderDateType = input.AdvancePaymentReminderDateType;

        await _repository.UpdateAsync(entity);
    }

    private static NotificationSettingsListDto ToListDto(ManageNotificationSettings entity)
    {
        return new NotificationSettingsListDto
        {
            Id = entity.Id,
            DisableNotificationWindow = entity.DisableNotificationWindow,
            AdvancePaymentReminderDateType = entity.AdvancePaymentReminderDateType
        };
    }

    private static NotificationSettingsEditDto ToEditDto(ManageNotificationSettings entity)
    {
        return new NotificationSettingsEditDto
        {
            Id = entity.Id,
            DisableNotificationWindow = entity.DisableNotificationWindow,
            AdvancePaymentReminderDateType = entity.AdvancePaymentReminderDateType
        };
    }
}
