using System.Threading.Tasks;
using Abp.UI;
using HCMv3.TimeManagement;
using HCMv3.TimeManagement.Dto;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using Shouldly;
using Xunit;

namespace HCMv3.Tests.TimeManagement;

// ReSharper disable once InconsistentNaming
public class HolidayCalendarsAppService_Tests : TimeManagementAppServiceTestBase
{
    private HolidayCalendarsAppService CreateAppService()
    {
        return CreateService(() => new HolidayCalendarsAppService(
            FakeRepository.For<HolidayCalendar>(Context),
            FakeRepository.For<Holiday>(Context),
            FakeRepository.For<HolidayPeriod>(Context),
            FakeRepository.For<DutyPeriod>(Context),
            FakeRepository.For<RosterDutySchedule>(Context),
            _holidayPeriodManager));
    }

    private readonly HCMv3.TimeManagement.Services.IHolidayPeriodManager _holidayPeriodManager =
        NSubstitute.Substitute.For<HCMv3.TimeManagement.Services.IHolidayPeriodManager>();

    private HolidayCalendar AddCalendarWithOneHolidayDate()
    {
        var calendar = new HolidayCalendar { TenantId = AbpSession.TenantId ?? 1, Code = "DEL", NameEn = "To Delete", NameAr = "To Delete" };
        Context.HolidayCalendars.Add(calendar);
        Context.SaveChanges();

        var holiday = new Holiday { TenantId = calendar.TenantId, Code = "D1", NameEn = "Day", NameAr = "Day", HolidayCalendarId = calendar.Id };
        Context.Holidays.Add(holiday);
        Context.SaveChanges();

        Context.HolidayPeriods.Add(new HolidayPeriod { TenantId = calendar.TenantId, HolidayId = holiday.Id, HolidayDate = new System.DateTime(2026, 2, 25) });
        Context.SaveChanges();

        return calendar;
    }

    [Fact]
    public async Task Should_Delete_The_Calendars_Holidays_And_Run_The_Rules_For_Each_Date()
    {
        var calendar = AddCalendarWithOneHolidayDate();
        var service = CreateAppService();

        await service.Delete(new Abp.Application.Services.Dto.EntityDto(calendar.Id));

        await _holidayPeriodManager.Received(1).DeleteAsync(NSubstitute.Arg.Is<HolidayPeriod>(p => p.HolidayDate == new System.DateTime(2026, 2, 25)));
        System.Linq.Enumerable.Count(Context.Holidays).ShouldBe(0);
        System.Linq.Enumerable.Count(Context.HolidayCalendars).ShouldBe(0);
    }

    [Fact]
    public async Task Should_Refuse_To_Delete_A_Calendar_A_Duty_Period_Uses()
    {
        var calendar = AddCalendarWithOneHolidayDate();
        Context.Database.ExecuteSqlRaw("PRAGMA foreign_keys = OFF;");
        Context.DutyPeriods.Add(new DutyPeriod { TenantId = calendar.TenantId, Code = "DP", NameEn = "Day shift", NameAr = "Day shift", HolidayCalendarId = calendar.Id });
        Context.SaveChanges();
        var service = CreateAppService();

        await Should.ThrowAsync<UserFriendlyException>(async () =>
            await service.Delete(new Abp.Application.Services.Dto.EntityDto(calendar.Id)));

        await _holidayPeriodManager.DidNotReceiveWithAnyArgs().DeleteAsync(default);
        System.Linq.Enumerable.Count(Context.HolidayCalendars).ShouldBe(1);
    }

    [Fact]
    public async Task Should_Create_HolidayCalendar()
    {
        var service = CreateAppService();

        await service.CreateOrEdit(new CreateOrEditHolidayCalendarDto
        {
            Code = "HC1",
            NameEn = "UAE Public Holidays",
            NameAr = "الإجازات الرسمية"
        });

        var result = await service.GetAll(new GetAllHolidayCalendarsInput());
        result.TotalCount.ShouldBe(1);
        result.Items[0].NameEn.ShouldBe("UAE Public Holidays");
    }

    [Fact]
    public async Task Should_Throw_On_Duplicate_Name()
    {
        var service = CreateAppService();

        await service.CreateOrEdit(new CreateOrEditHolidayCalendarDto
        {
            Code = "HC2",
            NameEn = "Calendar A",
            NameAr = "التقويم أ"
        });

        await Should.ThrowAsync<UserFriendlyException>(async () =>
            await service.CreateOrEdit(new CreateOrEditHolidayCalendarDto
            {
                Code = "HC3",
                NameEn = "Calendar A",
                NameAr = "التقويم ب"
            }));
    }
}
