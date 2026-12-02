using System;
using System.Threading.Tasks;
using Abp.UI;
using HCMv3.PayrollManagement;
using HCMv3.PayrollManagement.Dto;
using Shouldly;
using Xunit;

namespace HCMv3.Tests.PayrollManagement;

// ReSharper disable once InconsistentNaming
public class PayrollCalendarsAppService_Tests : PayrollManagementAppServiceTestBase
{
    private PayrollCalendarsAppService CreateAppService()
    {
        return CreateService(() => new PayrollCalendarsAppService(FakeRepository.For<PayrollCalendar>(Context)));
    }

    private int CreatePayrollArea(string code)
    {
        var period = new PayrollPeriod { TenantId = AbpSession.TenantId ?? 1, Code = code, NameEn = code, NameAr = code };
        Context.PayrollPeriods.Add(period);
        Context.SaveChanges();

        var currency = new HCMv3.GeneralMasterInfo.Currency { TenantId = AbpSession.TenantId ?? 1, Code = code, NameEn = code, NameAr = code };
        Context.Currencies.Add(currency);
        Context.SaveChanges();

        var area = new PayrollArea
        {
            TenantId = AbpSession.TenantId ?? 1,
            Code = code,
            Name = code,
            PayrollPeriodId = period.Id,
            CurrencyId = currency.Id
        };
        Context.PayrollAreas.Add(area);
        Context.SaveChanges();
        return area.Id;
    }

    [Fact]
    public async Task Should_Create_PayrollCalendar()
    {
        var payrollAreaId = CreatePayrollArea("PC1");
        var service = CreateAppService();

        await service.CreateOrEdit(new CreateOrEditPayrollCalendarDto
        {
            PayrollAreaId = payrollAreaId,
            PayrollMonth = 1,
            PayrollYear = 2025,
            StartDate = new DateTime(2025, 1, 1),
            EndDate = new DateTime(2025, 1, 31)
        });

        var result = await service.GetAll(new GetAllPayrollCalendarsInput());
        result.TotalCount.ShouldBe(1);
    }

    [Fact]
    public async Task Should_Throw_On_Overlap()
    {
        var payrollAreaId = CreatePayrollArea("PC2");
        var service = CreateAppService();

        await service.CreateOrEdit(new CreateOrEditPayrollCalendarDto
        {
            PayrollAreaId = payrollAreaId,
            PayrollMonth = 1,
            PayrollYear = 2025,
            StartDate = new DateTime(2025, 1, 1),
            EndDate = new DateTime(2025, 1, 31)
        });

        await Should.ThrowAsync<UserFriendlyException>(async () =>
            await service.CreateOrEdit(new CreateOrEditPayrollCalendarDto
            {
                PayrollAreaId = payrollAreaId,
                PayrollMonth = 1,
                PayrollYear = 2025,
                StartDate = new DateTime(2025, 1, 15),
                EndDate = new DateTime(2025, 2, 15)
            }));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(13)]
    public async Task Should_Throw_When_PayrollMonth_Out_Of_Range(int month)
    {
        var payrollAreaId = CreatePayrollArea("PC3" + month);
        var service = CreateAppService();

        await Should.ThrowAsync<UserFriendlyException>(async () =>
            await service.CreateOrEdit(NewCalendar(payrollAreaId, month, 2025, new DateTime(2025, 1, 1), new DateTime(2025, 1, 31))));
    }

    [Fact]
    public async Task Should_Throw_When_PayrollYear_Is_Zero()
    {
        var payrollAreaId = CreatePayrollArea("PC4");
        var service = CreateAppService();

        await Should.ThrowAsync<UserFriendlyException>(async () =>
            await service.CreateOrEdit(NewCalendar(payrollAreaId, 1, 0, new DateTime(2025, 1, 1), new DateTime(2025, 1, 31))));
    }

    [Fact]
    public async Task Should_Filter_By_PayrollArea_Name()
    {
        var areaA = CreatePayrollArea("FLTA");
        var areaB = CreatePayrollArea("FLTB");
        var service = CreateAppService();
        await service.CreateOrEdit(NewCalendar(areaA, 1, 2025, new DateTime(2025, 1, 1), new DateTime(2025, 1, 31)));
        await service.CreateOrEdit(NewCalendar(areaB, 1, 2025, new DateTime(2025, 1, 1), new DateTime(2025, 1, 31)));

        var result = await service.GetAll(new GetAllPayrollCalendarsInput { Filter = "FLTB" });

        result.TotalCount.ShouldBe(1);
        result.Items[0].PayrollAreaId.ShouldBe(areaB);
    }

    [Fact]
    public async Task Should_Filter_By_Month_Or_Year_Number()
    {
        var areaId = CreatePayrollArea("FLTN");
        var service = CreateAppService();
        await service.CreateOrEdit(NewCalendar(areaId, 1, 2025, new DateTime(2025, 1, 1), new DateTime(2025, 1, 31)));
        await service.CreateOrEdit(NewCalendar(areaId, 2, 2025, new DateTime(2025, 2, 1), new DateTime(2025, 2, 28)));
        await service.CreateOrEdit(NewCalendar(areaId, 1, 2026, new DateTime(2026, 1, 1), new DateTime(2026, 1, 31)));

        (await service.GetAll(new GetAllPayrollCalendarsInput { Filter = "2" })).TotalCount.ShouldBe(1);
        (await service.GetAll(new GetAllPayrollCalendarsInput { Filter = "2026" })).TotalCount.ShouldBe(1);
    }

    [Fact]
    public async Task Should_Filter_By_Start_Or_End_Date()
    {
        var areaId = CreatePayrollArea("FLTD");
        var service = CreateAppService();
        await service.CreateOrEdit(NewCalendar(areaId, 1, 2025, new DateTime(2025, 1, 1), new DateTime(2025, 1, 31)));
        await service.CreateOrEdit(NewCalendar(areaId, 2, 2025, new DateTime(2025, 2, 1), new DateTime(2025, 2, 28)));

        var result = await service.GetAll(new GetAllPayrollCalendarsInput { Filter = "2025-02-28" });

        result.TotalCount.ShouldBe(1);
        result.Items[0].PayrollMonth.ShouldBe(2);
    }

    private static CreateOrEditPayrollCalendarDto NewCalendar(int areaId, int month, int year, DateTime start, DateTime end)
    {
        return new CreateOrEditPayrollCalendarDto
        {
            PayrollAreaId = areaId,
            PayrollMonth = month,
            PayrollYear = year,
            StartDate = start,
            EndDate = end
        };
    }
}
