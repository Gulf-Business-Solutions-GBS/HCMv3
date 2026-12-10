using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Abp.Domain.Repositories;
using HCMv3.GeneralMasterInfo;
using HCMv3.HcmNotifications;
using HCMv3.HcmNotifications.MissedPunch;
using HCMv3.PersonnelAdministration;
using HCMv3.SystemSecurity;
using HCMv3.TimeManagement;
using HCMv3.TimeManagement.Services;
using NSubstitute;
using Shouldly;
using Xunit;

namespace HCMv3.Tests.HcmNotifications;

/// <summary>
/// The Time Policy "Notification" settings: who is told about a missing punch in / punch out, and when
/// (legacy <c>SendMissedPunchInEmail</c> / <c>SendMissedPunchOutEmail</c>).
/// </summary>
// ReSharper disable once InconsistentNaming
public class MissedPunchNotificationService_Tests : HcmNotificationTestBase
{
    private static readonly TimeSpan DutyStart = new(8, 0, 0);
    private static readonly TimeSpan DutyEnd = new(16, 0, 0);

    private readonly IPunchDutyResolver _dutyResolver = Substitute.For<IPunchDutyResolver>();
    private readonly ITimeDataService _timeDataService = Substitute.For<ITimeDataService>();
    private readonly MissedPunchNotificationService _service;
    private readonly int _clockInTypeId;
    private readonly int _clockOutTypeId;

    public MissedPunchNotificationService_Tests()
    {
        _dutyResolver.TryResolveDutyAsync(Arg.Any<int>(), Arg.Any<DateTime>())
            .Returns(Task.FromResult(new Duty { StartTime = DutyStart, EndTime = DutyEnd }));

        _timeDataService
            .GetPublicHolidaysDatesAsync(Arg.Any<Employee>(), Arg.Any<DateTime>(), Arg.Any<DateTime>(), Arg.Any<List<EmployeeDutyPeriod>>())
            .Returns(Task.FromResult(new List<DateTime>()));

        _service = new MissedPunchNotificationService(
            Resolve<IRepository<TimePolicy>>(),
            Resolve<IRepository<EmployeeTimePolicy>>(),
            Resolve<IRepository<Employee>>(),
            Resolve<IRepository<TimeEvent>>(),
            Resolve<IRepository<TransType>>(),
            Resolve<IRepository<EmployeeAbsence>>(),
            Resolve<IRepository<EmployeeSeparation>>(),
            Resolve<IRepository<NotificationConfig>>(),
            Resolve<IRepository<EmailTemplate>>(),
            Resolve<IRepository<NotificationSentLog, long>>(),
            _dutyResolver,
            _timeDataService,
            Delivery)
        {
            LocalizationManager = LocalizationManager
        };

        _clockInTypeId = EnsureTransType(TransTypeCodes.ClockIn);
        _clockOutTypeId = EnsureTransType(TransTypeCodes.ClockOut);
    }

    [Fact]
    public async Task Should_Notify_Missed_Punch_In_After_The_Time_Limit()
    {
        var employeeId = CreateEmployeeOnPolicy("MP01", punchInLimit: 30);
        CreateConfig(MissedPunchNotificationService.MissedPunchInConfigName);

        var sent = await InUnitOfWorkAsync(() => _service.SendMissedPunchInAsync(Today.AddHours(8).AddMinutes(31)));

        sent.ShouldBe(1);
        Deliveries.Count.ShouldBe(1);
        Deliveries[0].NotificationName.ShouldBe(HcmNotificationNames.MissedPunchIn);
        ((Employee)Deliveries[0].Subject).Id.ShouldBe(employeeId);
        Deliveries[0].MergeValues["ShiftStartDisplayTime"].ShouldBe("08:00 AM");
        SentLog().Single().RecordId.ShouldBe(employeeId);
    }

    [Fact]
    public async Task Should_Not_Notify_Before_The_Time_Limit_Has_Passed()
    {
        CreateEmployeeOnPolicy("MP02", punchInLimit: 30);
        CreateConfig(MissedPunchNotificationService.MissedPunchInConfigName);

        var sent = await InUnitOfWorkAsync(() => _service.SendMissedPunchInAsync(Today.AddHours(8).AddMinutes(30)));

        sent.ShouldBe(0);
        Deliveries.ShouldBeEmpty();
    }

    [Fact]
    public async Task Should_Not_Notify_An_Employee_Who_Punched_In()
    {
        var employeeId = CreateEmployeeOnPolicy("MP03", punchInLimit: 10);
        CreateConfig(MissedPunchNotificationService.MissedPunchInConfigName);
        CreatePunch(employeeId, _clockInTypeId, new TimeSpan(8, 5, 0));

        var sent = await InUnitOfWorkAsync(() => _service.SendMissedPunchInAsync(Today.AddHours(9)));

        sent.ShouldBe(0);
    }

    [Fact]
    public async Task Should_Not_Notify_When_The_Policy_Has_The_Notification_Off()
    {
        CreateEmployeeOnPolicy("MP04", punchInLimit: 10, punchInEnabled: false);
        CreateConfig(MissedPunchNotificationService.MissedPunchInConfigName);

        var sent = await InUnitOfWorkAsync(() => _service.SendMissedPunchInAsync(Today.AddHours(9)));

        sent.ShouldBe(0);
    }

    [Fact]
    public async Task Should_Not_Notify_Without_The_Named_Notification_Config()
    {
        CreateEmployeeOnPolicy("MP05", punchInLimit: 10);

        var sent = await InUnitOfWorkAsync(() => _service.SendMissedPunchInAsync(Today.AddHours(9)));

        sent.ShouldBe(0);
    }

    [Fact]
    public async Task Should_Not_Notify_On_A_Day_Off()
    {
        CreateEmployeeOnPolicy("MP06", punchInLimit: 10);
        CreateConfig(MissedPunchNotificationService.MissedPunchInConfigName);
        _dutyResolver.TryResolveDutyAsync(Arg.Any<int>(), Arg.Any<DateTime>())
            .Returns(Task.FromResult(new Duty { StartTime = TimeSpan.Zero, EndTime = TimeSpan.Zero }));

        var sent = await InUnitOfWorkAsync(() => _service.SendMissedPunchInAsync(Today.AddHours(9)));

        sent.ShouldBe(0);
    }

    [Fact]
    public async Task Should_Not_Notify_On_A_Public_Holiday()
    {
        CreateEmployeeOnPolicy("MP07", punchInLimit: 10);
        CreateConfig(MissedPunchNotificationService.MissedPunchInConfigName);
        _timeDataService
            .GetPublicHolidaysDatesAsync(Arg.Any<Employee>(), Arg.Any<DateTime>(), Arg.Any<DateTime>(), Arg.Any<List<EmployeeDutyPeriod>>())
            .Returns(Task.FromResult(new List<DateTime> { Today }));

        var sent = await InUnitOfWorkAsync(() => _service.SendMissedPunchInAsync(Today.AddHours(9)));

        sent.ShouldBe(0);
    }

    [Fact]
    public async Task Should_Notify_Only_Once_A_Day()
    {
        CreateEmployeeOnPolicy("MP08", punchInLimit: 10);
        CreateConfig(MissedPunchNotificationService.MissedPunchInConfigName);

        await InUnitOfWorkAsync(() => _service.SendMissedPunchInAsync(Today.AddHours(9)));
        var second = await InUnitOfWorkAsync(() => _service.SendMissedPunchInAsync(Today.AddHours(9).AddMinutes(5)));

        second.ShouldBe(0);
        Deliveries.Count.ShouldBe(1);
    }

    [Fact]
    public async Task Should_Notify_Missed_Punch_Out_With_The_Punch_In_Time()
    {
        var employeeId = CreateEmployeeOnPolicy("MP09", punchOutLimit: 15, punchInEnabled: false, punchOutEnabled: true);
        CreateConfig(MissedPunchNotificationService.MissedPunchOutConfigName);
        CreatePunch(employeeId, _clockInTypeId, new TimeSpan(7, 55, 0));

        var early = await InUnitOfWorkAsync(() => _service.SendMissedPunchOutAsync(Today.AddHours(16).AddMinutes(15)));
        var due = await InUnitOfWorkAsync(() => _service.SendMissedPunchOutAsync(Today.AddHours(16).AddMinutes(16)));

        early.ShouldBe(0);
        due.ShouldBe(1);
        Deliveries.Single().NotificationName.ShouldBe(HcmNotificationNames.MissedPunchOut);
        Deliveries.Single().MergeValues["PunchIn"].ShouldBe("07:55");
    }

    [Fact]
    public async Task Should_Not_Notify_Missed_Punch_Out_When_Punched_Out()
    {
        var employeeId = CreateEmployeeOnPolicy("MP10", punchOutLimit: 15, punchInEnabled: false, punchOutEnabled: true);
        CreateConfig(MissedPunchNotificationService.MissedPunchOutConfigName);
        CreatePunch(employeeId, _clockOutTypeId, new TimeSpan(16, 2, 0));

        var sent = await InUnitOfWorkAsync(() => _service.SendMissedPunchOutAsync(Today.AddHours(17)));

        sent.ShouldBe(0);
    }

    [Fact]
    public async Task Should_Not_Notify_An_Employee_Whose_Policy_Assignment_Has_Ended()
    {
        CreateEmployeeOnPolicy("MP11", punchInLimit: 10, assignmentEnd: Today.AddDays(-1));
        CreateConfig(MissedPunchNotificationService.MissedPunchInConfigName);

        var sent = await InUnitOfWorkAsync(() => _service.SendMissedPunchInAsync(Today.AddHours(9)));

        sent.ShouldBe(0);
    }

    private int CreateEmployeeOnPolicy(
        string code,
        int punchInLimit = 0,
        int punchOutLimit = 0,
        bool punchInEnabled = true,
        bool punchOutEnabled = false,
        DateTime? assignmentEnd = null)
    {
        var employeeId = CreateEmployee(code);

        UsingDbContext(context =>
        {
            var policy = context.Set<TimePolicy>().Add(new TimePolicy
            {
                TenantId = TenantId,
                Code = code,
                NameEn = "Policy " + code,
                NameAr = "Policy " + code,
                IsMissedPunchInNotiEnabled = punchInEnabled,
                MissedPunchInNotiTimeLimit = punchInLimit,
                IsMissedPunchOutNotiEnabled = punchOutEnabled,
                MissedPunchOutNotiTimeLimit = punchOutLimit
            }).Entity;
            context.SaveChanges();

            context.Set<EmployeeTimePolicy>().Add(new EmployeeTimePolicy
            {
                TenantId = TenantId,
                EmployeeId = employeeId,
                TimePolicyId = policy.Id,
                StartDate = Today.AddMonths(-1),
                EndDate = assignmentEnd ?? new DateTime(9999, 12, 31)
            });
            context.SaveChanges();
        });

        return employeeId;
    }

    private void CreateConfig(string name)
    {
        UsingDbContext(context =>
        {
            context.Set<NotificationConfig>().Add(new NotificationConfig
            {
                TenantId = TenantId,
                Name = name,
                SendNotification = true,
                SendEmail = true,
                ToEmployee = true
            });
            context.SaveChanges();
        });
    }

    private void CreatePunch(int employeeId, int transTypeId, TimeSpan time)
    {
        UsingDbContext(context =>
        {
            context.Set<TimeEvent>().Add(new TimeEvent
            {
                TenantId = TenantId,
                EmployeeId = employeeId,
                TransTypeId = transTypeId,
                TransDate = Today,
                TransTime = Today.Add(time)
            });
            context.SaveChanges();
        });
    }

    private int EnsureTransType(string code)
    {
        return UsingDbContext(context =>
        {
            var existing = context.Set<TransType>().FirstOrDefault(t => t.TenantId == TenantId && t.Code == code);
            if (existing != null)
            {
                return existing.Id;
            }

            var created = context.Set<TransType>().Add(new TransType
            {
                TenantId = TenantId,
                Code = code,
                NameEn = "Type " + code,
                NameAr = "Type " + code
            }).Entity;
            context.SaveChanges();
            return created.Id;
        });
    }
}
