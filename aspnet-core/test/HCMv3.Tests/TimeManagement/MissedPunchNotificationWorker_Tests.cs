using System;
using System.Threading.Tasks;
using Castle.MicroKernel.Registration;
using HCMv3.HcmNotifications.MissedPunch;
using HCMv3.TimeManagement;
using NSubstitute;
using Shouldly;
using Xunit;

namespace HCMv3.Tests.TimeManagement;

/// <summary>
/// The recurring missed-punch notices (legacy Hangfire jobs SendMissedPunchInEmail / SendMissedPunchOutEmail).
/// The rules live in the notification service; the worker's job is to run both per tenant, in that tenant's context.
/// </summary>
// ReSharper disable once InconsistentNaming
public class MissedPunchNotificationWorker_Tests : AppTestBase
{
    private readonly IMissedPunchNotificationService _service = Substitute.For<IMissedPunchNotificationService>();
    private int? _tenantSeen;

    public MissedPunchNotificationWorker_Tests()
    {
        _service.SendMissedPunchInAsync(Arg.Any<DateTime>()).Returns(_ =>
        {
            _tenantSeen = Resolve<Abp.Runtime.Session.IAbpSession>().TenantId;
            return Task.FromResult(2);
        });
        _service.SendMissedPunchOutAsync(Arg.Any<DateTime>()).Returns(Task.FromResult(3));

        LocalIocManager.IocContainer.Register(
            Component.For<IMissedPunchNotificationService>().Instance(_service).IsDefault());
    }

    [Fact]
    public void Should_Send_Both_Notices_In_The_Tenants_Own_Session()
    {
        var worker = Resolve<MissedPunchNotificationWorker>();
        var now = new DateTime(2026, 10, 19, 9, 0, 0);

        var sent = worker.NotifyTenant(1, now);

        sent.ShouldBe(5);
        _tenantSeen.ShouldBe(1);
        _service.Received(1).SendMissedPunchInAsync(now);
        _service.Received(1).SendMissedPunchOutAsync(now);
    }

    [Fact]
    public void Should_Tick_Every_Five_Minutes_Like_Legacy()
    {
        MissedPunchNotificationWorker.PeriodMinutes.ShouldBe(5);
    }
}
