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

public class ManageGeneralSettingsAppService_Tests : SystemSettingsAppServiceTestBase
{
    private readonly ManageGeneralSettingsAppService _appService;
    private readonly ISysSettingsAccessor _settingsAccessor = Substitute.For<ISysSettingsAccessor>();

    public ManageGeneralSettingsAppService_Tests()
    {
        _appService = CreateService(() => new ManageGeneralSettingsAppService(
            FakeRepository.For<ManageGeneralSettings>(Context),
            _settingsAccessor));
    }

    /// <summary>Legacy <c>SysService.GetGeneralSettings</c>: the first read creates the tenant's record.</summary>
    [Fact]
    public async Task Should_Create_The_Record_On_First_List()
    {
        _settingsAccessor.GetGeneralSettingsAsync().Returns(_ =>
        {
            var created = new ManageGeneralSettings
            {
                TenantId = AbpSession.TenantId ?? 1,
                DateEditMask = "dd/MM/yyyy",
                TimeEditMask = "HH:mm",
                DisableAutoEmpcode = true
            };
            Context.Add(created);
            Context.SaveChanges();
            return Task.FromResult(created);
        });

        var list = await _appService.GetGeneralSettingsList(new PagedAndSortedResultRequestDto());

        list.TotalCount.ShouldBe(1);
        list.Items[0].DateEditMask.ShouldBe("dd/MM/yyyy");
        list.Items[0].TimeEditMask.ShouldBe("HH:mm");
        list.Items[0].DisableAutoEmpcode.ShouldBeTrue();
        list.Items[0].StartHangfire.ShouldBeFalse();
    }

    /// <summary>Legacy switched New off for every settings screen: a tenant has one record.</summary>
    [Fact]
    public async Task Should_Not_Allow_A_Second_GeneralSettings_Record()
    {
        await _appService.CreateOrEditGeneralSettings(new ManageGeneralSettingsEditDto { Id = 0 });

        await Should.ThrowAsync<UserFriendlyException>(() =>
            _appService.CreateOrEditGeneralSettings(new ManageGeneralSettingsEditDto { Id = 0 }));

        var list = await _appService.GetGeneralSettingsList(new PagedAndSortedResultRequestDto());
        list.TotalCount.ShouldBe(1);
    }

    /// <summary>Every legacy field survives a save.</summary>
    [Fact]
    public async Task Should_Save_Every_Legacy_Field_On_Update()
    {
        await _appService.CreateOrEditGeneralSettings(new ManageGeneralSettingsEditDto { Id = 0 });
        var id = (await _appService.GetGeneralSettingsList(new PagedAndSortedResultRequestDto())).Items[0].Id;

        await _appService.CreateOrEditGeneralSettings(new ManageGeneralSettingsEditDto
        {
            Id = id,
            DisableAutoEmpcode = true,
            DateEditMask = "dd-MM-yyyy",
            DateDisplayFormat = "{0:dd-MM-yyyy}",
            TimeEditMask = "hh:mm tt",
            TimeDisplayFormat = "{0:hh\\:mm tt}",
            StartupDashboard = "/app/main/home",
            NoticePeriodDaysExcludingSubmissionDate = true,
            EnableGridDataAccessModeServer = true,
            StartHangfire = true,
            AutoFilterColumnCondition = AutoFilterColumnCondition.Contains
        });

        var saved = await _appService.GetGeneralSettingsForEdit(new EntityDto(id));
        saved.DisableAutoEmpcode.ShouldBeTrue();
        saved.DateEditMask.ShouldBe("dd-MM-yyyy");
        saved.DateDisplayFormat.ShouldBe("{0:dd-MM-yyyy}");
        saved.TimeEditMask.ShouldBe("hh:mm tt");
        saved.TimeDisplayFormat.ShouldBe("{0:hh\\:mm tt}");
        saved.StartupDashboard.ShouldBe("/app/main/home");
        saved.NoticePeriodDaysExcludingSubmissionDate.ShouldBeTrue();
        saved.EnableGridDataAccessModeServer.ShouldBeTrue();
        saved.StartHangfire.ShouldBeTrue();
        saved.AutoFilterColumnCondition.ShouldBe(AutoFilterColumnCondition.Contains);
    }

    [Fact]
    public async Task Should_Create_GeneralSettings()
    {
        await _appService.CreateOrEditGeneralSettings(new ManageGeneralSettingsEditDto
        {
            Id = 0,
            DisableAutoEmpcode = true,
            DateEditMask = "dd/MM/yyyy",
            DateDisplayFormat = "dd/MM/yyyy",
            StartHangfire = true,
            AutoFilterColumnCondition = AutoFilterColumnCondition.Contains,
            NoticePeriodDaysExcludingSubmissionDate = true
        });

        var list = await _appService.GetGeneralSettingsList(new PagedAndSortedResultRequestDto());

        list.TotalCount.ShouldBe(1);
        list.Items[0].DisableAutoEmpcode.ShouldBeTrue();
        list.Items[0].DateEditMask.ShouldBe("dd/MM/yyyy");
        list.Items[0].StartHangfire.ShouldBeTrue();
    }

    [Fact]
    public async Task Should_Get_GeneralSettings_ForEdit_And_Update()
    {
        await _appService.CreateOrEditGeneralSettings(new ManageGeneralSettingsEditDto
        {
            Id = 0,
            AutoFilterColumnCondition = AutoFilterColumnCondition.BeginsWith
        });

        var created = await _appService.GetGeneralSettingsList(new PagedAndSortedResultRequestDto());
        var id = created.Items[0].Id;

        var editDto = await _appService.GetGeneralSettingsForEdit(new EntityDto(id));
        editDto.AutoFilterColumnCondition.ShouldBe(AutoFilterColumnCondition.BeginsWith);

        editDto.AutoFilterColumnCondition = AutoFilterColumnCondition.Equals;
        await _appService.CreateOrEditGeneralSettings(editDto);

        var updated = await _appService.GetGeneralSettingsForEdit(new EntityDto(id));
        updated.AutoFilterColumnCondition.ShouldBe(AutoFilterColumnCondition.Equals);
    }

    [Fact]
    public async Task Should_Not_Allow_Delete_GeneralSettings()
    {
        await _appService.CreateOrEditGeneralSettings(new ManageGeneralSettingsEditDto { Id = 0 });
        var created = await _appService.GetGeneralSettingsList(new PagedAndSortedResultRequestDto());
        var id = created.Items[0].Id;

        await Should.ThrowAsync<UserFriendlyException>(() =>
            _appService.DeleteGeneralSettings(new EntityDto(id)));
    }
}
