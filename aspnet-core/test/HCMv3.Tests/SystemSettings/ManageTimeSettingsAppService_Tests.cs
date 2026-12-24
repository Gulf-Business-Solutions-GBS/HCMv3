using System;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Abp.Application.Services.Dto;
using Abp.UI;
using HCMv3.PayrollManagement;
using HCMv3.SystemSettings;
using HCMv3.SystemSettings.Dto;
using HCMv3.SystemSettings.Services;
using NSubstitute;
using Shouldly;
using Xunit;

namespace HCMv3.Tests.SystemSettings;

public class ManageTimeSettingsAppService_Tests : SystemSettingsAppServiceTestBase
{
    private readonly ManageTimeSettingsAppService _appService;
    private readonly ISysSettingsAccessor _settingsAccessor = Substitute.For<ISysSettingsAccessor>();

    public ManageTimeSettingsAppService_Tests()
    {
        _appService = CreateService(() => new ManageTimeSettingsAppService(
            FakeRepository.For<ManageTimeSettings>(Context),
            FakeRepository.For<AbsenceViolationRule>(Context),
            _settingsAccessor));
    }

    [Fact]
    public async Task Should_Create_TimeSettings()
    {
        await _appService.CreateOrEditTimeSettings(new TimeSettingsEditDto
        {
            Id = 0,
            EnableRosterDuty = true,
            ForfeitRule = ForfeitRule.Monthly,
            RosterPlannerFrequency = RosterPlannerFrequency.Weekly,
            FutureEvaluationInDays = 30,
            EarliestEvaluationDate = new DateTime(2024, 1, 1),
            AbsenceViolationEffectiveDate = new DateTime(2024, 6, 1),
            AbsenceViolationRuleId = 3
        });

        var list = await _appService.GetTimeSettingsList(new PagedAndSortedResultRequestDto());

        list.TotalCount.ShouldBe(1);
        list.Items[0].ForfeitRule.ShouldBe(ForfeitRule.Monthly);
        list.Items[0].RosterPlannerFrequency.ShouldBe(RosterPlannerFrequency.Weekly);
        list.Items[0].AbsenceViolationRuleId.ShouldBe(3);
        list.Items[0].FutureEvaluationInDays.ShouldBe(30);
    }

    /// <summary>
    /// Legacy <c>SysService.GetTimeSettings</c>: the first read creates the tenant's record, carrying the
    /// values it seeded from <c>SysTenantConfig</c>.
    /// </summary>
    [Fact]
    public async Task Should_Create_The_Record_On_First_List()
    {
        _settingsAccessor.GetTimeSettingsAsync().Returns(_ =>
        {
            var created = new ManageTimeSettings
            {
                TenantId = AbpSession.TenantId ?? 1,
                EnableRosterDuty = true,
                FutureEvaluationInDays = 7
            };
            Context.Add(created);
            Context.SaveChanges();
            return Task.FromResult(created);
        });

        var list = await _appService.GetTimeSettingsList(new PagedAndSortedResultRequestDto());

        list.TotalCount.ShouldBe(1);
        list.Items[0].EnableRosterDuty.ShouldBeTrue();
        list.Items[0].FutureEvaluationInDays.ShouldBe(7);
    }

    /// <summary>Legacy switched New off for every settings screen: a tenant has one record.</summary>
    [Fact]
    public async Task Should_Not_Allow_A_Second_TimeSettings_Record()
    {
        await _appService.CreateOrEditTimeSettings(new TimeSettingsEditDto { Id = 0 });

        await Should.ThrowAsync<UserFriendlyException>(() =>
            _appService.CreateOrEditTimeSettings(new TimeSettingsEditDto { Id = 0, FutureEvaluationInDays = 2 }));
    }

    [Fact]
    public async Task Should_Get_TimeSettings_ForEdit_And_Update()
    {
        await _appService.CreateOrEditTimeSettings(new TimeSettingsEditDto
        {
            Id = 0,
            EnableGeoFence = false
        });

        var created = await _appService.GetTimeSettingsList(new PagedAndSortedResultRequestDto());
        var id = created.Items[0].Id;

        var editDto = await _appService.GetTimeSettingsForEdit(new EntityDto(id));
        editDto.EnableGeoFence.ShouldBeFalse();

        editDto.EnableGeoFence = true;
        editDto.EnableTimeRegisterApproval = true;
        await _appService.CreateOrEditTimeSettings(editDto);

        var updated = await _appService.GetTimeSettingsForEdit(new EntityDto(id));
        updated.EnableGeoFence.ShouldBeTrue();
        updated.EnableTimeRegisterApproval.ShouldBeTrue();
    }

    /// <summary>The four roster planner settings legacy has and the port was missing.</summary>
    [Fact]
    public async Task Should_Save_The_Roster_Planner_Settings()
    {
        await _appService.CreateOrEditTimeSettings(new TimeSettingsEditDto
        {
            Id = 0,
            ReadonlyFiltersInRosterPlanner = true,
            HideDutyTimingsOnRosterPlanner = true,
            AllowBackdatedRosterChange = true,
            BackdatedRosterChangeDays = 14
        });

        var list = await _appService.GetTimeSettingsList(new PagedAndSortedResultRequestDto());
        var listed = list.Items[0];
        listed.ReadonlyFiltersInRosterPlanner.ShouldBeTrue();
        listed.HideDutyTimingsOnRosterPlanner.ShouldBeTrue();
        listed.AllowBackdatedRosterChange.ShouldBeTrue();
        listed.BackdatedRosterChangeDays.ShouldBe(14);

        var edit = await _appService.GetTimeSettingsForEdit(new EntityDto(listed.Id));
        edit.ReadonlyFiltersInRosterPlanner.ShouldBeTrue();
        edit.HideDutyTimingsOnRosterPlanner.ShouldBeTrue();
        edit.AllowBackdatedRosterChange.ShouldBeTrue();
        edit.BackdatedRosterChangeDays.ShouldBe(14);
    }

    /// <summary>
    /// Every field of the edit DTO survives a save and a re-read, so a field added to the DTO but left out
    /// of the mapping is caught here rather than on the screen.
    /// </summary>
    [Fact]
    public async Task Should_Round_Trip_Every_Field()
    {
        var input = new TimeSettingsEditDto { Id = 0 };
        var properties = typeof(TimeSettingsEditDto)
            .GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.Name != nameof(TimeSettingsEditDto.Id))
            .ToList();

        var number = 1;
        foreach (var property in properties)
        {
            property.SetValue(input, SampleValue(property.PropertyType, number++));
        }

        await _appService.CreateOrEditTimeSettings(input);

        var id = (await _appService.GetTimeSettingsList(new PagedAndSortedResultRequestDto())).Items[0].Id;
        var saved = await _appService.GetTimeSettingsForEdit(new EntityDto(id));

        foreach (var property in properties)
        {
            property.GetValue(saved).ShouldBe(property.GetValue(input), property.Name);
        }
    }

    /// <summary>Legacy lists the absence violation rule itself, not its id.</summary>
    [Fact]
    public async Task Should_List_The_Absence_Violation_Rule_Name()
    {
        var rule = new AbsenceViolationRule
        {
            TenantId = AbpSession.TenantId ?? 1,
            Code = "AVR1",
            NameEn = "Missing punch rule",
            NameAr = "Missing punch rule"
        };
        Context.Add(rule);
        await Context.SaveChangesAsync();

        await _appService.CreateOrEditTimeSettings(new TimeSettingsEditDto
        {
            Id = 0,
            AbsenceViolationRuleId = rule.Id
        });

        var list = await _appService.GetTimeSettingsList(new PagedAndSortedResultRequestDto());

        list.Items[0].AbsenceViolationRuleName.ShouldBe("Missing punch rule");
    }

    [Fact]
    public async Task Should_Return_Absence_Violation_Rules_For_Lookup_In_Name_Order()
    {
        Context.Add(new AbsenceViolationRule { TenantId = AbpSession.TenantId ?? 1, Code = "B", NameEn = "Zeta", NameAr = "Zeta" });
        Context.Add(new AbsenceViolationRule { TenantId = AbpSession.TenantId ?? 1, Code = "A", NameEn = "Alpha", NameAr = "Alpha" });
        await Context.SaveChangesAsync();

        var rules = await _appService.GetAbsenceViolationRulesForLookup();

        rules.Select(r => r.NameEn).ShouldBe(new[] { "Alpha", "Zeta" });
        rules[0].Code.ShouldBe("A");
    }

    [Fact]
    public async Task Should_Not_Allow_Delete_TimeSettings()
    {
        await _appService.CreateOrEditTimeSettings(new TimeSettingsEditDto { Id = 0 });
        var created = await _appService.GetTimeSettingsList(new PagedAndSortedResultRequestDto());
        var id = created.Items[0].Id;

        await Should.ThrowAsync<UserFriendlyException>(() =>
            _appService.DeleteTimeSettings(new EntityDto(id)));
    }

    private static object SampleValue(Type type, int number)
    {
        var underlying = Nullable.GetUnderlyingType(type) ?? type;

        if (underlying == typeof(bool))
        {
            return true;
        }

        if (underlying == typeof(int))
        {
            return number;
        }

        if (underlying == typeof(string))
        {
            return "value-" + number;
        }

        if (underlying == typeof(DateTime))
        {
            return new DateTime(2024, 1, 1).AddDays(number);
        }

        if (underlying.IsEnum)
        {
            var values = Enum.GetValues(underlying);
            return values.GetValue(values.Length - 1);
        }

        throw new NotSupportedException($"No sample value for {type.Name}");
    }
}
