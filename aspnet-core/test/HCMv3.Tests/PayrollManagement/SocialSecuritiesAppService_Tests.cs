using System;
using System.Linq;
using System.Threading.Tasks;
using Abp.Application.Services.Dto;
using Abp.UI;
using HCMv3.PayrollManagement;
using HCMv3.PayrollManagement.Dto;
using Shouldly;
using Xunit;

namespace HCMv3.Tests.PayrollManagement;

// ReSharper disable once InconsistentNaming
public class SocialSecuritiesAppService_Tests : PayrollManagementAppServiceTestBase
{
    private SocialSecuritiesAppService CreateAppService()
    {
        return CreateService(() => new SocialSecuritiesAppService(
            FakeRepository.For<SocialSecurity>(Context),
            FakeRepository.For<SocialSecurityDetail>(Context),
            FakeRepository.For<SocialSecurityMaritalAllowance>(Context),
            FakeRepository.For<SocialSecurityEducationAllowance>(Context),
            FakeRepository.For<SocialSecurityRule>(Context)));
    }

    private int CreateNationality(string code)
    {
        var entity = new HCMv3.GeneralMasterInfo.Nationality { TenantId = AbpSession.TenantId ?? 1, Code = code, NameEn = code, NameAr = code };
        Context.Nationalities.Add(entity);
        Context.SaveChanges();
        return entity.Id;
    }

    private static CreateOrEditSocialSecurityDto NewInput(int nationalityId)
    {
        return new CreateOrEditSocialSecurityDto
        {
            NationalityId = nationalityId,
            EarningsCap = 5000,
            StartDate = new DateTime(2025, 1, 1),
            EndDate = new DateTime(2025, 12, 31),
            ChildAllowance = 100,
            SpecialNeedChildAllowance = 200
        };
    }

    private void AddDetail(int socialSecurityId, double minEarnings, double maxEarnings)
    {
        Context.SocialSecurityDetails.Add(new SocialSecurityDetail
        {
            TenantId = AbpSession.TenantId ?? 1,
            SocialSecurityId = socialSecurityId,
            MinEarnings = minEarnings,
            MaxEarnings = maxEarnings
        });
        Context.SaveChanges();
    }

    [Fact]
    public async Task Should_Create_SocialSecurity()
    {
        var nationalityId = CreateNationality("N1");
        var service = CreateAppService();

        await service.CreateOrEdit(NewInput(nationalityId));

        var result = await service.GetAll(new GetAllSocialSecuritiesInput());
        result.TotalCount.ShouldBe(1);
        result.Items[0].NationalityId.ShouldBe(nationalityId);
    }

    [Fact]
    public async Task Should_Return_New_Id_When_Creating()
    {
        var nationalityId = CreateNationality("N3");
        var service = CreateAppService();

        var id = await service.CreateOrEdit(NewInput(nationalityId));

        id.ShouldBeGreaterThan(0);
        Context.SocialSecurities.Single().Id.ShouldBe(id);
    }

    [Fact]
    public async Task Should_Return_Same_Id_When_Editing()
    {
        var nationalityId = CreateNationality("N4");
        var service = CreateAppService();
        var id = await service.CreateOrEdit(NewInput(nationalityId));

        var input = NewInput(nationalityId);
        input.Id = id;
        input.EarningsCap = 7500;
        var editedId = await service.CreateOrEdit(input);

        editedId.ShouldBe(id);
        Context.SocialSecurities.Single().EarningsCap.ShouldBe(7500);
    }

    [Fact]
    public async Task Should_Throw_When_EndDate_Before_StartDate()
    {
        var nationalityId = CreateNationality("N2");
        var service = CreateAppService();

        await Should.ThrowAsync<UserFriendlyException>(async () =>
            await service.CreateOrEdit(new CreateOrEditSocialSecurityDto
            {
                NationalityId = nationalityId,
                StartDate = new DateTime(2025, 12, 31),
                EndDate = new DateTime(2025, 1, 1)
            }));
    }

    [Fact]
    public async Task Should_Delete_Child_Rows_With_SocialSecurity()
    {
        var service = CreateAppService();
        var deletedId = await service.CreateOrEdit(NewInput(CreateNationality("N5")));
        var keptId = await service.CreateOrEdit(NewInput(CreateNationality("N6")));
        AddDetail(deletedId, 0, 1000);
        AddDetail(deletedId, 1001, 2000);
        AddDetail(keptId, 0, 1000);

        await service.Delete(new EntityDto(deletedId));

        Context.SocialSecurities.Select(s => s.Id).ToList().ShouldBe(new[] { keptId });
        Context.SocialSecurityDetails.Select(d => d.SocialSecurityId).ToList().ShouldBe(new[] { keptId });
    }
}
