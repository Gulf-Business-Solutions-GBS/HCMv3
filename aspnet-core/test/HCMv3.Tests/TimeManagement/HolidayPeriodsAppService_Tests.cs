using System;
using System.Threading.Tasks;
using Abp.Application.Services.Dto;
using HCMv3.TimeManagement;
using HCMv3.TimeManagement.Dto;
using HCMv3.TimeManagement.Services;
using NSubstitute;
using Shouldly;
using Xunit;

namespace HCMv3.Tests.TimeManagement;

/// <summary>
/// The app service only routes: the rules themselves are in <see cref="HolidayPeriodManager"/> and are tested in
/// <see cref="HolidayPeriodManager_Tests"/>.
/// </summary>
// ReSharper disable once InconsistentNaming
public class HolidayPeriodsAppService_Tests : TimeManagementAppServiceTestBase
{
    private readonly IHolidayPeriodManager _manager = Substitute.For<IHolidayPeriodManager>();

    private HolidayPeriodsAppService CreateAppService()
    {
        return CreateService(() => new HolidayPeriodsAppService(FakeRepository.For<HolidayPeriod>(Context), _manager));
    }

    private HolidayPeriod AddHolidayDate(DateTime date)
    {
        var calendar = new HolidayCalendar { TenantId = AbpSession.TenantId ?? 1, Code = "C", NameEn = "Calendar", NameAr = "Calendar" };
        Context.HolidayCalendars.Add(calendar);
        Context.SaveChanges();

        var holiday = new Holiday { TenantId = calendar.TenantId, Code = "H", NameEn = "New Year", NameAr = "New Year", HolidayCalendarId = calendar.Id };
        Context.Holidays.Add(holiday);
        Context.SaveChanges();

        var period = new HolidayPeriod { TenantId = calendar.TenantId, HolidayId = holiday.Id, HolidayDate = date };
        Context.HolidayPeriods.Add(period);
        Context.SaveChanges();

        return period;
    }

    [Fact]
    public async Task Should_Create_A_Holiday_Date_Through_The_Manager()
    {
        var service = CreateAppService();

        await service.CreateOrEdit(new CreateOrEditHolidayPeriodDto { HolidayId = 5, HolidayDate = new DateTime(2026, 1, 1) });

        await _manager.Received(1).CreateAsync(Arg.Is<HolidayPeriod>(p =>
            p.HolidayId == 5 && p.HolidayDate == new DateTime(2026, 1, 1) && p.TenantId == (AbpSession.TenantId ?? 0)));
    }

    [Fact]
    public async Task Should_Move_A_Holiday_Date_Through_The_Manager()
    {
        var period = AddHolidayDate(new DateTime(2026, 1, 1));
        var service = CreateAppService();

        await service.CreateOrEdit(new CreateOrEditHolidayPeriodDto { Id = period.Id, HolidayId = period.HolidayId, HolidayDate = new DateTime(2026, 1, 2) });

        await _manager.Received(1).UpdateAsync(period, period.HolidayId, new DateTime(2026, 1, 2));
    }

    [Fact]
    public async Task Should_Delete_A_Holiday_Date_Through_The_Manager()
    {
        var period = AddHolidayDate(new DateTime(2026, 1, 1));
        var service = CreateAppService();

        await service.Delete(new EntityDto(period.Id));

        await _manager.Received(1).DeleteAsync(period);
    }

    [Fact]
    public async Task Should_List_The_Dates_Of_A_Holiday()
    {
        var period = AddHolidayDate(new DateTime(2026, 1, 1));
        var service = CreateAppService();

        var result = await service.GetAll(new GetAllHolidayPeriodsInput { HolidayId = period.HolidayId });

        result.TotalCount.ShouldBe(1);
        result.Items[0].HolidayDate.ShouldBe(new DateTime(2026, 1, 1));
        result.Items[0].HolidayName.ShouldBe("New Year");
    }

    [Fact]
    public async Task Should_Return_A_Holiday_Date_For_Edit()
    {
        var period = AddHolidayDate(new DateTime(2026, 1, 1));
        var service = CreateAppService();

        var result = await service.GetHolidayPeriodForEdit(new EntityDto(period.Id));

        result.HolidayPeriod.Id.ShouldBe(period.Id);
        result.HolidayPeriod.HolidayDate.ShouldBe(new DateTime(2026, 1, 1));
    }
}
