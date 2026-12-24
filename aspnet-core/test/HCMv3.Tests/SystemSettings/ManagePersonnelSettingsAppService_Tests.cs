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

public class ManagePersonnelSettingsAppService_Tests : SystemSettingsAppServiceTestBase
{
    private readonly ManagePersonnelSettingsAppService _appService;
    private readonly ISysSettingsAccessor _settingsAccessor = Substitute.For<ISysSettingsAccessor>();

    public ManagePersonnelSettingsAppService_Tests()
    {
        _appService = CreateService(() => new ManagePersonnelSettingsAppService(
            FakeRepository.For<ManagePersonnelSettings>(Context),
            _settingsAccessor));
    }

    /// <summary>Legacy <c>SysService.GetPersonnelSettings</c>: the first read creates the tenant's record.</summary>
    [Fact]
    public async Task Should_Create_The_Record_On_First_List()
    {
        _settingsAccessor.GetPersonnelSettingsAsync().Returns(_ =>
        {
            var created = new ManagePersonnelSettings
            {
                TenantId = AbpSession.TenantId ?? 1,
                EnableSponsorGovtJobTitleQuota = false
            };
            Context.Add(created);
            Context.SaveChanges();
            return Task.FromResult(created);
        });

        var list = await _appService.GetPersonnelSettingsList(new PagedAndSortedResultRequestDto());

        list.TotalCount.ShouldBe(1);
        list.Items[0].EnableSponsorGovtJobTitleQuota.ShouldBeFalse();
        list.Items[0].ProbationDaysCalculation.ShouldBe(ProbationDaysCalculation.CalendarDays);
    }

    /// <summary>Legacy switched New off for every settings screen: a tenant has one record.</summary>
    [Fact]
    public async Task Should_Not_Allow_A_Second_PersonnelSettings_Record()
    {
        await _appService.CreateOrEditPersonnelSettings(new PersonnelSettingsEditDto { Id = 0 });

        await Should.ThrowAsync<UserFriendlyException>(() =>
            _appService.CreateOrEditPersonnelSettings(new PersonnelSettingsEditDto { Id = 0, MaxPhotoSize = 300 }));
    }

    [Fact]
    public async Task Should_Save_All_Four_Fields()
    {
        await _appService.CreateOrEditPersonnelSettings(new PersonnelSettingsEditDto
        {
            Id = 0,
            EnableSponsorGovtJobTitleQuota = true,
            MaxPhotoSize = 250,
            ProbationDaysCalculation = ProbationDaysCalculation.WorkingDays,
            AutoWageAssignOnHire = true
        });

        var list = await _appService.GetPersonnelSettingsList(new PagedAndSortedResultRequestDto());
        var saved = await _appService.GetPersonnelSettingsForEdit(new EntityDto(list.Items[0].Id));

        saved.EnableSponsorGovtJobTitleQuota.ShouldBeTrue();
        saved.MaxPhotoSize.ShouldBe(250);
        saved.ProbationDaysCalculation.ShouldBe(ProbationDaysCalculation.WorkingDays);
        saved.AutoWageAssignOnHire.ShouldBeTrue();
    }

    [Fact]
    public async Task Should_Create_PersonnelSettings()
    {
        await _appService.CreateOrEditPersonnelSettings(new PersonnelSettingsEditDto
        {
            Id = 0,
            EnableSponsorGovtJobTitleQuota = true,
            MaxPhotoSize = 500,
            ProbationDaysCalculation = ProbationDaysCalculation.WorkingDays,
            AutoWageAssignOnHire = true
        });

        var list = await _appService.GetPersonnelSettingsList(new PagedAndSortedResultRequestDto());

        list.TotalCount.ShouldBe(1);
        list.Items[0].MaxPhotoSize.ShouldBe(500);
        list.Items[0].ProbationDaysCalculation.ShouldBe(ProbationDaysCalculation.WorkingDays);
    }

    [Fact]
    public async Task Should_Get_PersonnelSettings_ForEdit_And_Update()
    {
        await _appService.CreateOrEditPersonnelSettings(new PersonnelSettingsEditDto
        {
            Id = 0,
            MaxPhotoSize = 100
        });

        var created = await _appService.GetPersonnelSettingsList(new PagedAndSortedResultRequestDto());
        var id = created.Items[0].Id;

        var editDto = await _appService.GetPersonnelSettingsForEdit(new EntityDto(id));
        editDto.MaxPhotoSize.ShouldBe(100);

        editDto.MaxPhotoSize = 200;
        editDto.AutoWageAssignOnHire = true;
        await _appService.CreateOrEditPersonnelSettings(editDto);

        var updated = await _appService.GetPersonnelSettingsForEdit(new EntityDto(id));
        updated.MaxPhotoSize.ShouldBe(200);
        updated.AutoWageAssignOnHire.ShouldBeTrue();
    }

    [Fact]
    public async Task Should_Not_Allow_Delete_PersonnelSettings()
    {
        await _appService.CreateOrEditPersonnelSettings(new PersonnelSettingsEditDto { Id = 0 });
        var created = await _appService.GetPersonnelSettingsList(new PagedAndSortedResultRequestDto());
        var id = created.Items[0].Id;

        await Should.ThrowAsync<UserFriendlyException>(() =>
            _appService.DeletePersonnelSettings(new EntityDto(id)));
    }
}
