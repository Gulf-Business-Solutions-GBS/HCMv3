using System;
using System.Threading.Tasks;
using HCMv3.GeneralMasterInfo;
using HCMv3.GeneralMasterInfo.Dto;
using Shouldly;
using Xunit;

namespace HCMv3.Tests.GeneralMasterInfo;

/// <summary>
/// The Detail tab of the Overtime Type page lists only that type's details (legacy showed OvertimeTypeDetail
/// inside its OvertimeType, not as a menu of its own).
/// </summary>
// ReSharper disable once InconsistentNaming
public class OvertimeTypeDetailsAppService_Tests : AppTestBase
{
    private readonly IOvertimeTypeDetailsAppService _appService;

    public OvertimeTypeDetailsAppService_Tests()
    {
        LoginAsDefaultTenantAdmin();
        _appService = Resolve<IOvertimeTypeDetailsAppService>();
    }

    private int TenantId => AbpSession.TenantId ?? 1;

    private int CreateTypeWithDetail(string code, double rate)
    {
        OvertimeType type = null;
        UsingDbContext(context =>
        {
            type = context.Set<OvertimeType>().Add(new OvertimeType
            {
                TenantId = TenantId,
                Code = code,
                NameEn = code,
                NameAr = code,
                OvertimeRate = 1.5
            }).Entity;
            context.SaveChanges();

            context.Set<OvertimeTypeDetail>().Add(new OvertimeTypeDetail
            {
                TenantId = TenantId,
                OvertimeTypeId = type.Id,
                StartDate = new DateTime(2024, 1, 1),
                EndDate = new DateTime(2024, 12, 31),
                OvertimeRateType = OvertimeRateType.Fixed,
                Rate = rate
            });
        });
        return type.Id;
    }

    [Fact]
    public async Task Should_List_Only_The_Details_Of_The_Given_Overtime_Type()
    {
        // Arrange
        var typeId = CreateTypeWithDetail("OTD100", rate: 2.5);
        CreateTypeWithDetail("OTD200", rate: 9);

        // Act
        var result = await _appService.GetAll(new GetAllOvertimeTypeDetailsInput { OvertimeTypeId = typeId });

        // Assert
        result.TotalCount.ShouldBe(1);
        result.Items[0].OvertimeTypeId.ShouldBe(typeId);
        result.Items[0].Rate.ShouldBe(2.5);
    }

    [Fact]
    public async Task Should_List_All_Details_When_No_Overtime_Type_Is_Given()
    {
        // Arrange
        CreateTypeWithDetail("OTD300", rate: 1);
        CreateTypeWithDetail("OTD400", rate: 2);

        // Act
        var result = await _appService.GetAll(new GetAllOvertimeTypeDetailsInput { MaxResultCount = 1000 });

        // Assert
        result.TotalCount.ShouldBeGreaterThanOrEqualTo(2);
    }
}
