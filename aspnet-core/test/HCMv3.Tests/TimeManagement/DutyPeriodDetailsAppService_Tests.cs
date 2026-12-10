using System;
using System.Linq;
using System.Threading.Tasks;
using Abp.UI;
using HCMv3.TimeManagement;
using HCMv3.TimeManagement.Dto;
using Shouldly;
using Xunit;

namespace HCMv3.Tests.TimeManagement;

// ReSharper disable once InconsistentNaming
public class DutyPeriodDetailsAppService_Tests : TimeManagementAppServiceTestBase
{
    private DutyPeriodDetailsAppService CreateAppService(bool enableRosterDuty = false)
    {
        return CreateService(() => new DutyPeriodDetailsAppService(
            FakeRepository.For<DutyPeriodDetail>(Context),
            RosterDutySettings.With(enableRosterDuty)));
    }

    private int _dutyId;

    /// <summary>A week row with all seven day duties filled, which is what the save requires.</summary>
    private CreateOrEditDutyPeriodDetailDto NewWeek(int dutyPeriodId, int week)
    {
        if (_dutyId == 0)
        {
            var duty = new Duty { TenantId = AbpSession.TenantId ?? 1, Code = "D", NameEn = "Day", NameAr = "Day" };
            Context.Duties.Add(duty);
            Context.SaveChanges();
            _dutyId = duty.Id;
        }

        return new CreateOrEditDutyPeriodDetailDto
        {
            DutyPeriodId = dutyPeriodId,
            Week = week,
            Day1DutyId = _dutyId,
            Day2DutyId = _dutyId,
            Day3DutyId = _dutyId,
            Day4DutyId = _dutyId,
            Day5DutyId = _dutyId,
            Day6DutyId = _dutyId,
            Day7DutyId = _dutyId
        };
    }

    private int CreateDutyPeriod(string code)
    {
        var entity = new DutyPeriod
        {
            TenantId = AbpSession.TenantId ?? 1,
            Code = code,
            NameEn = code,
            NameAr = code,
            StartDate = new DateTime(2026, 1, 1),
            EndDate = new DateTime(2026, 12, 31)
        };
        Context.DutyPeriods.Add(entity);
        Context.SaveChanges();
        return entity.Id;
    }

    [Fact]
    public async Task Should_Create_DutyPeriodDetail()
    {
        var dutyPeriodId = CreateDutyPeriod("DP1");
        var service = CreateAppService();

        await service.CreateOrEdit(NewWeek(dutyPeriodId, 1));

        var result = await service.GetAll(new GetAllDutyPeriodDetailsInput());
        result.TotalCount.ShouldBe(1);
        result.Items[0].Week.ShouldBe(1);
    }

    [Fact]
    public async Task Should_Throw_On_Duplicate_Week_For_Same_DutyPeriod()
    {
        var dutyPeriodId = CreateDutyPeriod("DP2");
        var service = CreateAppService();

        await service.CreateOrEdit(NewWeek(dutyPeriodId, 1));

        await Should.ThrowAsync<UserFriendlyException>(async () =>
            await service.CreateOrEdit(NewWeek(dutyPeriodId, 1)));
    }

    [Fact]
    public async Task Should_Throw_When_Week_Not_Greater_Than_Zero()
    {
        var dutyPeriodId = CreateDutyPeriod("DP3");
        var service = CreateAppService();

        await Should.ThrowAsync<UserFriendlyException>(async () =>
            await service.CreateOrEdit(NewWeek(dutyPeriodId, 0)));
    }

    [Fact]
    public async Task Should_Return_The_Day_Duty_Names_In_The_List()
    {
        var dutyPeriodId = CreateDutyPeriod("DP4");
        var service = CreateAppService();
        await service.CreateOrEdit(NewWeek(dutyPeriodId, 1));

        var row = (await service.GetAll(new GetAllDutyPeriodDetailsInput { DutyPeriodId = dutyPeriodId })).Items.Single();

        row.Day1DutyName.ShouldBe("Day");
        row.Day7DutyName.ShouldBe("Day");
    }

    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    [InlineData(7)]
    public async Task Should_Throw_When_A_Day_Duty_Is_Blank(int day)
    {
        var dutyPeriodId = CreateDutyPeriod("DP5");
        var service = CreateAppService();
        var dto = NewWeek(dutyPeriodId, 1);
        typeof(CreateOrEditDutyPeriodDetailDto).GetProperty("Day" + day + "DutyId").SetValue(dto, null);

        await Should.ThrowAsync<UserFriendlyException>(async () => await service.CreateOrEdit(dto));
    }

    [Fact]
    public async Task Should_Throw_When_A_New_Week_Leaves_A_Gap_And_Roster_Duty_Is_On()
    {
        var dutyPeriodId = CreateDutyPeriod("DP6");
        var service = CreateAppService(enableRosterDuty: true);
        await service.CreateOrEdit(NewWeek(dutyPeriodId, 1));

        await Should.ThrowAsync<UserFriendlyException>(async () => await service.CreateOrEdit(NewWeek(dutyPeriodId, 3)));
    }

    [Fact]
    public async Task Should_Allow_A_Gap_When_Roster_Duty_Is_Off()
    {
        var dutyPeriodId = CreateDutyPeriod("DP7");
        var service = CreateAppService();
        await service.CreateOrEdit(NewWeek(dutyPeriodId, 1));

        await service.CreateOrEdit(NewWeek(dutyPeriodId, 3));

        Context.DutyPeriodDetails.Count().ShouldBe(2);
    }

    [Fact]
    public async Task Should_Not_Delete_A_Middle_Week_When_Roster_Duty_Is_On()
    {
        var dutyPeriodId = CreateDutyPeriod("DP8");
        var service = CreateAppService(enableRosterDuty: true);
        await service.CreateOrEdit(NewWeek(dutyPeriodId, 1));
        await service.CreateOrEdit(NewWeek(dutyPeriodId, 2));
        var firstId = Context.DutyPeriodDetails.Single(d => d.Week == 1).Id;
        var lastId = Context.DutyPeriodDetails.Single(d => d.Week == 2).Id;

        await Should.ThrowAsync<UserFriendlyException>(async () => await service.Delete(new Abp.Application.Services.Dto.EntityDto(firstId)));

        await service.Delete(new Abp.Application.Services.Dto.EntityDto(lastId));
        Context.DutyPeriodDetails.Single().Week.ShouldBe(1);
    }
}
