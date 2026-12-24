using System;
using Abp.Domain.Repositories;
using System.Threading.Tasks;
using Abp.UI;
using HCMv3.PayrollManagement;
using HCMv3.PayrollManagement.Dto;
using NSubstitute;
using Shouldly;
using Xunit;

namespace HCMv3.Tests.PayrollManagement;

// ReSharper disable once InconsistentNaming
public class PayrollControlRecordsAppService_Tests : PayrollManagementAppServiceTestBase
{
    private readonly HCMv3.PayrollManagement.Services.IPayrollPeriodNotificationService _periodNotifications =
        Substitute.For<HCMv3.PayrollManagement.Services.IPayrollPeriodNotificationService>();

    private readonly HCMv3.SystemSettings.Services.ISysSettingsAccessor _sysSettings =
        Substitute.For<HCMv3.SystemSettings.Services.ISysSettingsAccessor>();

    private PayrollControlRecordsAppService CreateAppService()
    {
        return CreateService(() => new PayrollControlRecordsAppService(
            FakeRepository.For<PayrollControlRecord>(Context),
            FakeRepository.For<PayrollArea>(Context),
            // These three are only touched by SetState and by listing rows whose state somebody changed; neither is
            // what this class covers, so they are stubs.
            Substitute.For<IRepository<HCMv3.Authorization.Users.User, long>>(),
            Substitute.For<IRepository<SalaryRegister>>(),
            Substitute.For<IRepository<HCMv3.PersonnelAdministration.EmployeeOrgAssignment>>(),
            _sysSettings,
            _periodNotifications));
    }

    private int CreatePayrollArea(string payrollPeriodCode, string areaCode)
    {
        var period = new PayrollPeriod { TenantId = AbpSession.TenantId ?? 1, Code = payrollPeriodCode, NameEn = payrollPeriodCode, NameAr = payrollPeriodCode };
        Context.PayrollPeriods.Add(period);
        Context.SaveChanges();

        var currency = new HCMv3.GeneralMasterInfo.Currency { TenantId = AbpSession.TenantId ?? 1, Code = areaCode, NameEn = areaCode, NameAr = areaCode };
        Context.Currencies.Add(currency);
        Context.SaveChanges();

        var area = new PayrollArea
        {
            TenantId = AbpSession.TenantId ?? 1,
            Code = areaCode,
            Name = areaCode,
            PayrollPeriodId = period.Id,
            CurrencyId = currency.Id
        };
        Context.PayrollAreas.Add(area);
        Context.SaveChanges();
        return area.Id;
    }

    [Fact]
    public async Task Should_Create_PayrollControlRecord_And_Compute_CalendarRange_For_JanDec()
    {
        var payrollAreaId = CreatePayrollArea("Jan-Dec", "PCR1");
        var service = CreateAppService();

        await service.CreateOrEdit(new CreateOrEditPayrollControlRecordDto
        {
            PayrollAreaId = payrollAreaId,
            PayrollMonth = 3,
            PayrollYear = 2025
        });

        var result = await service.GetAll(new GetAllPayrollControlRecordsInput());
        result.TotalCount.ShouldBe(1);
        result.Items[0].CalendarMonthStart.ShouldBe(new DateTime(2025, 3, 1));
        result.Items[0].CalendarMonthEnd.ShouldBe(new DateTime(2025, 3, 31));
    }

    [Fact]
    public async Task Should_Create_PayrollControlRecord_And_Compute_CalendarRange_For_JulJun()
    {
        var payrollAreaId = CreatePayrollArea("Jul-Jun", "PCR2");
        var service = CreateAppService();

        // PayrollMonth 1 (< wrap threshold 7) maps to July of the same PayrollYear, no year wrap.
        await service.CreateOrEdit(new CreateOrEditPayrollControlRecordDto
        {
            PayrollAreaId = payrollAreaId,
            PayrollMonth = 1,
            PayrollYear = 2025
        });

        var result = await service.GetAll(new GetAllPayrollControlRecordsInput());
        result.Items[0].CalendarMonthStart.ShouldBe(new DateTime(2025, 7, 1));
        result.Items[0].CalendarMonthEnd.ShouldBe(new DateTime(2025, 7, 31));
    }

    [Fact]
    public async Task Should_Throw_When_Second_ControlRecord_Created_For_Same_PayrollArea()
    {
        var payrollAreaId = CreatePayrollArea("Jan-Dec", "PCR3");
        var service = CreateAppService();

        await service.CreateOrEdit(new CreateOrEditPayrollControlRecordDto
        {
            PayrollAreaId = payrollAreaId,
            PayrollMonth = 1,
            PayrollYear = 2025
        });

        await Should.ThrowAsync<UserFriendlyException>(async () =>
            await service.CreateOrEdit(new CreateOrEditPayrollControlRecordDto
            {
                PayrollAreaId = payrollAreaId,
                PayrollMonth = 2,
                PayrollYear = 2025
            }));
    }

    [Theory]
    [InlineData(PayrollPeriodState.ReleasedForPayroll)]
    [InlineData(PayrollPeriodState.Closed)]
    [InlineData(PayrollPeriodState.ReleasedForCorrection)]
    public async Task Should_Send_The_Payroll_Area_Notification_When_The_State_Is_Set(PayrollPeriodState state)
    {
        var payrollAreaId = CreatePayrollArea("Jan-Dec", "PCR4");
        var service = CreateAppService();
        await service.CreateOrEdit(new CreateOrEditPayrollControlRecordDto
        {
            PayrollAreaId = payrollAreaId,
            PayrollMonth = 1,
            PayrollYear = 2025
        });
        var id = (await service.GetAll(new GetAllPayrollControlRecordsInput())).Items[0].Id;

        await service.SetState(new SetPayrollPeriodStateInput { Id = id, State = state });

        await _periodNotifications.Received(1).NotifyStateChangedAsync(
            Arg.Is<PayrollControlRecord>(r => r.Id == id && r.PeriodState == state),
            state);
    }

    [Fact]
    public async Task Should_Not_Notify_On_Plain_Create_Or_Edit()
    {
        var payrollAreaId = CreatePayrollArea("Jan-Dec", "PCR5");
        var service = CreateAppService();

        await service.CreateOrEdit(new CreateOrEditPayrollControlRecordDto
        {
            PayrollAreaId = payrollAreaId,
            PayrollMonth = 1,
            PayrollYear = 2025,
            PeriodLocked = true
        });

        _periodNotifications.ReceivedCalls().ShouldBeEmpty();
    }

    /// <summary>
    /// Legacy locks the registers in the control record's OnSaving, so a save that leaves the period closed or
    /// released for payroll reaches the "Lock salary register on payroll exit" rule without the state buttons.
    /// </summary>
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task Should_Apply_The_Register_Lock_Rule_On_A_Direct_Save(bool periodLocked, bool periodClosed)
    {
        var payrollAreaId = CreatePayrollArea("Jan-Dec", "PCR6");
        var service = CreateAppService();

        await service.CreateOrEdit(new CreateOrEditPayrollControlRecordDto
        {
            PayrollAreaId = payrollAreaId,
            PayrollMonth = 1,
            PayrollYear = 2025,
            PeriodLocked = periodLocked,
            PeriodClosed = periodClosed
        });

        await _sysSettings.Received(1).GetPayrollSettingsAsync();
    }

    [Fact]
    public async Task Should_Not_Apply_The_Register_Lock_Rule_When_The_Period_Is_Open()
    {
        var payrollAreaId = CreatePayrollArea("Jan-Dec", "PCR7");
        var service = CreateAppService();

        await service.CreateOrEdit(new CreateOrEditPayrollControlRecordDto
        {
            PayrollAreaId = payrollAreaId,
            PayrollMonth = 1,
            PayrollYear = 2025
        });

        await _sysSettings.DidNotReceive().GetPayrollSettingsAsync();
    }
}
