using System.Threading.Tasks;
using Abp.Application.Services.Dto;
using Abp.UI;
using HCMv3.OrganizationManagement;
using HCMv3.SystemSettings;
using HCMv3.SystemSettings.Dto;
using HCMv3.SystemSettings.Services;
using NSubstitute;
using Shouldly;
using Xunit;

namespace HCMv3.Tests.SystemSettings;

public class ManageWorkflowSettingsAppService_Tests : SystemSettingsAppServiceTestBase
{
    private readonly ManageWorkflowSettingsAppService _appService;
    private readonly ISysSettingsAccessor _settingsAccessor = Substitute.For<ISysSettingsAccessor>();

    public ManageWorkflowSettingsAppService_Tests()
    {
        _appService = CreateService(() => new ManageWorkflowSettingsAppService(
            FakeRepository.For<ManageWorkflowSettings>(Context),
            FakeRepository.For<OrganizationUnitType>(Context),
            _settingsAccessor));
    }

    /// <summary>Legacy <c>SysService.GetWorkflowSettings</c>: the first read creates the tenant's record.</summary>
    [Fact]
    public async Task Should_Create_The_Record_On_First_List()
    {
        _settingsAccessor.GetWorkflowSettingsAsync().Returns(_ =>
        {
            var created = new ManageWorkflowSettings
            {
                TenantId = AbpSession.TenantId ?? 1,
                EnableWorkflowGroup = true
            };
            Context.Add(created);
            Context.SaveChanges();
            return Task.FromResult(created);
        });

        var list = await _appService.GetWorkflowSettingsList(new PagedAndSortedResultRequestDto());

        list.TotalCount.ShouldBe(1);
        list.Items[0].EnableWorkflowGroup.ShouldBeTrue();
    }

    /// <summary>Legacy switched New off for every settings screen: a tenant has one record.</summary>
    [Fact]
    public async Task Should_Not_Allow_A_Second_WorkflowSettings_Record()
    {
        await _appService.CreateOrEditWorkflowSettings(new WorkflowSettingsEditDto { Id = 0 });

        await Should.ThrowAsync<UserFriendlyException>(() =>
            _appService.CreateOrEditWorkflowSettings(
                new WorkflowSettingsEditDto { Id = 0, EnableWorkflowGroup = true }));
    }

    [Fact]
    public async Task Should_Create_WorkflowSettings()
    {
        await _appService.CreateOrEditWorkflowSettings(new WorkflowSettingsEditDto
        {
            Id = 0,
            EnableWorkflowGroup = true,
            OvertimeRequestModificationStep = 2,
            DelegateEmployeeListByOrganizationUnitTypeId = 5
        });

        var list = await _appService.GetWorkflowSettingsList(new PagedAndSortedResultRequestDto());

        list.TotalCount.ShouldBe(1);
        list.Items[0].EnableWorkflowGroup.ShouldBeTrue();
        list.Items[0].OvertimeRequestModificationStep.ShouldBe(2);
        list.Items[0].DelegateEmployeeListByOrganizationUnitTypeId.ShouldBe(5);
    }

    [Fact]
    public async Task Should_Get_WorkflowSettings_ForEdit_And_Update()
    {
        await _appService.CreateOrEditWorkflowSettings(new WorkflowSettingsEditDto
        {
            Id = 0,
            DynamicWorkflowSteps = false
        });

        var created = await _appService.GetWorkflowSettingsList(new PagedAndSortedResultRequestDto());
        var id = created.Items[0].Id;

        var editDto = await _appService.GetWorkflowSettingsForEdit(new EntityDto(id));
        editDto.DynamicWorkflowSteps.ShouldBeFalse();

        editDto.DynamicWorkflowSteps = true;
        editDto.SendBackToCreator = true;
        await _appService.CreateOrEditWorkflowSettings(editDto);

        var updated = await _appService.GetWorkflowSettingsForEdit(new EntityDto(id));
        updated.DynamicWorkflowSteps.ShouldBeTrue();
        updated.SendBackToCreator.ShouldBeTrue();
    }

    /// <summary>The three legacy fields the screen did not carry before: they must survive a save and a read.</summary>
    [Fact]
    public async Task Should_Save_SkipIfSameApprover_And_The_Skip_Punch_Limits()
    {
        await _appService.CreateOrEditWorkflowSettings(new WorkflowSettingsEditDto { Id = 0 });
        var id = (await _appService.GetWorkflowSettingsList(new PagedAndSortedResultRequestDto())).Items[0].Id;

        var editDto = await _appService.GetWorkflowSettingsForEdit(new EntityDto(id));
        editDto.SkipIfSameApprover.ShouldBeFalse();
        editDto.SkipPunchNoOfTimesPerMonth.ShouldBe(0);
        editDto.SkipPunchAllowBackDatedDays.ShouldBe(0);

        editDto.SkipIfSameApprover = true;
        editDto.SkipPunchNoOfTimesPerMonth = 3;
        editDto.SkipPunchAllowBackDatedDays = 7;
        await _appService.CreateOrEditWorkflowSettings(editDto);

        var updated = await _appService.GetWorkflowSettingsForEdit(new EntityDto(id));
        updated.SkipIfSameApprover.ShouldBeTrue();
        updated.SkipPunchNoOfTimesPerMonth.ShouldBe(3);
        updated.SkipPunchAllowBackDatedDays.ShouldBe(7);

        var listed = (await _appService.GetWorkflowSettingsList(new PagedAndSortedResultRequestDto())).Items[0];
        listed.SkipIfSameApprover.ShouldBeTrue();
        listed.SkipPunchNoOfTimesPerMonth.ShouldBe(3);
        listed.SkipPunchAllowBackDatedDays.ShouldBe(7);
    }

    /// <summary>Legacy shows "Delegate Employee List By" as a lookup of the organization unit types.</summary>
    [Fact]
    public async Task Should_List_The_Organization_Unit_Types_For_The_Lookup_In_Level_Order()
    {
        Context.Add(new OrganizationUnitType
        {
            TenantId = AbpSession.TenantId ?? 1,
            Code = OrganizationUnitType.Level2Code,
            NameEn = "Department",
            NameAr = "قسم"
        });
        Context.Add(new OrganizationUnitType
        {
            TenantId = AbpSession.TenantId ?? 1,
            Code = OrganizationUnitType.Level1Code,
            NameEn = "Division",
            NameAr = "إدارة"
        });
        Context.SaveChanges();

        var lookup = await _appService.GetOrganizationUnitTypesForLookup();

        lookup.Count.ShouldBe(2);
        lookup[0].NameEn.ShouldBe("Division");
        lookup[1].NameEn.ShouldBe("Department");
        lookup[1].NameAr.ShouldBe("قسم");
    }

    [Fact]
    public async Task Should_Not_Allow_Delete_WorkflowSettings()
    {
        await _appService.CreateOrEditWorkflowSettings(new WorkflowSettingsEditDto { Id = 0 });
        var created = await _appService.GetWorkflowSettingsList(new PagedAndSortedResultRequestDto());
        var id = created.Items[0].Id;

        await Should.ThrowAsync<UserFriendlyException>(() =>
            _appService.DeleteWorkflowSettings(new EntityDto(id)));
    }
}
