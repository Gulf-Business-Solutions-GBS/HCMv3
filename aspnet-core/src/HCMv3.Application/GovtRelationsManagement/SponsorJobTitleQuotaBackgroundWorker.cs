using System;
using System.Linq;
using Abp.Dependency;
using Abp.Domain.Repositories;
using Abp.Domain.Uow;
using Abp.Runtime.Session;
using Abp.Threading;
using Abp.Threading.Timers;
using HCMv3.BackgroundJobs;
using HCMv3.GovtRelationsManagement.Services;
using HCMv3.MultiTenancy;

namespace HCMv3.GovtRelationsManagement;

/// <summary>
/// The daily recount of the sponsor / government job title quota -- legacy <c>HCM10.Web/Startup.cs</c> lines
/// 110-116, the Hangfire job <c>CalculateSponsorJobTitleQuota</c> on <c>Cron.DayInterval(1)</c>.
///
/// <para>
/// Legacy added the job only when <c>ManagePersonnelSettings.EnableSponsorGovtJobTitleQuota</c> was on and
/// removed it otherwise. That is a per-tenant setting here, so the worker always ticks and
/// <see cref="IQuotaService.CalculateSponsorJobTitleQuotaAsync"/> does nothing for a tenant with it off.
/// </para>
/// <para>
/// The recount is what keeps the "used" counters right as assignments start and end with the calendar: saving
/// an Employee Sponsor only counts it when its dates cover the day it is saved.
/// </para>
/// </summary>
public class SponsorJobTitleQuotaBackgroundWorker : RecordedPeriodicBackgroundWorkerBase, ISingletonDependency
{
    /// <summary>Legacy <c>Cron.DayInterval(1)</c>.</summary>
    private const int CheckPeriodAsMilliseconds = 24 * 60 * 60 * 1000;

    private readonly IUnitOfWorkManager _unitOfWorkManager;
    private readonly IRepository<Tenant> _tenantRepository;
    private readonly IQuotaService _quotaService;
    private readonly IAbpSession _abpSession;

    public SponsorJobTitleQuotaBackgroundWorker(
        AbpTimer timer,
        IUnitOfWorkManager unitOfWorkManager,
        IRepository<Tenant> tenantRepository,
        IQuotaService quotaService,
        IAbpSession abpSession)
        : base(timer)
    {
        _unitOfWorkManager = unitOfWorkManager;
        _tenantRepository = tenantRepository;
        _quotaService = quotaService;
        _abpSession = abpSession;

        Timer.Period = CheckPeriodAsMilliseconds;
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
                CalculateForTenant(tenantId);
            }
            catch (Exception ex)
            {
                // One tenant's failure must not stop the others.
                Logger.Error("Sponsor job title quota recount failed for tenant " + tenantId + ": " + ex.Message, ex);
            }
        }
    }

    /// <summary>Public so a test can drive one tenant without waiting for the timer.</summary>
    public void CalculateForTenant(int tenantId)
    {
        using (_abpSession.Use(tenantId, null))
        {
            _unitOfWorkManager.WithUnitOfWork(() =>
            {
                using (_unitOfWorkManager.Current.SetTenantId(tenantId))
                {
                    AsyncHelper.RunSync(() => _quotaService.CalculateSponsorJobTitleQuotaAsync());
                }
            });
        }
    }
}
