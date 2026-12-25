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

public class ManageSelfServiceSettingsAppService_Tests : SystemSettingsAppServiceTestBase
{
    private readonly ManageSelfServiceSettingsAppService _appService;
    private readonly ISysSettingsAccessor _settingsAccessor = Substitute.For<ISysSettingsAccessor>();

    public ManageSelfServiceSettingsAppService_Tests()
    {
        _appService = CreateService(() => new ManageSelfServiceSettingsAppService(
            FakeRepository.For<ManageSelfServiceSettings>(Context),
            _settingsAccessor));
    }

    /// <summary>Legacy <c>SysService.GetSelfServiceSettings</c>: the first read creates the tenant's record.</summary>
    [Fact]
    public async Task Should_Create_The_Record_On_First_List()
    {
        _settingsAccessor.GetSelfServiceSettingsAsync().Returns(_ =>
        {
            var created = new ManageSelfServiceSettings
            {
                TenantId = AbpSession.TenantId ?? 1,
                EmailNotification = true
            };
            Context.Add(created);
            Context.SaveChanges();
            return Task.FromResult(created);
        });

        var list = await _appService.GetSelfServiceSettingsList(new PagedAndSortedResultRequestDto());

        list.TotalCount.ShouldBe(1);
        list.Items[0].EmailNotification.ShouldBeTrue();
    }

    /// <summary>Legacy switched New off for every settings screen: a tenant has one record.</summary>
    [Fact]
    public async Task Should_Not_Allow_A_Second_SelfServiceSettings_Record()
    {
        await _appService.CreateOrEditSelfServiceSettings(new SelfServiceSettingsEditDto { Id = 0 });

        await Should.ThrowAsync<UserFriendlyException>(() =>
            _appService.CreateOrEditSelfServiceSettings(
                new SelfServiceSettingsEditDto { Id = 0, EmailNotification = true }));
    }

    /// <summary>Every field on the three legacy tabs must survive a save, an edit read and a list read.</summary>
    [Fact]
    public async Task Should_Save_Every_Field_Of_The_Three_Tabs()
    {
        await _appService.CreateOrEditSelfServiceSettings(new SelfServiceSettingsEditDto { Id = 0 });
        var id = (await _appService.GetSelfServiceSettingsList(new PagedAndSortedResultRequestDto())).Items[0].Id;

        var editDto = await _appService.GetSelfServiceSettingsForEdit(new EntityDto(id));
        editDto.DefaultLoginPage = "Login";
        editDto.RedirectAfterWFApproval = RedirectAfterWFApproval.Dashboard;
        editDto.EmailNotification = true;
        editDto.CaptchaKey = "key";
        editDto.AllowGeolocationSelfie = true;
        editDto.AllowPunchOutsideRange = true;
        editDto.AutoLogoutAfterPunch = true;
        editDto.HideGeolocationInfo = true;
        editDto.HideGeolocationPunchInfo = true;
        editDto.ShowLeaveInfo = true;
        editDto.ShowEmployeeInfo = true;
        editDto.ShowCurrentLeaveBalance = true;
        editDto.ShowUpdatedLeaveBalance = true;
        editDto.ShowPaymentDate = true;
        editDto.IsAttachmentAllowed = true;
        editDto.IsAdditionalUnpaidLeaveAllowed = true;
        editDto.EnablePayWithPayroll = true;
        editDto.EnablePayInAdvance = true;
        editDto.IsPassportWithdrawalRequired = true;
        editDto.PassportWithdrawalSubmissionStep = 2;
        editDto.IsWithdrawalReasonMandatory = true;
        await _appService.CreateOrEditSelfServiceSettings(editDto);

        var updated = await _appService.GetSelfServiceSettingsForEdit(new EntityDto(id));
        var listed = (await _appService.GetSelfServiceSettingsList(new PagedAndSortedResultRequestDto())).Items[0];

        updated.DefaultLoginPage.ShouldBe("Login");
        updated.RedirectAfterWFApproval.ShouldBe(RedirectAfterWFApproval.Dashboard);
        updated.EmailNotification.ShouldBeTrue();
        updated.CaptchaKey.ShouldBe("key");
        updated.AllowGeolocationSelfie.ShouldBeTrue();
        updated.AllowPunchOutsideRange.ShouldBeTrue();
        updated.AutoLogoutAfterPunch.ShouldBeTrue();
        updated.HideGeolocationInfo.ShouldBeTrue();
        updated.HideGeolocationPunchInfo.ShouldBeTrue();
        updated.ShowLeaveInfo.ShouldBeTrue();
        updated.ShowEmployeeInfo.ShouldBeTrue();
        updated.ShowCurrentLeaveBalance.ShouldBeTrue();
        updated.ShowUpdatedLeaveBalance.ShouldBeTrue();
        updated.ShowPaymentDate.ShouldBeTrue();
        updated.IsAttachmentAllowed.ShouldBeTrue();
        updated.IsAdditionalUnpaidLeaveAllowed.ShouldBeTrue();
        updated.EnablePayWithPayroll.ShouldBeTrue();
        updated.EnablePayInAdvance.ShouldBeTrue();
        updated.IsPassportWithdrawalRequired.ShouldBeTrue();
        updated.PassportWithdrawalSubmissionStep.ShouldBe(2);
        updated.IsWithdrawalReasonMandatory.ShouldBeTrue();

        listed.DefaultLoginPage.ShouldBe("Login");
        listed.RedirectAfterWFApproval.ShouldBe(RedirectAfterWFApproval.Dashboard);
        listed.EmailNotification.ShouldBeTrue();
        listed.CaptchaKey.ShouldBe("key");
        listed.AllowGeolocationSelfie.ShouldBeTrue();
        listed.AllowPunchOutsideRange.ShouldBeTrue();
        listed.AutoLogoutAfterPunch.ShouldBeTrue();
        listed.HideGeolocationInfo.ShouldBeTrue();
        listed.HideGeolocationPunchInfo.ShouldBeTrue();
        listed.PassportWithdrawalSubmissionStep.ShouldBe(2);
    }

    [Fact]
    public async Task Should_Create_SelfServiceSettings()
    {
        await _appService.CreateOrEditSelfServiceSettings(new SelfServiceSettingsEditDto
        {
            Id = 0,
            RedirectAfterWFApproval = RedirectAfterWFApproval.Dashboard,
            AllowGeolocationSelfie = true,
            CaptchaKey = "abc"
        });

        var list = await _appService.GetSelfServiceSettingsList(new PagedAndSortedResultRequestDto());

        list.TotalCount.ShouldBe(1);
        list.Items[0].RedirectAfterWFApproval.ShouldBe(RedirectAfterWFApproval.Dashboard);
        list.Items[0].CaptchaKey.ShouldBe("abc");
    }

    [Fact]
    public async Task Should_Get_SelfServiceSettings_ForEdit_And_Update()
    {
        await _appService.CreateOrEditSelfServiceSettings(new SelfServiceSettingsEditDto
        {
            Id = 0,
            RedirectAfterWFApproval = RedirectAfterWFApproval.Default
        });

        var created = await _appService.GetSelfServiceSettingsList(new PagedAndSortedResultRequestDto());
        var id = created.Items[0].Id;

        var editDto = await _appService.GetSelfServiceSettingsForEdit(new EntityDto(id));
        editDto.RedirectAfterWFApproval.ShouldBe(RedirectAfterWFApproval.Default);

        editDto.RedirectAfterWFApproval = RedirectAfterWFApproval.ListView;
        editDto.IsPassportWithdrawalRequired = true;
        await _appService.CreateOrEditSelfServiceSettings(editDto);

        var updated = await _appService.GetSelfServiceSettingsForEdit(new EntityDto(id));
        updated.RedirectAfterWFApproval.ShouldBe(RedirectAfterWFApproval.ListView);
        updated.IsPassportWithdrawalRequired.ShouldBeTrue();
    }

    [Fact]
    public async Task Should_Not_Allow_Delete_SelfServiceSettings()
    {
        await _appService.CreateOrEditSelfServiceSettings(new SelfServiceSettingsEditDto { Id = 0 });
        var created = await _appService.GetSelfServiceSettingsList(new PagedAndSortedResultRequestDto());
        var id = created.Items[0].Id;

        await Should.ThrowAsync<UserFriendlyException>(() =>
            _appService.DeleteSelfServiceSettings(new EntityDto(id)));
    }
}
