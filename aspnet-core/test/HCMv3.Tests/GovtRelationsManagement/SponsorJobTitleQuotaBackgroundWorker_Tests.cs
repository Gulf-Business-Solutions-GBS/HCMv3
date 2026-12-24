using System.Threading.Tasks;
using Castle.MicroKernel.Registration;
using HCMv3.GovtRelationsManagement;
using HCMv3.GovtRelationsManagement.Services;
using NSubstitute;
using Shouldly;
using Xunit;

namespace HCMv3.Tests.GovtRelationsManagement;

/// <summary>
/// The daily sponsor / government job title quota recount (legacy Hangfire job CalculateSponsorJobTitleQuota).
/// The counting lives in <see cref="IQuotaService"/>; the worker's job is to run it per tenant, in that
/// tenant's context.
/// </summary>
// ReSharper disable once InconsistentNaming
public class SponsorJobTitleQuotaBackgroundWorker_Tests : AppTestBase
{
    private readonly IQuotaService _service = Substitute.For<IQuotaService>();
    private int? _tenantSeen;

    public SponsorJobTitleQuotaBackgroundWorker_Tests()
    {
        _service.CalculateSponsorJobTitleQuotaAsync().Returns(_ =>
        {
            _tenantSeen = Resolve<Abp.Runtime.Session.IAbpSession>().TenantId;
            return Task.CompletedTask;
        });

        LocalIocManager.IocContainer.Register(
            Component.For<IQuotaService>().Instance(_service).IsDefault());
    }

    [Fact]
    public void Should_Recount_In_The_Tenants_Own_Session()
    {
        var worker = Resolve<SponsorJobTitleQuotaBackgroundWorker>();

        worker.CalculateForTenant(1);

        _tenantSeen.ShouldBe(1);
        _service.Received(1).CalculateSponsorJobTitleQuotaAsync();
    }
}
