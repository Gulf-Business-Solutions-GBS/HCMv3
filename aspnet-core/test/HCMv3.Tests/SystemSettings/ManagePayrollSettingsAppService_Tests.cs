using System;
using System.Threading.Tasks;
using Abp.Application.Services.Dto;
using Abp.UI;
using HCMv3.PersonnelAdministration;
using HCMv3.SystemSettings;
using HCMv3.SystemSettings.Dto;
using HCMv3.SystemSettings.Services;
using NSubstitute;
using Shouldly;
using Xunit;

namespace HCMv3.Tests.SystemSettings;

public class ManagePayrollSettingsAppService_Tests : SystemSettingsAppServiceTestBase
{
    private readonly ManagePayrollSettingsAppService _appService;
    private readonly ISysSettingsAccessor _settingsAccessor = Substitute.For<ISysSettingsAccessor>();

    public ManagePayrollSettingsAppService_Tests()
    {
        _appService = CreateService(() => new ManagePayrollSettingsAppService(
            FakeRepository.For<ManagePayrollSettings>(Context),
            _settingsAccessor));
    }

    /// <summary>Legacy <c>SysService.GetPayrollSettings</c>: the first read creates the tenant's record.</summary>
    [Fact]
    public async Task Should_Create_The_Record_On_First_List()
    {
        _settingsAccessor.GetPayrollSettingsAsync().Returns(_ =>
        {
            var created = new ManagePayrollSettings
            {
                TenantId = AbpSession.TenantId ?? 1,
                ClientId = "004",
                DefaultWorkingHours = 8,
                PayslipSignature = true,
                EnableBasicpayMoreThenFixedDays = true
            };
            Context.Add(created);
            Context.SaveChanges();
            return Task.FromResult(created);
        });

        var list = await _appService.GetPayrollSettingsList(new PagedAndSortedResultRequestDto());

        list.TotalCount.ShouldBe(1);
        list.Items[0].ClientId.ShouldBe("004");
        list.Items[0].DefaultWorkingHours.ShouldBe(8);
        list.Items[0].PayslipSignature.ShouldBeTrue();
    }

    /// <summary>Legacy switched New off for every settings screen: a tenant has one record.</summary>
    [Fact]
    public async Task Should_Not_Allow_A_Second_PayrollSettings_Record()
    {
        await _appService.CreateOrEditPayrollSettings(new PayrollSettingsEditDto { Id = 0 });

        await Should.ThrowAsync<UserFriendlyException>(() =>
            _appService.CreateOrEditPayrollSettings(new PayrollSettingsEditDto { Id = 0 }));

        var list = await _appService.GetPayrollSettingsList(new PagedAndSortedResultRequestDto());
        list.TotalCount.ShouldBe(1);
    }

    /// <summary>The legacy list view's columns reach the list.</summary>
    [Fact]
    public async Task Should_Return_The_Legacy_List_Columns()
    {
        await _appService.CreateOrEditPayrollSettings(new PayrollSettingsEditDto
        {
            Id = 0,
            RegularLeaveEncashOnBasicPayOnly = true,
            FnFLeaveEncashOnBasicPayOnly = true,
            ShowBillingTypeInPaymentScreen = true,
            AutoUpdateLoanRecoveryEndDate = true
        });

        var item = (await _appService.GetPayrollSettingsList(new PagedAndSortedResultRequestDto())).Items[0];

        item.RegularLeaveEncashOnBasicPayOnly.ShouldBeTrue();
        item.FnFLeaveEncashOnBasicPayOnly.ShouldBeTrue();
        item.ShowBillingTypeInPaymentScreen.ShouldBeTrue();
        item.AutoUpdateLoanRecoveryEndDate.ShouldBeTrue();
    }

    /// <summary>Client Id is read-only on the legacy screen: an update keeps the stored value.</summary>
    [Fact]
    public async Task Should_Keep_ClientId_On_Update()
    {
        await _appService.CreateOrEditPayrollSettings(new PayrollSettingsEditDto { Id = 0, ClientId = "CL-100" });
        var id = (await _appService.GetPayrollSettingsList(new PagedAndSortedResultRequestDto())).Items[0].Id;

        await _appService.CreateOrEditPayrollSettings(new PayrollSettingsEditDto { Id = id, ClientId = "CL-200" });

        (await _appService.GetPayrollSettingsForEdit(new EntityDto(id))).ClientId.ShouldBe("CL-100");
    }

    /// <summary>Every legacy field survives a save.</summary>
    [Fact]
    public async Task Should_Save_Every_Legacy_Field_On_Update()
    {
        await _appService.CreateOrEditPayrollSettings(new PayrollSettingsEditDto { Id = 0 });
        var id = (await _appService.GetPayrollSettingsList(new PagedAndSortedResultRequestDto())).Items[0].Id;

        var input = new PayrollSettingsEditDto { Id = id };
        foreach (var property in typeof(PayrollSettingsEditDto).GetProperties())
        {
            if (property.PropertyType == typeof(bool)) property.SetValue(input, true);
            else if (property.PropertyType == typeof(int) && property.Name != nameof(PayrollSettingsEditDto.Id)) property.SetValue(input, 7);
            else if (property.PropertyType == typeof(double)) property.SetValue(input, 7.5);
            else if (property.PropertyType == typeof(DateTime)) property.SetValue(input, new DateTime(2025, 1, 1));
        }

        input.DefaultLeavePaymentType = LeavePaymentType.PayInAdvance;
        input.OvertimeHoursBasis = OvertimeHoursBasis.DutyHours;
        input.SocialSecurityRateRule = SocialSecurityRateRule.ContractSalary;
        input.PickOffcyclePayment = PickOffcyclePayment.CurrentMonth;

        await _appService.CreateOrEditPayrollSettings(input);

        var saved = await _appService.GetPayrollSettingsForEdit(new EntityDto(id));
        foreach (var property in typeof(PayrollSettingsEditDto).GetProperties())
        {
            if (property.Name == nameof(PayrollSettingsEditDto.ClientId))
            {
                continue;
            }

            property.GetValue(saved).ShouldBe(property.GetValue(input), property.Name);
        }
    }

    [Fact]
    public async Task Should_Create_PayrollSettings()
    {
        await _appService.CreateOrEditPayrollSettings(new PayrollSettingsEditDto
        {
            Id = 0,
            ClientId = "CL-001",
            DefaultWorkingHours = 8,
            PayslipSignature = true,
            OvertimeHoursBasis = OvertimeHoursBasis.DutyHours,
            SocialSecurityRateRule = SocialSecurityRateRule.ContractSalary,
            PickOffcyclePayment = PickOffcyclePayment.CurrentMonth,
            DefaultLeavePaymentType = LeavePaymentType.PayInAdvance,
            Decimal6RoundingFrom = new DateTime(2024, 1, 1),
            IncludeSalaryIncProvDiffInSalRegEffDt = new DateTime(2024, 6, 1)
        });

        var list = await _appService.GetPayrollSettingsList(new PagedAndSortedResultRequestDto());

        list.TotalCount.ShouldBe(1);
        list.Items[0].ClientId.ShouldBe("CL-001");
        list.Items[0].DefaultWorkingHours.ShouldBe(8);
        list.Items[0].PayslipSignature.ShouldBeTrue();
    }

    [Fact]
    public async Task Should_Get_PayrollSettings_ForEdit_And_Update()
    {
        await _appService.CreateOrEditPayrollSettings(new PayrollSettingsEditDto
        {
            Id = 0,
            ClientId = "CL-100",
            OvertimeHoursBasis = OvertimeHoursBasis.FixedHours
        });

        var created = await _appService.GetPayrollSettingsList(new PagedAndSortedResultRequestDto());
        var id = created.Items[0].Id;

        var editDto = await _appService.GetPayrollSettingsForEdit(new EntityDto(id));
        editDto.ClientId.ShouldBe("CL-100");
        editDto.OvertimeHoursBasis.ShouldBe(OvertimeHoursBasis.FixedHours);

        editDto.OvertimeHoursBasis = OvertimeHoursBasis.DutyHours;
        editDto.AllowBankFileWithoutNetPay = true;
        await _appService.CreateOrEditPayrollSettings(editDto);

        var updated = await _appService.GetPayrollSettingsForEdit(new EntityDto(id));
        updated.OvertimeHoursBasis.ShouldBe(OvertimeHoursBasis.DutyHours);
        updated.AllowBankFileWithoutNetPay.ShouldBeTrue();
    }

    [Fact]
    public async Task Should_Not_Allow_Delete_PayrollSettings()
    {
        await _appService.CreateOrEditPayrollSettings(new PayrollSettingsEditDto { Id = 0 });
        var created = await _appService.GetPayrollSettingsList(new PagedAndSortedResultRequestDto());
        var id = created.Items[0].Id;

        await Should.ThrowAsync<UserFriendlyException>(() =>
            _appService.DeletePayrollSettings(new EntityDto(id)));
    }
}
