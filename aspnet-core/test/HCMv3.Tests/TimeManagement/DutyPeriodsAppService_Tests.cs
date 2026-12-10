using System;
using System.Linq;
using System.Threading.Tasks;
using Abp.Application.Services.Dto;
using Abp.UI;
using HCMv3.TimeManagement;
using HCMv3.TimeManagement.Dto;
using Shouldly;
using Xunit;

namespace HCMv3.Tests.TimeManagement;

// ReSharper disable once InconsistentNaming
public class DutyPeriodsAppService_Tests : TimeManagementAppServiceTestBase
{
    private DutyPeriodsAppService CreateAppService(bool enableRosterDuty = false)
    {
        return CreateService(() => new DutyPeriodsAppService(
            FakeRepository.For<DutyPeriod>(Context),
            FakeRepository.For<DutyPeriodDetail>(Context),
            FakeRepository.For<EmployeeDutyPeriod>(Context),
            RosterDutySettings.With(enableRosterDuty)));
    }

    private int _dutyId;

    private int DutyId()
    {
        if (_dutyId == 0)
        {
            var duty = new Duty { TenantId = AbpSession.TenantId ?? 1, Code = "D", NameEn = "Day", NameAr = "Day" };
            Context.Duties.Add(duty);
            Context.SaveChanges();
            _dutyId = duty.Id;
        }

        return _dutyId;
    }

    /// <summary>A weekly duty period with every weekday filled, which is what weekly mode requires.</summary>
    private CreateOrEditDutyPeriodDto NewPeriod(string code, bool withWeekdays = true)
    {
        var dto = new CreateOrEditDutyPeriodDto
        {
            Code = code,
            NameEn = "Period " + code,
            NameAr = "Period " + code,
            StartDate = new DateTime(2026, 1, 1),
            EndDate = new DateTime(2026, 12, 31)
        };

        if (withWeekdays)
        {
            var dutyId = DutyId();
            dto.SundayDutyId = dutyId;
            dto.MondayDutyId = dutyId;
            dto.TuesdayDutyId = dutyId;
            dto.WednesdayDutyId = dutyId;
            dto.ThursdayDutyId = dutyId;
            dto.FridayDutyId = dutyId;
            dto.SaturdayDutyId = dutyId;
        }

        return dto;
    }

    private void AddWeek(int dutyPeriodId, int week)
    {
        var dutyId = DutyId();
        Context.DutyPeriodDetails.Add(new DutyPeriodDetail
        {
            TenantId = AbpSession.TenantId ?? 1,
            DutyPeriodId = dutyPeriodId,
            Week = week,
            Day1DutyId = dutyId,
            Day2DutyId = dutyId,
            Day3DutyId = dutyId,
            Day4DutyId = dutyId,
            Day5DutyId = dutyId,
            Day6DutyId = dutyId,
            Day7DutyId = dutyId
        });
        Context.SaveChanges();
    }

    [Fact]
    public async Task Should_Create_DutyPeriod()
    {
        var service = CreateAppService();

        await service.CreateOrEdit(NewPeriod("DP1"));

        var result = await service.GetAll(new GetAllDutyPeriodsInput());
        result.TotalCount.ShouldBe(1);
        result.Items[0].NameEn.ShouldBe("Period DP1");
    }

    [Fact]
    public async Task Should_Throw_On_Duplicate_Code()
    {
        var service = CreateAppService();
        await service.CreateOrEdit(NewPeriod("DP2"));

        var duplicate = NewPeriod("DP2");
        duplicate.NameEn = "Other";
        duplicate.NameAr = "Other";

        await Should.ThrowAsync<UserFriendlyException>(async () => await service.CreateOrEdit(duplicate));
    }

    [Fact]
    public async Task Should_Throw_When_EndDate_Earlier_Than_StartDate()
    {
        var service = CreateAppService();
        var dto = NewPeriod("DP3");
        dto.StartDate = new DateTime(2026, 12, 31);
        dto.EndDate = new DateTime(2026, 1, 1);

        await Should.ThrowAsync<UserFriendlyException>(async () => await service.CreateOrEdit(dto));
    }

    [Fact]
    public async Task Should_Require_Every_Weekday_Duty_When_Roster_Duty_Is_Off()
    {
        var service = CreateAppService();
        var dto = NewPeriod("DP4");
        dto.ThursdayDutyId = null;

        await Should.ThrowAsync<UserFriendlyException>(async () => await service.CreateOrEdit(dto));
    }

    [Fact]
    public async Task Should_Not_Require_Weekday_Duties_When_Roster_Duty_Is_On()
    {
        var service = CreateAppService(enableRosterDuty: true);

        await service.CreateOrEdit(NewPeriod("DP5", withWeekdays: false));

        Context.DutyPeriods.Count().ShouldBe(1);
    }

    [Fact]
    public async Task Should_Throw_When_Weeks_Have_A_Gap_And_Roster_Duty_Is_On()
    {
        var service = CreateAppService(enableRosterDuty: true);
        await service.CreateOrEdit(NewPeriod("DP6", withWeekdays: false));
        var id = Context.DutyPeriods.Single().Id;
        AddWeek(id, 1);
        AddWeek(id, 3);

        var edit = (await service.GetDutyPeriodForEdit(new EntityDto(id))).DutyPeriod;

        await Should.ThrowAsync<UserFriendlyException>(async () => await service.CreateOrEdit(edit));
    }

    [Fact]
    public async Task Should_Save_When_Weeks_Are_Contiguous_And_Roster_Duty_Is_On()
    {
        var service = CreateAppService(enableRosterDuty: true);
        await service.CreateOrEdit(NewPeriod("DP7", withWeekdays: false));
        var id = Context.DutyPeriods.Single().Id;
        AddWeek(id, 2);
        AddWeek(id, 1);

        var edit = (await service.GetDutyPeriodForEdit(new EntityDto(id))).DutyPeriod;
        edit.NameEn = "Renamed";

        await service.CreateOrEdit(edit);

        Context.DutyPeriods.Single().NameEn.ShouldBe("Renamed");
    }

    [Theory]
    [InlineData(new int[0], null)]
    [InlineData(new[] { 1, 2, 3 }, null)]
    [InlineData(new[] { 3, 1, 2 }, null)]
    [InlineData(new[] { 1, 3 }, 3)]
    [InlineData(new[] { 2 }, 2)]
    [InlineData(new[] { 0, 1 }, 1)]
    public void Should_Find_The_Week_That_Breaks_The_Sequence(int[] weeks, int? expected)
    {
        DutyPeriodWeekRules.FindInvalidWeek(weeks, out var total).ShouldBe(expected);
        total.ShouldBe(weeks.Length);
    }

    [Fact]
    public async Task Should_Report_Whether_Roster_Duty_Is_Enabled()
    {
        (await CreateAppService(enableRosterDuty: true).GetSettings()).EnableRosterDuty.ShouldBeTrue();
        (await CreateAppService().GetSettings()).EnableRosterDuty.ShouldBeFalse();
    }

    [Fact]
    public async Task Should_Copy_DutyPeriod_With_Its_Weeks_And_Week_Numbers()
    {
        var service = CreateAppService(enableRosterDuty: true);
        await service.CreateOrEdit(NewPeriod("4"));
        var sourceId = Context.DutyPeriods.Single().Id;
        AddWeek(sourceId, 1);
        AddWeek(sourceId, 2);

        await service.Copy(new CopyDutyPeriodInput { DutyPeriodId = sourceId, NameEn = " Copy ", NameAr = "نسخة" });

        var copy = Context.DutyPeriods.Single(p => p.Id != sourceId);
        copy.NameEn.ShouldBe("Copy");
        copy.NameAr.ShouldBe("نسخة");
        copy.Code.ShouldBe("5");
        copy.MondayDutyId.ShouldBe(DutyId());

        var weeks = Context.DutyPeriodDetails.Where(d => d.DutyPeriodId == copy.Id).OrderBy(d => d.Week).ToList();
        weeks.Select(w => w.Week).ShouldBe(new[] { 1, 2 });
        weeks[0].Day7DutyId.ShouldBe(DutyId());
    }

    [Fact]
    public async Task Should_Not_Copy_DutyPeriod_To_An_Existing_Name()
    {
        var service = CreateAppService();
        await service.CreateOrEdit(NewPeriod("C1"));
        var sourceId = Context.DutyPeriods.Single().Id;

        await Should.ThrowAsync<UserFriendlyException>(async () =>
            await service.Copy(new CopyDutyPeriodInput { DutyPeriodId = sourceId, NameEn = "Period C1" }));
    }

    [Fact]
    public async Task Should_Delete_DutyPeriod_With_Its_Weeks()
    {
        var service = CreateAppService();
        await service.CreateOrEdit(NewPeriod("DEL1"));
        var id = Context.DutyPeriods.Single().Id;
        AddWeek(id, 1);

        await service.Delete(new EntityDto(id));

        Context.DutyPeriods.Count().ShouldBe(0);
        Context.DutyPeriodDetails.Count().ShouldBe(0);
    }

    [Fact]
    public async Task Should_Not_Delete_A_DutyPeriod_Assigned_To_An_Employee()
    {
        var service = CreateAppService();
        await service.CreateOrEdit(NewPeriod("DEL2"));
        var id = Context.DutyPeriods.Single().Id;

        var nationality = new HCMv3.GeneralMasterInfo.Nationality { TenantId = 1, NameEn = "Local", NameAr = "Local" };
        Context.Nationalities.Add(nationality);
        Context.SaveChanges();
        var employee = new HCMv3.PersonnelAdministration.Employee
        {
            TenantId = 1, FirstNameEn = "A", LastNameEn = "B", FirstNameAr = "A", LastNameAr = "B",
            FullNameEn = "A", FullNameAr = "A", NationalityId = nationality.Id
        };
        Context.Employees.Add(employee);
        Context.SaveChanges();
        Context.EmployeeDutyPeriods.Add(new EmployeeDutyPeriod
        {
            TenantId = 1, EmployeeId = employee.Id, DutyPeriodId = id,
            StartDate = new DateTime(2026, 1, 1), EndDate = new DateTime(9999, 12, 31)
        });
        Context.SaveChanges();

        await Should.ThrowAsync<UserFriendlyException>(async () => await service.Delete(new EntityDto(id)));
        Context.DutyPeriods.Count().ShouldBe(1);
    }
}
