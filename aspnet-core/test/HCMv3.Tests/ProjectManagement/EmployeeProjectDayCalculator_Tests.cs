using System;
using System.Threading.Tasks;
using HCMv3.ProjectManagement.Services;
using HCMv3.SystemSettings;
using HCMv3.SystemSettings.Services;
using HCMv3.TimeManagement;
using NSubstitute;
using Shouldly;
using Xunit;

namespace HCMv3.Tests.ProjectManagement;

// ReSharper disable once InconsistentNaming
public class EmployeeProjectDayCalculator_Tests : ProjectManagementAppServiceTestBase
{
    private EmployeeProjectDayCalculator CreateCalculator(bool enableTimeRegisterApproval)
    {
        var settings = Substitute.For<ISysSettingsAccessor>();
        settings.GetTimeSettingsAsync().Returns(Task.FromResult(
            new ManageTimeSettings { EnableTimeRegisterApproval = enableTimeRegisterApproval }));

        return new EmployeeProjectDayCalculator(FakeRepository.For<TimeRegister>(Context), settings);
    }

    private void AddRegister(int employeeId, DateTime day, double actual = 0, double approved = 0,
        double publicHoliday = 0, double restDay = 0)
    {
        Context.TimeRegisters.Add(new TimeRegister
        {
            TenantId = AbpSession.TenantId ?? 1,
            EmployeeId = employeeId,
            DayDate = day,
            ActualWorkingDay = actual,
            ApprovedActualWorkingDay = approved,
            PublicHoliday = publicHoliday,
            RestDay = restDay
        });
        Context.SaveChanges();
    }

    [Fact]
    public void Should_Calculate_CalendarDays_Inclusive_Of_Both_Ends()
    {
        var calculator = CreateCalculator(false);

        calculator.CalculateCalendarDays(new DateTime(2026, 1, 1), new DateTime(2026, 1, 31)).ShouldBe(31);
        calculator.CalculateCalendarDays(new DateTime(2026, 1, 10), new DateTime(2026, 1, 10)).ShouldBe(1);
    }

    [Fact]
    public void Should_Return_Zero_CalendarDays_For_Default_Dates()
    {
        CreateCalculator(false).CalculateCalendarDays(default, new DateTime(2026, 1, 31)).ShouldBe(0);
    }

    [Fact]
    public async Task Should_Use_ActualWorkingDay_When_Approval_Disabled()
    {
        var employeeId = CreateEmployee();
        AddRegister(employeeId, new DateTime(2026, 1, 1), actual: 1, approved: 0);
        AddRegister(employeeId, new DateTime(2026, 1, 2), actual: 0.5, approved: 1);

        var workDays = await CreateCalculator(false)
            .CalculateWorkDaysAsync(employeeId, new DateTime(2026, 1, 1), new DateTime(2026, 1, 31));

        workDays.ShouldBe(1.5);
    }

    [Fact]
    public async Task Should_Use_ApprovedActualWorkingDay_When_Approval_Enabled()
    {
        var employeeId = CreateEmployee();
        AddRegister(employeeId, new DateTime(2026, 1, 1), actual: 1, approved: 0);
        AddRegister(employeeId, new DateTime(2026, 1, 2), actual: 0.5, approved: 1);

        var workDays = await CreateCalculator(true)
            .CalculateWorkDaysAsync(employeeId, new DateTime(2026, 1, 1), new DateTime(2026, 1, 31));

        workDays.ShouldBe(1);
    }

    [Fact]
    public async Task Should_Add_PublicHolidays_And_RestDays_And_Ignore_Days_Outside_Range()
    {
        var employeeId = CreateEmployee();
        var otherEmployeeId = CreateEmployee();
        AddRegister(employeeId, new DateTime(2026, 1, 1), actual: 1);
        AddRegister(employeeId, new DateTime(2026, 1, 2), publicHoliday: 1);
        AddRegister(employeeId, new DateTime(2026, 1, 3), restDay: 1);
        AddRegister(employeeId, new DateTime(2026, 1, 4)); // absent: counts nothing
        AddRegister(employeeId, new DateTime(2026, 2, 1), actual: 1); // outside range
        AddRegister(otherEmployeeId, new DateTime(2026, 1, 1), actual: 1); // other employee

        var workDays = await CreateCalculator(false)
            .CalculateWorkDaysAsync(employeeId, new DateTime(2026, 1, 1), new DateTime(2026, 1, 31));

        workDays.ShouldBe(3);
    }

    [Fact]
    public async Task Should_Return_Zero_WorkDays_For_Default_Dates()
    {
        var employeeId = CreateEmployee();
        AddRegister(employeeId, new DateTime(2026, 1, 1), actual: 1);

        var workDays = await CreateCalculator(false).CalculateWorkDaysAsync(employeeId, default, default);

        workDays.ShouldBe(0);
    }
}
