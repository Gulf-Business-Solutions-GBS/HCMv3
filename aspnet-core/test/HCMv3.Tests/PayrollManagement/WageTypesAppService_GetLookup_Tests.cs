using System.Linq;
using System.Threading.Tasks;
using HCMv3.PayrollManagement;
using HCMv3.PayrollManagement.Dto;
using Shouldly;
using Xunit;

namespace HCMv3.Tests.PayrollManagement;

/// <summary>
/// <see cref="WageTypesAppService.GetLookup"/>: the legacy Grade
/// tab lookup filters.
/// </summary>
// ReSharper disable once InconsistentNaming
public class WageTypesAppService_GetLookup_Tests : PayrollManagementAppServiceTestBase
{
    private WageTypesAppService CreateAppService()
    {
        return CreateService(() => new WageTypesAppService(FakeRepository.For<WageType>(Context)));
    }

    private void SeedWageTypes()
    {
        AddWageType("B1", includeInBasicPay: true);                                  // basic earning
        AddWageType("BC", includeInBasicPay: true, includeInCalculatedPay: true);    // basic + calculated earning
        AddWageType("C1", includeInCalculatedPay: true);                             // calculated earning
        AddWageType("D1", BillingType.Deduction);                                    // plain deduction
        AddWageType("AR", includeInBasicPay: true, includeInArrearPay: true);        // arrear: never listed
        AddWageType("IN", includeInBasicPay: true, status: false);                   // inactive: never listed
        AddWageType(WageTypeLookupFilters.SystemWageTypeCode, includeInBasicPay: true); // system: never listed
    }

    private async Task<string[]> GetCodesAsync(WageTypeLookupPurpose purpose)
    {
        var result = await CreateAppService().GetLookup(new GetWageTypeLookupInput { Purpose = purpose });
        return result.Items.Select(w => w.Code).OrderBy(c => c).ToArray();
    }

    [Fact]
    public async Task Should_List_All_WageTypes_When_No_Purpose()
    {
        SeedWageTypes();

        (await GetCodesAsync(WageTypeLookupPurpose.None)).Length.ShouldBe(7);
    }

    [Fact]
    public async Task Should_List_Basic_Earnings_For_Payment()
    {
        SeedWageTypes();

        (await GetCodesAsync(WageTypeLookupPurpose.SubGroupPayment)).ShouldBe(new[] { "B1", "BC" });
    }

    [Fact]
    public async Task Should_List_Plain_Deductions_For_AssetAllowance()
    {
        SeedWageTypes();

        (await GetCodesAsync(WageTypeLookupPurpose.SubGroupAssetAllowance)).ShouldBe(new[] { "D1" });
    }

    [Fact]
    public async Task Should_List_Calculated_Earnings_For_Commission()
    {
        SeedWageTypes();

        (await GetCodesAsync(WageTypeLookupPurpose.SubGroupCommission)).ShouldBe(new[] { "BC", "C1" });
    }

    [Fact]
    public async Task Should_List_Basic_Not_Calculated_Earnings_For_WageType_Tab()
    {
        SeedWageTypes();

        (await GetCodesAsync(WageTypeLookupPurpose.SubGroupWageType)).ShouldBe(new[] { "B1" });
    }
}
