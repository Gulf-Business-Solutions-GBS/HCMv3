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

public class ManageSecuritySettingsAppService_Tests : SystemSettingsAppServiceTestBase
{
    private readonly ManageSecuritySettingsAppService _appService;
    private readonly ISysSettingsAccessor _settingsAccessor = Substitute.For<ISysSettingsAccessor>();

    public ManageSecuritySettingsAppService_Tests()
    {
        _appService = CreateService(() => new ManageSecuritySettingsAppService(
            FakeRepository.For<ManageSecuritySettings>(Context),
            _settingsAccessor));
    }

    /// <summary>Legacy <c>SysService.GetSecuritySettings</c>: the first read creates the tenant's record.</summary>
    [Fact]
    public async Task Should_Create_The_Record_On_First_List()
    {
        _settingsAccessor.GetSecuritySettingsAsync().Returns(_ =>
        {
            var created = new ManageSecuritySettings
            {
                TenantId = AbpSession.TenantId ?? 1,
                EnableRowLevelSecurity = true
            };
            Context.Add(created);
            Context.SaveChanges();
            return Task.FromResult(created);
        });

        var list = await _appService.GetSecuritySettingsList(new PagedAndSortedResultRequestDto());

        list.TotalCount.ShouldBe(1);
        list.Items[0].EnableRowLevelSecurity.ShouldBeTrue();
    }

    /// <summary>Legacy switched New off for every settings screen: a tenant has one record.</summary>
    [Fact]
    public async Task Should_Not_Allow_A_Second_SecuritySettings_Record()
    {
        await _appService.CreateOrEditSecuritySettings(new ManageSecuritySettingsEditDto { Id = 0 });

        await Should.ThrowAsync<UserFriendlyException>(() =>
            _appService.CreateOrEditSecuritySettings(
                new ManageSecuritySettingsEditDto { Id = 0, EnableRowLevelSecurity = true }));
    }

    /// <summary>Every one of the nine legacy switches must survive a save, an edit read and a list read.</summary>
    [Fact]
    public async Task Should_Save_Every_Switch()
    {
        await _appService.CreateOrEditSecuritySettings(new ManageSecuritySettingsEditDto { Id = 0 });
        var id = (await _appService.GetSecuritySettingsList(new PagedAndSortedResultRequestDto())).Items[0].Id;

        var editDto = await _appService.GetSecuritySettingsForEdit(new EntityDto(id));
        editDto.EnableRowLevelSecurity = true;
        editDto.EnableAuditLogInTimeEngine = true;
        editDto.EnableAuditLogInPayrollEngine = true;
        editDto.EnableAuditLogInProjectCostEngine = true;
        editDto.EnableAuditLogInCostEngine = true;
        editDto.EnableAuditLogInGridReport = true;
        editDto.EnableAuditLogInPrintReport = true;
        editDto.EnableReportExportPwd = true;
        editDto.EnableLicenseCheck = true;
        await _appService.CreateOrEditSecuritySettings(editDto);

        var updated = await _appService.GetSecuritySettingsForEdit(new EntityDto(id));
        var listed = (await _appService.GetSecuritySettingsList(new PagedAndSortedResultRequestDto())).Items[0];

        updated.EnableRowLevelSecurity.ShouldBeTrue();
        updated.EnableAuditLogInTimeEngine.ShouldBeTrue();
        updated.EnableAuditLogInPayrollEngine.ShouldBeTrue();
        updated.EnableAuditLogInProjectCostEngine.ShouldBeTrue();
        updated.EnableAuditLogInCostEngine.ShouldBeTrue();
        updated.EnableAuditLogInGridReport.ShouldBeTrue();
        updated.EnableAuditLogInPrintReport.ShouldBeTrue();
        updated.EnableReportExportPwd.ShouldBeTrue();
        updated.EnableLicenseCheck.ShouldBeTrue();

        listed.EnableRowLevelSecurity.ShouldBeTrue();
        listed.EnableAuditLogInTimeEngine.ShouldBeTrue();
        listed.EnableAuditLogInPayrollEngine.ShouldBeTrue();
        listed.EnableAuditLogInProjectCostEngine.ShouldBeTrue();
        listed.EnableAuditLogInCostEngine.ShouldBeTrue();
        listed.EnableAuditLogInGridReport.ShouldBeTrue();
        listed.EnableAuditLogInPrintReport.ShouldBeTrue();
        listed.EnableReportExportPwd.ShouldBeTrue();
        listed.EnableLicenseCheck.ShouldBeTrue();
    }

    /// <summary>One switch must not leak into another: only the one that was set comes back on.</summary>
    [Fact]
    public async Task Should_Keep_Switches_Independent()
    {
        await _appService.CreateOrEditSecuritySettings(new ManageSecuritySettingsEditDto
        {
            Id = 0,
            EnableLicenseCheck = true
        });

        var listed = (await _appService.GetSecuritySettingsList(new PagedAndSortedResultRequestDto())).Items[0];

        listed.EnableLicenseCheck.ShouldBeTrue();
        listed.EnableRowLevelSecurity.ShouldBeFalse();
        listed.EnableAuditLogInTimeEngine.ShouldBeFalse();
        listed.EnableAuditLogInPayrollEngine.ShouldBeFalse();
        listed.EnableAuditLogInProjectCostEngine.ShouldBeFalse();
        listed.EnableAuditLogInCostEngine.ShouldBeFalse();
        listed.EnableAuditLogInGridReport.ShouldBeFalse();
        listed.EnableAuditLogInPrintReport.ShouldBeFalse();
        listed.EnableReportExportPwd.ShouldBeFalse();
    }

    [Fact]
    public async Task Should_Get_SecuritySettings_ForEdit_And_Update()
    {
        await _appService.CreateOrEditSecuritySettings(new ManageSecuritySettingsEditDto
        {
            Id = 0,
            EnableReportExportPwd = false
        });

        var created = await _appService.GetSecuritySettingsList(new PagedAndSortedResultRequestDto());
        var id = created.Items[0].Id;

        var editDto = await _appService.GetSecuritySettingsForEdit(new EntityDto(id));
        editDto.EnableReportExportPwd.ShouldBeFalse();

        editDto.EnableReportExportPwd = true;
        await _appService.CreateOrEditSecuritySettings(editDto);

        var updated = await _appService.GetSecuritySettingsForEdit(new EntityDto(id));
        updated.EnableReportExportPwd.ShouldBeTrue();
    }

    [Fact]
    public async Task Should_Not_Allow_Delete_SecuritySettings()
    {
        await _appService.CreateOrEditSecuritySettings(new ManageSecuritySettingsEditDto { Id = 0 });
        var created = await _appService.GetSecuritySettingsList(new PagedAndSortedResultRequestDto());
        var id = created.Items[0].Id;

        await Should.ThrowAsync<UserFriendlyException>(() =>
            _appService.DeleteSecuritySettings(new EntityDto(id)));
    }
}
