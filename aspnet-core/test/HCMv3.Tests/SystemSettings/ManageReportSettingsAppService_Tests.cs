using System;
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

public class ManageReportSettingsAppService_Tests : SystemSettingsAppServiceTestBase
{
    private readonly ManageReportSettingsAppService _appService;
    private readonly ISysSettingsAccessor _settingsAccessor = Substitute.For<ISysSettingsAccessor>();

    public ManageReportSettingsAppService_Tests()
    {
        _appService = CreateService(() => new ManageReportSettingsAppService(
            FakeRepository.For<ManageReportSettings>(Context),
            _settingsAccessor));
    }

    /// <summary>
    /// Legacy <c>SysService.GetReportSettings</c>: the first read creates the tenant's record, carrying the
    /// payslip values it seeded from <c>SysTenantConfig</c>.
    /// </summary>
    [Fact]
    public async Task Should_Create_The_Record_On_First_List()
    {
        _settingsAccessor.GetReportSettingsAsync().Returns(_ =>
        {
            var created = new ManageReportSettings
            {
                TenantId = AbpSession.TenantId ?? 1,
                ShowSubordinatesPayslip = true,
                ShowPayslipOnDay = 5
            };
            Context.Add(created);
            Context.SaveChanges();
            return Task.FromResult(created);
        });

        var list = await _appService.GetReportSettingsList(new PagedAndSortedResultRequestDto());

        list.TotalCount.ShouldBe(1);
        list.Items[0].ShowSubordinatesPayslip.ShouldBeTrue();
        list.Items[0].ShowPayslipOnDay.ShouldBe(5);
    }

    /// <summary>Legacy switched New off for every settings screen: a tenant has one record.</summary>
    [Fact]
    public async Task Should_Not_Allow_A_Second_ReportSettings_Record()
    {
        await _appService.CreateOrEditReportSettings(new ReportSettingsEditDto { Id = 0 });

        await Should.ThrowAsync<UserFriendlyException>(() =>
            _appService.CreateOrEditReportSettings(new ReportSettingsEditDto { Id = 0, DecimalInReports = 2 }));
    }

    /// <summary>Every one of the twelve legacy fields survives a save and a re-read.</summary>
    [Fact]
    public async Task Should_Round_Trip_Every_Field()
    {
        await _appService.CreateOrEditReportSettings(new ReportSettingsEditDto
        {
            Id = 0,
            ShowSubordinatesPayslip = true,
            ExportGridReportWithHeader = true,
            ExportGridReportWithFooter = true,
            ShowPayslipOnDay = 25,
            ShowPayslipFromDate = new DateTime(2024, 6, 1),
            DecimalInReports = 2,
            ShowPeriodInPayrollSheet = true,
            ShowPeriodInLeaveProvision = true,
            ShowPeriodInIndemnityProvision = true,
            PeriodMonthLimitInPayrollSheet = 12,
            PeriodMonthLimitInLeaveProvision = 6,
            PeriodMonthLimitInIndemnityProvision = 3
        });

        var id = (await _appService.GetReportSettingsList(new PagedAndSortedResultRequestDto())).Items[0].Id;
        var saved = await _appService.GetReportSettingsForEdit(new EntityDto(id));

        saved.ShowSubordinatesPayslip.ShouldBeTrue();
        saved.ExportGridReportWithHeader.ShouldBeTrue();
        saved.ExportGridReportWithFooter.ShouldBeTrue();
        saved.ShowPayslipOnDay.ShouldBe(25);
        saved.ShowPayslipFromDate.ShouldBe(new DateTime(2024, 6, 1));
        saved.DecimalInReports.ShouldBe(2);
        saved.ShowPeriodInPayrollSheet.ShouldBeTrue();
        saved.ShowPeriodInLeaveProvision.ShouldBeTrue();
        saved.ShowPeriodInIndemnityProvision.ShouldBeTrue();
        saved.PeriodMonthLimitInPayrollSheet.ShouldBe(12);
        saved.PeriodMonthLimitInLeaveProvision.ShouldBe(6);
        saved.PeriodMonthLimitInIndemnityProvision.ShouldBe(3);
    }

    [Fact]
    public async Task Should_Create_ReportSettings()
    {
        await _appService.CreateOrEditReportSettings(new ReportSettingsEditDto
        {
            Id = 0,
            ShowSubordinatesPayslip = true,
            DecimalInReports = 2,
            ShowPayslipFromDate = new DateTime(2024, 1, 1),
            PeriodMonthLimitInPayrollSheet = 12
        });

        var list = await _appService.GetReportSettingsList(new PagedAndSortedResultRequestDto());

        list.TotalCount.ShouldBe(1);
        list.Items[0].DecimalInReports.ShouldBe(2);
        list.Items[0].PeriodMonthLimitInPayrollSheet.ShouldBe(12);
    }

    [Fact]
    public async Task Should_Get_ReportSettings_ForEdit_And_Update()
    {
        await _appService.CreateOrEditReportSettings(new ReportSettingsEditDto
        {
            Id = 0,
            DecimalInReports = 1
        });

        var created = await _appService.GetReportSettingsList(new PagedAndSortedResultRequestDto());
        var id = created.Items[0].Id;

        var editDto = await _appService.GetReportSettingsForEdit(new EntityDto(id));
        editDto.DecimalInReports.ShouldBe(1);

        editDto.DecimalInReports = 3;
        editDto.ShowPeriodInLeaveProvision = true;
        await _appService.CreateOrEditReportSettings(editDto);

        var updated = await _appService.GetReportSettingsForEdit(new EntityDto(id));
        updated.DecimalInReports.ShouldBe(3);
        updated.ShowPeriodInLeaveProvision.ShouldBeTrue();
    }

    [Fact]
    public async Task Should_Not_Allow_Delete_ReportSettings()
    {
        await _appService.CreateOrEditReportSettings(new ReportSettingsEditDto { Id = 0 });
        var created = await _appService.GetReportSettingsList(new PagedAndSortedResultRequestDto());
        var id = created.Items[0].Id;

        await Should.ThrowAsync<UserFriendlyException>(() =>
            _appService.DeleteReportSettings(new EntityDto(id)));
    }
}
