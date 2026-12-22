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

public class ManageFIPostingSettingsAppService_Tests : SystemSettingsAppServiceTestBase
{
    private readonly ManageFIPostingSettingsAppService _appService;
    private readonly ISysSettingsAccessor _settingsAccessor = Substitute.For<ISysSettingsAccessor>();

    public ManageFIPostingSettingsAppService_Tests()
    {
        _appService = CreateService(() => new ManageFIPostingSettingsAppService(
            FakeRepository.For<ManageFIPostingSettings>(Context),
            _settingsAccessor));
    }

    /// <summary>Legacy <c>SysService.GetFIPostingSettings</c>: the first read creates the tenant's record.</summary>
    [Fact]
    public async Task Should_Create_The_Record_On_First_List()
    {
        _settingsAccessor.GetFIPostingSettingsAsync().Returns(_ =>
        {
            var created = new ManageFIPostingSettings
            {
                TenantId = AbpSession.TenantId ?? 1,
                SeparateProvisionPosting = true,
                EnableAutoWageAccountEntry = true
            };
            Context.Add(created);
            Context.SaveChanges();
            return Task.FromResult(created);
        });

        var list = await _appService.GetFIPostingSettingsList(new PagedAndSortedResultRequestDto());

        list.TotalCount.ShouldBe(1);
        list.Items[0].SeparateProvisionPosting.ShouldBeTrue();
        list.Items[0].EnableAutoWageAccountEntry.ShouldBeTrue();
        list.Items[0].AllowDuplicateCodeInCostElement.ShouldBeFalse();
    }

    /// <summary>Legacy switched New off for every settings screen: a tenant has one record.</summary>
    [Fact]
    public async Task Should_Not_Allow_A_Second_FIPostingSettings_Record()
    {
        await _appService.CreateOrEditFIPostingSettings(new FIPostingSettingsEditDto { Id = 0 });

        await Should.ThrowAsync<UserFriendlyException>(() =>
            _appService.CreateOrEditFIPostingSettings(new FIPostingSettingsEditDto { Id = 0 }));

        var list = await _appService.GetFIPostingSettingsList(new PagedAndSortedResultRequestDto());
        list.TotalCount.ShouldBe(1);
    }

    /// <summary>Every legacy field survives a save.</summary>
    [Fact]
    public async Task Should_Save_Every_Legacy_Field_On_Update()
    {
        await _appService.CreateOrEditFIPostingSettings(new FIPostingSettingsEditDto { Id = 0 });
        var id = (await _appService.GetFIPostingSettingsList(new PagedAndSortedResultRequestDto())).Items[0].Id;

        await _appService.CreateOrEditFIPostingSettings(new FIPostingSettingsEditDto
        {
            Id = id,
            SeparateProvisionPosting = true,
            EnableAutoWageAccountEntry = true,
            AllowDuplicateCodeInCostElement = true,
            FiPostingAfterPayrollExit = true
        });

        var saved = await _appService.GetFIPostingSettingsForEdit(new EntityDto(id));
        saved.SeparateProvisionPosting.ShouldBeTrue();
        saved.EnableAutoWageAccountEntry.ShouldBeTrue();
        saved.AllowDuplicateCodeInCostElement.ShouldBeTrue();
        saved.FiPostingAfterPayrollExit.ShouldBeTrue();
    }

    [Fact]
    public async Task Should_Create_FIPostingSettings()
    {
        await _appService.CreateOrEditFIPostingSettings(new FIPostingSettingsEditDto
        {
            Id = 0,
            SeparateProvisionPosting = true,
            EnableAutoWageAccountEntry = true,
            AllowDuplicateCodeInCostElement = false,
            FiPostingAfterPayrollExit = true
        });

        var list = await _appService.GetFIPostingSettingsList(new PagedAndSortedResultRequestDto());

        list.TotalCount.ShouldBe(1);
        list.Items[0].SeparateProvisionPosting.ShouldBeTrue();
        list.Items[0].FiPostingAfterPayrollExit.ShouldBeTrue();
    }

    [Fact]
    public async Task Should_Get_FIPostingSettings_ForEdit_And_Update()
    {
        await _appService.CreateOrEditFIPostingSettings(new FIPostingSettingsEditDto
        {
            Id = 0,
            EnableAutoWageAccountEntry = false
        });

        var created = await _appService.GetFIPostingSettingsList(new PagedAndSortedResultRequestDto());
        var id = created.Items[0].Id;

        var editDto = await _appService.GetFIPostingSettingsForEdit(new EntityDto(id));
        editDto.EnableAutoWageAccountEntry.ShouldBeFalse();

        editDto.EnableAutoWageAccountEntry = true;
        await _appService.CreateOrEditFIPostingSettings(editDto);

        var updated = await _appService.GetFIPostingSettingsForEdit(new EntityDto(id));
        updated.EnableAutoWageAccountEntry.ShouldBeTrue();
    }

    [Fact]
    public async Task Should_Not_Allow_Delete_FIPostingSettings()
    {
        await _appService.CreateOrEditFIPostingSettings(new FIPostingSettingsEditDto { Id = 0 });
        var created = await _appService.GetFIPostingSettingsList(new PagedAndSortedResultRequestDto());
        var id = created.Items[0].Id;

        await Should.ThrowAsync<UserFriendlyException>(() =>
            _appService.DeleteFIPostingSettings(new EntityDto(id)));
    }
}
