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

public class ManageOrgSettingsAppService_Tests : SystemSettingsAppServiceTestBase
{
    private readonly ManageOrgSettingsAppService _appService;
    private readonly ISysSettingsAccessor _settingsAccessor = Substitute.For<ISysSettingsAccessor>();

    public ManageOrgSettingsAppService_Tests()
    {
        _appService = CreateService(() => new ManageOrgSettingsAppService(
            FakeRepository.For<ManageOrgSettings>(Context),
            _settingsAccessor));
    }

    /// <summary>Legacy <c>SysService.GetOrgSettings</c>: the first read creates the tenant's record.</summary>
    [Fact]
    public async Task Should_Create_The_Record_On_First_List()
    {
        _settingsAccessor.GetOrgSettingsAsync().Returns(_ =>
        {
            var created = new ManageOrgSettings
            {
                TenantId = AbpSession.TenantId ?? 1,
                EnablePostingGroup = true,
                EnablePosition = true
            };
            Context.Add(created);
            Context.SaveChanges();
            return Task.FromResult(created);
        });

        var list = await _appService.GetOrgSettingsList(new PagedAndSortedResultRequestDto());

        list.TotalCount.ShouldBe(1);
        list.Items[0].EnablePostingGroup.ShouldBeTrue();
        list.Items[0].EnablePosition.ShouldBeTrue();
        list.Items[0].EnableBudgetingGroup.ShouldBeFalse();
        list.Items[0].EnableOrgChart3Levels.ShouldBeFalse();
    }

    /// <summary>Legacy switched New off for every settings screen: a tenant has one record.</summary>
    [Fact]
    public async Task Should_Not_Allow_A_Second_OrgSettings_Record()
    {
        await _appService.CreateOrEditOrgSettings(new OrgSettingsEditDto { Id = 0 });

        await Should.ThrowAsync<UserFriendlyException>(() =>
            _appService.CreateOrEditOrgSettings(new OrgSettingsEditDto { Id = 0 }));

        var list = await _appService.GetOrgSettingsList(new PagedAndSortedResultRequestDto());
        list.TotalCount.ShouldBe(1);
    }

    /// <summary>Every legacy field survives a save.</summary>
    [Fact]
    public async Task Should_Save_Every_Legacy_Field_On_Update()
    {
        await _appService.CreateOrEditOrgSettings(new OrgSettingsEditDto { Id = 0 });
        var id = (await _appService.GetOrgSettingsList(new PagedAndSortedResultRequestDto())).Items[0].Id;

        await _appService.CreateOrEditOrgSettings(new OrgSettingsEditDto
        {
            Id = id,
            EnablePostingGroup = true,
            EnableBudgetingGroup = true,
            EnablePosition = true,
            EnableOrgChart3Levels = true
        });

        var saved = await _appService.GetOrgSettingsForEdit(new EntityDto(id));
        saved.EnablePostingGroup.ShouldBeTrue();
        saved.EnableBudgetingGroup.ShouldBeTrue();
        saved.EnablePosition.ShouldBeTrue();
        saved.EnableOrgChart3Levels.ShouldBeTrue();
    }

    [Fact]
    public async Task Should_Create_OrgSettings()
    {
        await _appService.CreateOrEditOrgSettings(new OrgSettingsEditDto
        {
            Id = 0,
            EnablePostingGroup = true,
            EnableBudgetingGroup = true,
            EnablePosition = false,
            EnableOrgChart3Levels = true
        });

        var list = await _appService.GetOrgSettingsList(new PagedAndSortedResultRequestDto());

        list.TotalCount.ShouldBe(1);
        list.Items[0].EnablePostingGroup.ShouldBeTrue();
        list.Items[0].EnableOrgChart3Levels.ShouldBeTrue();
    }

    [Fact]
    public async Task Should_Get_OrgSettings_ForEdit_And_Update()
    {
        await _appService.CreateOrEditOrgSettings(new OrgSettingsEditDto
        {
            Id = 0,
            EnablePosition = false
        });

        var created = await _appService.GetOrgSettingsList(new PagedAndSortedResultRequestDto());
        var id = created.Items[0].Id;

        var editDto = await _appService.GetOrgSettingsForEdit(new EntityDto(id));
        editDto.EnablePosition.ShouldBeFalse();

        editDto.EnablePosition = true;
        await _appService.CreateOrEditOrgSettings(editDto);

        var updated = await _appService.GetOrgSettingsForEdit(new EntityDto(id));
        updated.EnablePosition.ShouldBeTrue();
    }

    [Fact]
    public async Task Should_Not_Allow_Delete_OrgSettings()
    {
        await _appService.CreateOrEditOrgSettings(new OrgSettingsEditDto { Id = 0 });
        var created = await _appService.GetOrgSettingsList(new PagedAndSortedResultRequestDto());
        var id = created.Items[0].Id;

        await Should.ThrowAsync<UserFriendlyException>(() =>
            _appService.DeleteOrgSettings(new EntityDto(id)));
    }
}
