using System;
using System.Linq;
using Abp.Dependency;
using Abp.Domain.Repositories;
using Abp.Domain.Uow;
using Abp.Runtime.Session;
using Abp.Threading;
using Abp.Threading.Timers;
using Abp.Timing;
using HCMv3.BackgroundJobs;
using HCMv3.HcmNotifications.MissedPunch;
using HCMv3.MultiTenancy;

namespace HCMv3.TimeManagement;

/// <summary>
/// The missed punch-in / punch-out notices of the Time Policy "Notification" settings -- legacy
/// <c>HCM10.Web/Startup.cs</c> lines 95-107, the two Hangfire jobs <c>SendMissedPunchInEmail</c> and
/// <c>SendMissedPunchOutEmail</c>, every 5 minutes.
///
/// <para>
/// Legacy switched the jobs on with the web.config key <c>EnablePunchInOutEmail</c>. There is no such key here:
/// the worker always ticks, and a tenant gets nothing until a Time Policy has a notification switched on AND a
/// Notification Config named <c>MissedPunchIn</c> / <c>MissedPunchOut</c> exists.
/// </para>
/// </summary>
public class MissedPunchNotificationWorker : RecordedPeriodicBackgroundWorkerBase, ISingletonDependency
{
    /// <summary>Legacy <c>Cron.MinuteInterval(5)</c>.</summary>
    public const int PeriodMinutes = 5;

    private readonly IUnitOfWorkManager _unitOfWorkManager;
    private readonly IRepository<Tenant> _tenantRepository;
    private readonly IMissedPunchNotificationService _notificationService;
    private readonly IAbpSession _abpSession;

    public MissedPunchNotificationWorker(
        AbpTimer timer,
        IUnitOfWorkManager unitOfWorkManager,
        IRepository<Tenant> tenantRepository,
        IMissedPunchNotificationService notificationService,
        IAbpSession abpSession)
        : base(timer)
    {
        _unitOfWorkManager = unitOfWorkManager;
        _tenantRepository = tenantRepository;
        _notificationService = notificationService;
        _abpSession = abpSession;

        Timer.Period = PeriodMinutes * 60 * 1000;
        Timer.RunOnStart = false;

        LocalizationSourceName = HCMv3Consts.LocalizationSourceName;
    }

    protected override void DoRecordedWork()
    {
        var tenantIds = _unitOfWorkManager.WithUnitOfWork(() =>
            _tenantRepository.GetAll().Where(t => t.IsActive).Select(t => t.Id).ToList());

        foreach (var tenantId in tenantIds)
        {
            try
            {
                NotifyTenant(tenantId, Clock.Now);
            }
            catch (Exception ex)
            {
                // One tenant's failure must not stop the others.
                Logger.Error("Missed punch notification failed for tenant " + tenantId + ": " + ex.Message, ex);
            }
        }
    }

    /// <summary>Public so a test can drive one tenant without waiting for the timer. Returns notices sent.</summary>
    public int NotifyTenant(int tenantId, DateTime now)
    {
        using (_abpSession.Use(tenantId, null))
        {
            return _unitOfWorkManager.WithUnitOfWork(() =>
            {
                using (_unitOfWorkManager.Current.SetTenantId(tenantId))
                {
                    return AsyncHelper.RunSync(() => _notificationService.SendMissedPunchInAsync(now))
                           + AsyncHelper.RunSync(() => _notificationService.SendMissedPunchOutAsync(now));
                }
            });
        }
    }
}
