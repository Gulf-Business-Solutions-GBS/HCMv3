using System.Linq;
using System.Threading.Tasks;
using Abp.UI;
using HCMv3.TravelManagement;
using HCMv3.TravelManagement.Dto;
using Shouldly;
using Xunit;

namespace HCMv3.Tests.TravelManagement;

// ReSharper disable once InconsistentNaming
public class TravelTypesAppService_Tests : TravelManagementAppServiceTestBase
{
    private TravelTypesAppService CreateAppService()
    {
        return CreateService(() => new TravelTypesAppService(
            FakeRepository.For<TravelType>(Context),
            FakeRepository.For<HCMv3.PayrollManagement.WageType>(Context),
            FakeRepository.For<HCMv3.GeneralMasterInfo.OvertimeType>(Context),
            FakeRepository.For<HCMv3.PayrollManagement.AbsenceType>(Context),
            FakeRepository.For<HCMv3.PayrollManagement.TicketType>(Context),
            FakeRepository.For<HCMv3.GeneralMasterInfo.LoanType>(Context)));
    }

    [Fact]
    public async Task Should_Create_And_Retrieve_TravelType_With_WageType()
    {
        var wageTypeId = CreateWageType();
        var service = CreateAppService();

        await service.CreateOrEdit(new CreateOrEditTravelTypeDto
        {
            NameEn = "Business Travel",
            NameAr = "سفر عمل",
            WageTypeId = wageTypeId
        });

        var result = await service.GetAll(new GetAllTravelTypesInput());
        result.TotalCount.ShouldBe(1);
        result.Items[0].NameEn.ShouldBe("Business Travel");
        result.Items[0].WageTypeId.ShouldBe(wageTypeId);
        result.Items[0].Code.ShouldNotBeNullOrEmpty();
    }

    [Fact]
    public async Task Should_Throw_When_NameEn_Duplicate()
    {
        var service = CreateAppService();

        await service.CreateOrEdit(new CreateOrEditTravelTypeDto { NameEn = "Local", NameAr = "Local" });

        await Should.ThrowAsync<UserFriendlyException>(() =>
            service.CreateOrEdit(new CreateOrEditTravelTypeDto { NameEn = "Local", NameAr = "Other" }));
    }

    [Fact]
    public async Task Should_Update_TravelType()
    {
        var service = CreateAppService();

        await service.CreateOrEdit(new CreateOrEditTravelTypeDto { NameEn = "Old", NameAr = "Old" });
        var list = await service.GetAll(new GetAllTravelTypesInput());
        var id = list.Items[0].Id;

        await service.CreateOrEdit(new CreateOrEditTravelTypeDto { Id = id, NameEn = "New", NameAr = "New" });

        var edited = await service.GetTravelTypeForEdit(new Abp.Application.Services.Dto.EntityDto(id));
        edited.TravelType.NameEn.ShouldBe("New");
    }

    private int CreateWageType(string code, System.Action<HCMv3.PayrollManagement.WageType> configure = null)
    {
        var wageType = new HCMv3.PayrollManagement.WageType
        {
            TenantId = 1,
            Code = code,
            NameEn = "WT " + code,
            NameAr = "WT " + code,
            PayrollOrder = 1,
            Status = true,
            BillingType = HCMv3.PayrollManagement.BillingType.Earning
        };
        configure?.Invoke(wageType);
        Context.WageTypes.Add(wageType);
        Context.SaveChanges();
        return wageType.Id;
    }

    [Fact]
    public async Task Should_Offer_Only_Free_Active_Earning_Wage_Types()
    {
        // Legacy TravelType.TravelTypeWageType (TravelType.cs lines 59-91).
        var eligible = CreateWageType("5001");
        CreateWageType("5002", w => w.Status = false);
        CreateWageType("5003", w => w.BillingType = HCMv3.PayrollManagement.BillingType.Deduction);
        CreateWageType("5004", w => w.IncludeInBasicPay = true);
        CreateWageType("5005", w => w.IncludeInCalculatedPay = true);
        CreateWageType("5006", w => w.IncludeInArrearPay = true);
        CreateWageType("9000");
        var usedByOvertime = CreateWageType("5007");
        Context.OvertimeTypes.Add(new HCMv3.GeneralMasterInfo.OvertimeType
        {
            TenantId = 1, NameEn = "OT", NameAr = "OT", WageTypeId = usedByOvertime
        });
        Context.SaveChanges();

        var result = await CreateAppService().GetWageTypesForLookup(new Abp.Application.Services.Dto.NullableIdDto());

        result.Items.Select(w => w.Id).ShouldBe(new[] { eligible });
    }

    [Fact]
    public async Task Should_Keep_The_Travel_Types_Own_Wage_Type_In_The_List()
    {
        var eligible = CreateWageType("5001");
        var current = CreateWageType("5002", w => w.Status = false);

        var result = await CreateAppService().GetWageTypesForLookup(new Abp.Application.Services.Dto.NullableIdDto(current));

        result.Items.Select(w => w.Id).OrderBy(id => id).ShouldBe(new[] { eligible, current }.OrderBy(id => id));
    }
}
