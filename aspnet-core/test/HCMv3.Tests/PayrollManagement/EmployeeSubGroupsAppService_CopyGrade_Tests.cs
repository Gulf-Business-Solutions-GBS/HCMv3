using System;
using System.Linq;
using System.Threading.Tasks;
using Abp.UI;
using HCMv3.GeneralMasterInfo;
using HCMv3.PayrollManagement;
using HCMv3.PayrollManagement.Dto;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using Xunit;

namespace HCMv3.Tests.PayrollManagement;

/// <summary>
/// <see cref="EmployeeSubGroupsAppService.CopyGrade"/>: legacy "Copy Grade".
/// </summary>
// ReSharper disable once InconsistentNaming
public class EmployeeSubGroupsAppService_CopyGrade_Tests : PayrollManagementAppServiceTestBase
{
    private EmployeeSubGroupsAppService CreateAppService()
    {
        return CreateService(() => new EmployeeSubGroupsAppService(
            FakeRepository.For<EmployeeSubGroup>(Context),
            FakeRepository.For<TicketClass>(Context),
            CreateEmployeeSubGroupManager()));
    }

    private EmployeeSubGroup SeedSourceGrade()
    {
        var grade = AddGrade("SRC");
        grade.PayOvertime = true;
        grade.AutoPayAirTicket = true;
        grade.AirTicketPayType = AirTicketPayType.FixAmount;
        grade.MaxHealthReimburseAmount = 750;
        grade.HealthInsurancePeriod = CustomStartMonth.March;
        grade.MaxDependantAirTicketCount = 3;
        grade.MaxDependantHealthReimburseCount = 2;

        var tenantId = grade.TenantId;
        var start = new DateTime(2026, 1, 1);
        var end = new DateTime(2026, 12, 31);

        var absenceType = new AbsenceType { TenantId = tenantId, Code = "AT", NameEn = "Annual", NameAr = "Annual" };
        Context.AbsenceTypes.Add(absenceType);
        var dependantType = new DependantType { TenantId = tenantId, Code = "DT", NameEn = "Child", NameAr = "Child" };
        Context.DependantTypes.Add(dependantType);
        var benefitType = new BenefitType { TenantId = tenantId, Code = "BT", NameEn = "School", NameAr = "School" };
        Context.BenefitTypes.Add(benefitType);
        Context.SaveChanges();

        Context.EmployeeSubGroupAbsences.Add(new EmployeeSubGroupAbsence { TenantId = tenantId, EmployeeSubGroupId = grade.Id, AbsenceTypeId = absenceType.Id, StartDate = start, EndDate = end, TotalDays = 30, MaxLimitReachNotificationInDays = 7 });
        Context.EmployeeSubGroupAbsenceTypes.Add(new EmployeeSubGroupAbsenceType { TenantId = tenantId, EmployeeSubGroupId = grade.Id, AbsenceTypeId = absenceType.Id });
        Context.EmployeeSubGroupGratuities.Add(new EmployeeSubGroupGratuity { TenantId = tenantId, EmployeeSubGroupId = grade.Id, StartDate = start, EndDate = end, GratuityDays = 21, BasisDays = 365 });
        Context.EmployeeSubGroupTickets.Add(new EmployeeSubGroupTicket { TenantId = tenantId, EmployeeSubGroupId = grade.Id, TicketTypeId = 1, StartDate = start, EndDate = end, TicketCount = 1 });
        Context.EmployeeSubGroupHealthReimburses.Add(new EmployeeSubGroupHealthReimburse { TenantId = tenantId, EmployeeSubGroupId = grade.Id, StartDate = start, EndDate = end, DependantTypeId = dependantType.Id, Amount = 100 });
        Context.EmployeeSubGroupFunds.Add(new EmployeeSubGroupFund { TenantId = tenantId, EmployeeSubGroupId = grade.Id, FromPay = 0, ToPay = 1000, Percentage = 5 });
        Context.EmployeeSubGroupPayments.Add(new EmployeeSubGroupPayment { TenantId = tenantId, EmployeeSubGroupId = grade.Id, WageTypeId = 1, Amount = 250, PayInterval = PayInterval.Yearly, PayMonth = CustomStartMonth.June });
        Context.EmployeeSubGroupAssetAllowances.Add(new EmployeeSubGroupAssetAllowance { TenantId = tenantId, EmployeeSubGroupId = grade.Id, WageTypeId = 2, Amount = 30 });
        Context.EmployeeSubGroupBonuses.Add(new EmployeeSubGroupBonus { TenantId = tenantId, EmployeeSubGroupId = grade.Id, StartDate = start, EndDate = end, Percentage = 10 });
        Context.EmployeeSubGroupCommissions.Add(new EmployeeSubGroupCommission { TenantId = tenantId, EmployeeSubGroupId = grade.Id, WageTypeId = 3 });
        Context.EmployeeSubGroupWageTypes.Add(new EmployeeSubGroupWageType { TenantId = tenantId, EmployeeSubGroupId = grade.Id, WageTypeId = 4 });
        var benefit = new EmployeeSubGroupBenefit { TenantId = tenantId, EmployeeSubGroupId = grade.Id, BenefitTypeId = benefitType.Id, MaxAmount = 900 };
        Context.EmployeeSubGroupBenefits.Add(benefit);
        Context.SaveChanges();
        Context.EmployeeSubGroupBenefitDetails.Add(new EmployeeSubGroupBenefitDetail { TenantId = tenantId, EmployeeSubGroupBenefitId = benefit.Id, StartDate = start, EndDate = end, DependantTypeId = dependantType.Id, Amount = 300, AgeLimit = 18 });
        Context.SaveChanges();

        return grade;
    }

    [Fact]
    public async Task Should_Copy_Header_Fields_And_All_Tabs()
    {
        var source = SeedSourceGrade();
        var service = CreateAppService();

        var result = await service.CopyGrade(new CopyEmployeeSubGroupInput
        {
            SourceEmployeeSubGroupId = source.Id,
            TargetEmployeeGroupId = source.EmployeeGroupId,
            NameEn = "Copied Grade"
        });

        var copy = await Context.EmployeeSubGroups.SingleAsync(g => g.Id == result.Id);
        copy.NameEn.ShouldBe("Copied Grade");
        copy.NameAr.ShouldBe("Copied Grade");
        copy.Code.ShouldNotBe(source.Code);
        copy.PayOvertime.ShouldBeTrue();
        copy.AutoPayAirTicket.ShouldBeTrue();
        copy.AirTicketPayType.ShouldBe(AirTicketPayType.FixAmount);
        copy.MaxHealthReimburseAmount.ShouldBe(750);
        copy.HealthInsurancePeriod.ShouldBe(CustomStartMonth.March);
        copy.MaxDependantAirTicketCount.ShouldBe(3);
        copy.MaxDependantHealthReimburseCount.ShouldBe(2);

        Context.EmployeeSubGroupAbsences.Single(x => x.EmployeeSubGroupId == copy.Id).MaxLimitReachNotificationInDays.ShouldBe(7);
        Context.EmployeeSubGroupAbsenceTypes.Count(x => x.EmployeeSubGroupId == copy.Id).ShouldBe(1);
        Context.EmployeeSubGroupGratuities.Single(x => x.EmployeeSubGroupId == copy.Id).GratuityDays.ShouldBe(21);
        Context.EmployeeSubGroupTickets.Count(x => x.EmployeeSubGroupId == copy.Id).ShouldBe(1);
        Context.EmployeeSubGroupHealthReimburses.Count(x => x.EmployeeSubGroupId == copy.Id).ShouldBe(1);
        Context.EmployeeSubGroupFunds.Single(x => x.EmployeeSubGroupId == copy.Id).Percentage.ShouldBe(5);
        Context.EmployeeSubGroupPayments.Single(x => x.EmployeeSubGroupId == copy.Id).PayMonth.ShouldBe(CustomStartMonth.June);
        Context.EmployeeSubGroupAssetAllowances.Count(x => x.EmployeeSubGroupId == copy.Id).ShouldBe(1);
        Context.EmployeeSubGroupBonuses.Count(x => x.EmployeeSubGroupId == copy.Id).ShouldBe(1);
        Context.EmployeeSubGroupCommissions.Count(x => x.EmployeeSubGroupId == copy.Id).ShouldBe(1);
        Context.EmployeeSubGroupWageTypes.Count(x => x.EmployeeSubGroupId == copy.Id).ShouldBe(1);

        var copiedBenefit = Context.EmployeeSubGroupBenefits.Single(x => x.EmployeeSubGroupId == copy.Id);
        copiedBenefit.MaxAmount.ShouldBe(900);
        Context.EmployeeSubGroupBenefitDetails.Single(x => x.EmployeeSubGroupBenefitId == copiedBenefit.Id).AgeLimit.ShouldBe(18);
    }

    [Fact]
    public async Task Should_Skip_Tabs_That_Are_Not_Selected()
    {
        var source = SeedSourceGrade();
        var service = CreateAppService();

        var result = await service.CopyGrade(new CopyEmployeeSubGroupInput
        {
            SourceEmployeeSubGroupId = source.Id,
            TargetEmployeeGroupId = source.EmployeeGroupId,
            NameEn = "Partial Copy",
            CopyLeave = false,
            CopyPayment = false,
            CopyBenefit = false
        });

        Context.EmployeeSubGroupAbsences.Count(x => x.EmployeeSubGroupId == result.Id).ShouldBe(0);
        Context.EmployeeSubGroupPayments.Count(x => x.EmployeeSubGroupId == result.Id).ShouldBe(0);
        Context.EmployeeSubGroupBenefits.Count(x => x.EmployeeSubGroupId == result.Id).ShouldBe(0);
        Context.EmployeeSubGroupGratuities.Count(x => x.EmployeeSubGroupId == result.Id).ShouldBe(1);
        Context.EmployeeSubGroupFunds.Count(x => x.EmployeeSubGroupId == result.Id).ShouldBe(1);
    }

    [Fact]
    public async Task Should_Put_Copy_In_Target_Profile_And_Keep_Source_Unchanged()
    {
        var source = SeedSourceGrade();
        var targetGroup = new EmployeeGroup { TenantId = source.TenantId, Code = "TGT", NameEn = "Target", NameAr = "Target" };
        Context.EmployeeGroups.Add(targetGroup);
        Context.SaveChanges();
        var service = CreateAppService();

        var result = await service.CopyGrade(new CopyEmployeeSubGroupInput
        {
            SourceEmployeeSubGroupId = source.Id,
            TargetEmployeeGroupId = targetGroup.Id,
            NameEn = "Moved Copy",
            NameAr = "نسخة"
        });

        var copy = await Context.EmployeeSubGroups.SingleAsync(g => g.Id == result.Id);
        copy.EmployeeGroupId.ShouldBe(targetGroup.Id);
        copy.NameAr.ShouldBe("نسخة");
        Context.EmployeeSubGroupFunds.Count(x => x.EmployeeSubGroupId == source.Id).ShouldBe(1);
    }

    [Fact]
    public async Task Should_Throw_When_Name_Already_Used()
    {
        var source = SeedSourceGrade();
        var service = CreateAppService();

        await Should.ThrowAsync<UserFriendlyException>(() => service.CopyGrade(new CopyEmployeeSubGroupInput
        {
            SourceEmployeeSubGroupId = source.Id,
            TargetEmployeeGroupId = source.EmployeeGroupId,
            NameEn = source.NameEn
        }));
    }
}
