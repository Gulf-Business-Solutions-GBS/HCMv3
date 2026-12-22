using System.Threading.Tasks;
using Abp.Application.Services.Dto;
using Abp.UI;
using HCMv3.SystemSettings;
using HCMv3.SystemSettings.Dto;
using HCMv3.SystemSettings.Services;
using NSubstitute;
using Shouldly;
using Xunit;

namespace HCMv3.Tests.SystemSettings;

public class ManageNotificationSettingsAppService_Tests : SystemSettingsAppServiceTestBase
{
    private readonly ManageNotificationSettingsAppService _appService;
    private readonly ISysSettingsAccessor _settingsAccessor = Substitute.For<ISysSettingsAccessor>();

    public ManageNotificationSettingsAppService_Tests()
    {
        _appService = CreateService(() => new ManageNotificationSettingsAppService(
            FakeRepository.For<ManageNotificationSettings>(Context),
            _settingsAccessor));
    }

    /// <summary>
    /// Legacy <c>SysService.GetNotificationSettings</c>: the first read creates the tenant's record, with
    /// the notification window enabled and the reminder counted from the leave start date.
    /// </summary>
    [Fact]
    public async Task Should_Create_The_Record_On_First_List()
    {
        _settingsAccessor.GetNotificationSettingsAsync().Returns(_ =>
        {
            var created = SysSettingsTenantConfigFactory.CreateNotificationSettings(SysTenantConfigLookup.Empty);
            created.TenantId = AbpSession.TenantId ?? 1;
            Context.Add(created);
            Context.SaveChanges();
            return Task.FromResult(created);
        });

        var list = await _appService.GetNotificationSettingsList(new PagedAndSortedResultRequestDto());

        list.TotalCount.ShouldBe(1);
        list.Items[0].DisableNotificationWindow.ShouldBeFalse();
        list.Items[0].AdvancePaymentReminderDateType.ShouldBe(AdvancePaymentReminderDateType.LeaveStartDate);
    }

    /// <summary>Legacy switched New off for every settings screen: a tenant has one record.</summary>
    [Fact]
    public async Task Should_Not_Allow_A_Second_NotificationSettings_Record()
    {
        await _appService.CreateOrEditNotificationSettings(new NotificationSettingsEditDto { Id = 0 });

        await Should.ThrowAsync<UserFriendlyException>(() =>
            _appService.CreateOrEditNotificationSettings(new NotificationSettingsEditDto { Id = 0 }));

        var list = await _appService.GetNotificationSettingsList(new PagedAndSortedResultRequestDto());
        list.TotalCount.ShouldBe(1);
    }

    /// <summary>Every legacy field survives a save.</summary>
    [Fact]
    public async Task Should_Save_Every_Legacy_Field_On_Update()
    {
        await _appService.CreateOrEditNotificationSettings(new NotificationSettingsEditDto { Id = 0 });
        var id = (await _appService.GetNotificationSettingsList(new PagedAndSortedResultRequestDto())).Items[0].Id;

        await _appService.CreateOrEditNotificationSettings(new NotificationSettingsEditDto
        {
            Id = id,
            DisableNotificationWindow = true,
            AdvancePaymentReminderDateType = AdvancePaymentReminderDateType.LeavePaymentDate
        });

        var saved = await _appService.GetNotificationSettingsForEdit(new EntityDto(id));
        saved.DisableNotificationWindow.ShouldBeTrue();
        saved.AdvancePaymentReminderDateType.ShouldBe(AdvancePaymentReminderDateType.LeavePaymentDate);
    }

    [Fact]
    public async Task Should_Create_NotificationSettings()
    {
        await _appService.CreateOrEditNotificationSettings(new NotificationSettingsEditDto
        {
            Id = 0,
            DisableNotificationWindow = true,
            AdvancePaymentReminderDateType = AdvancePaymentReminderDateType.LeavePaymentDate
        });

        var list = await _appService.GetNotificationSettingsList(new PagedAndSortedResultRequestDto());

        list.TotalCount.ShouldBe(1);
        list.Items[0].DisableNotificationWindow.ShouldBeTrue();
        list.Items[0].AdvancePaymentReminderDateType.ShouldBe(AdvancePaymentReminderDateType.LeavePaymentDate);
    }

    [Fact]
    public async Task Should_Get_NotificationSettings_ForEdit_And_Update()
    {
        await _appService.CreateOrEditNotificationSettings(new NotificationSettingsEditDto
        {
            Id = 0,
            AdvancePaymentReminderDateType = AdvancePaymentReminderDateType.LeaveStartDate
        });

        var created = await _appService.GetNotificationSettingsList(new PagedAndSortedResultRequestDto());
        var id = created.Items[0].Id;

        var editDto = await _appService.GetNotificationSettingsForEdit(new EntityDto(id));
        editDto.AdvancePaymentReminderDateType.ShouldBe(AdvancePaymentReminderDateType.LeaveStartDate);

        editDto.AdvancePaymentReminderDateType = AdvancePaymentReminderDateType.LeavePaymentDate;
        await _appService.CreateOrEditNotificationSettings(editDto);

        var updated = await _appService.GetNotificationSettingsForEdit(new EntityDto(id));
        updated.AdvancePaymentReminderDateType.ShouldBe(AdvancePaymentReminderDateType.LeavePaymentDate);
    }

    [Fact]
    public async Task Should_Not_Allow_Delete_NotificationSettings()
    {
        await _appService.CreateOrEditNotificationSettings(new NotificationSettingsEditDto { Id = 0 });
        var created = await _appService.GetNotificationSettingsList(new PagedAndSortedResultRequestDto());
        var id = created.Items[0].Id;

        await Should.ThrowAsync<UserFriendlyException>(() =>
            _appService.DeleteNotificationSettings(new EntityDto(id)));
    }
}
