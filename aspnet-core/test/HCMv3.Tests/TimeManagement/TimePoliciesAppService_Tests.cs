using System.Linq;
using System.Threading.Tasks;
using Abp.UI;
using HCMv3.TimeManagement;
using HCMv3.TimeManagement.Dto;
using Shouldly;
using Xunit;

namespace HCMv3.Tests.TimeManagement;

// ReSharper disable once InconsistentNaming
public class TimePoliciesAppService_Tests : TimeManagementAppServiceTestBase
{
    private TimePoliciesAppService CreateAppService()
    {
        return CreateService(() => new TimePoliciesAppService(FakeRepository.For<TimePolicy>(Context)));
    }

    [Fact]
    public async Task Should_Create_TimePolicy()
    {
        var service = CreateAppService();

        await service.CreateOrEdit(new CreateOrEditTimePolicyDto
        {
            Code = "TP1",
            NameEn = "Standard Policy",
            NameAr = "السياسة القياسية",
            ShouldSignIn = true,
            ShouldSignOut = true,
            CalcLateInAfterTolerance = true,
            LateInTolerance = 15,
            TimeEventRule = TimeEventRule.FirstInLastOut,
            TimeMgmtStatus = TimeMgmtStatus.ActualTime,
            MonthlyToleranceType = MonthlyToleranceType.CalcMonthlyToleranceOnActual
        });

        var result = await service.GetAll(new GetAllTimePoliciesInput());
        result.TotalCount.ShouldBe(1);
        result.Items[0].NameEn.ShouldBe("Standard Policy");
        result.Items[0].LateInTolerance.ShouldBe(15);
        result.Items[0].TimeEventRule.ShouldBe(TimeEventRule.FirstInLastOut);
    }

    [Fact]
    public async Task Should_Throw_On_Duplicate_Code()
    {
        var service = CreateAppService();

        await service.CreateOrEdit(new CreateOrEditTimePolicyDto
        {
            Code = "TP2",
            NameEn = "Policy A",
            NameAr = "السياسة أ"
        });

        await Should.ThrowAsync<UserFriendlyException>(async () =>
            await service.CreateOrEdit(new CreateOrEditTimePolicyDto
            {
                Code = "TP2",
                NameEn = "Policy B",
                NameAr = "السياسة ب"
            }));
    }

    private async Task<int> CreateSourcePolicyAsync(TimePoliciesAppService service)
    {
        await service.CreateOrEdit(new CreateOrEditTimePolicyDto
        {
            Code = "7",
            NameEn = "Source",
            NameAr = "المصدر",
            ShouldSignIn = true,
            ShouldBreakSignOut = true,
            CalcEarlyOutAfterTolerance = true,
            LateInTolerance = 10,
            BreakEarlyOutTolerance = 4,
            ClockInLimit = 120,
            BreakOutLimit = 30,
            MonthlyToleranceType = MonthlyToleranceType.CalcMonthlyTolearnceOnDed,
            MonthlyAfterTolerance = 60,
            MonthlyLateInTolerance = 45,
            TimeEventRule = TimeEventRule.LastInLastOut,
            TimeMgmtStatus = TimeMgmtStatus.FlexiTime,
            OTMinLimit = 20,
            MarkWeekoffOnHoliday = true,
            AllowPunchOutFromWorkLocationOnly = true,
            AllowPunchInFromExtWorklocation = true,
            IsFaceRequired = true,
            IsMissedPunchOutNotiEnabled = true,
            MissedPunchOutNotiTimeLimit = 25
        });

        return Context.TimePolicies.Single(t => t.NameEn == "Source").Id;
    }

    [Fact]
    public async Task Should_Copy_TimePolicy_With_All_Settings_And_New_Code()
    {
        var service = CreateAppService();
        var sourceId = await CreateSourcePolicyAsync(service);

        await service.Copy(new CopyTimePolicyInput { TimePolicyId = sourceId, NameEn = " Copy ", NameAr = "نسخة" });

        var copy = Context.TimePolicies.Single(t => t.NameEn == "Copy");
        copy.Id.ShouldNotBe(sourceId);
        copy.Code.ShouldBe("8");
        copy.NameAr.ShouldBe("نسخة");
        copy.ShouldSignIn.ShouldBeTrue();
        copy.ShouldBreakSignOut.ShouldBeTrue();
        copy.CalcEarlyOutAfterTolerance.ShouldBeTrue();
        copy.LateInTolerance.ShouldBe(10);
        copy.BreakEarlyOutTolerance.ShouldBe(4);
        copy.ClockInLimit.ShouldBe(120);
        copy.BreakOutLimit.ShouldBe(30);
        copy.MonthlyToleranceType.ShouldBe(MonthlyToleranceType.CalcMonthlyTolearnceOnDed);
        copy.MonthlyAfterTolerance.ShouldBe(60);
        copy.MonthlyLateInTolerance.ShouldBe(45);
        copy.TimeEventRule.ShouldBe(TimeEventRule.LastInLastOut);
        copy.TimeMgmtStatus.ShouldBe(TimeMgmtStatus.FlexiTime);
        copy.OTMinLimit.ShouldBe(20);
        copy.MarkWeekoffOnHoliday.ShouldBeTrue();
        copy.AllowPunchOutFromWorkLocationOnly.ShouldBeTrue();
        copy.AllowPunchInFromExtWorklocation.ShouldBeTrue();
        copy.IsFaceRequired.ShouldBeTrue();
        copy.IsMissedPunchOutNotiEnabled.ShouldBeTrue();
        copy.MissedPunchOutNotiTimeLimit.ShouldBe(25);
    }

    [Fact]
    public async Task Should_Use_NameEn_As_NameAr_When_Copy_NameAr_Is_Blank()
    {
        var service = CreateAppService();
        var sourceId = await CreateSourcePolicyAsync(service);

        await service.Copy(new CopyTimePolicyInput { TimePolicyId = sourceId, NameEn = "Copy 2" });

        Context.TimePolicies.Single(t => t.NameEn == "Copy 2").NameAr.ShouldBe("Copy 2");
    }

    [Fact]
    public async Task Should_Not_Copy_TimePolicy_To_An_Existing_Name()
    {
        var service = CreateAppService();
        var sourceId = await CreateSourcePolicyAsync(service);

        await Should.ThrowAsync<UserFriendlyException>(async () =>
            await service.Copy(new CopyTimePolicyInput { TimePolicyId = sourceId, NameEn = "Source", NameAr = "جديد" }));

        Context.TimePolicies.Count().ShouldBe(1);
    }
}
