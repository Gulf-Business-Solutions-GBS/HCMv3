using System.Linq;
using System.Threading.Tasks;
using Abp.Application.Services.Dto;
using Abp.Runtime.Validation;
using Abp.UI;
using HCMv3.GeneralMasterInfo;
using HCMv3.GeneralMasterInfo.Dto;
using HCMv3.TimeManagement;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using Xunit;

namespace HCMv3.Tests.GeneralMasterInfo;

// ReSharper disable once InconsistentNaming
public class AccessUnitsAppService_Tests : AppTestBase
{
    private readonly IAccessUnitsAppService _accessUnitsAppService;

    public AccessUnitsAppService_Tests()
    {
        LoginAsDefaultTenantAdmin();
        _accessUnitsAppService = Resolve<IAccessUnitsAppService>();
    }

    private TimeEventDataSource CreateTestDataSource(string code, string nameEn)
    {
        TimeEventDataSource entity = null;
        UsingDbContext(context =>
        {
            entity = context.TimeEventDataSources.Add(new TimeEventDataSource
            {
                TenantId = AbpSession.TenantId ?? 1,
                Code = code,
                NameEn = nameEn,
                NameAr = nameEn,
                IsActive = true
            }).Entity;
        });
        return entity;
    }

    private AccessUnit CreateTestAccessUnit(string code, string nameEn, string nameAr, string ip = "127.0.0.1",
        int? timeEventDataSourceId = null)
    {
        AccessUnit entity = null;
        UsingDbContext(context =>
        {
            entity = context.AccessUnits.Add(new AccessUnit
            {
                TenantId = AbpSession.TenantId ?? 1,
                Code = code,
                NameEn = nameEn,
                NameAr = nameAr,
                IPAddress = ip,
                TimeEventDataSourceId = timeEventDataSourceId
            }).Entity;
        });
        return entity;
    }

    [Fact]
    public async Task Should_Create_AccessUnit()
    {
        //Act
        await _accessUnitsAppService.CreateOrEdit(new CreateOrEditAccessUnitDto
        {
            Code = "100",
            NameEn = "Head Office",
            NameAr = "المكتب الرئيسي",
            IPAddress = "10.0.0.1"
        });

        //Assert
        UsingDbContext(context =>
        {
            var unit = context.AccessUnits.FirstOrDefault(a => a.Code == "100");
            unit.ShouldNotBeNull();
            unit.NameEn.ShouldBe("Head Office");
            unit.NameAr.ShouldBe("المكتب الرئيسي");
        });
    }

    [Fact]
    public async Task Should_Auto_Generate_Code_When_Blank()
    {
        //Arrange
        CreateTestAccessUnit("5", "Existing", "موجود");

        //Act - create without a code
        await _accessUnitsAppService.CreateOrEdit(new CreateOrEditAccessUnitDto
        {
            NameEn = "Auto Coded",
            NameAr = "مشفر تلقائيا"
        });

        //Assert - next numeric code = 6
        UsingDbContext(context =>
        {
            var unit = context.AccessUnits.FirstOrDefault(a => a.NameEn == "Auto Coded");
            unit.ShouldNotBeNull();
            unit.Code.ShouldBe("6");
        });
    }

    [Fact]
    public async Task Should_Throw_On_Duplicate_Code()
    {
        //Arrange
        CreateTestAccessUnit("200", "First", "الأول");

        //Act & Assert
        await Assert.ThrowsAsync<UserFriendlyException>(async () =>
            await _accessUnitsAppService.CreateOrEdit(new CreateOrEditAccessUnitDto
            {
                Code = "200",
                NameEn = "Second",
                NameAr = "الثاني"
            }));
    }

    [Fact]
    public async Task Should_Throw_On_Same_Name_IpAddress_And_DataSource()
    {
        //Arrange
        var source = CreateTestDataSource("DS1", "Head Office Devices");
        CreateTestAccessUnit("300", "Warehouse", "مستودع", "10.0.0.5", source.Id);

        //Act & Assert
        await Assert.ThrowsAsync<UserFriendlyException>(async () =>
            await _accessUnitsAppService.CreateOrEdit(new CreateOrEditAccessUnitDto
            {
                Code = "301",
                NameEn = "Warehouse",
                NameAr = "مستودع 2",
                IPAddress = "10.0.0.5",
                TimeEventDataSourceId = source.Id
            }));
    }

    [Fact]
    public async Task Should_Throw_On_Same_Name_And_IpAddress_Without_DataSource()
    {
        //Arrange
        CreateTestAccessUnit("310", "Lobby", "ردهة", "10.0.0.6");

        //Act & Assert
        await Assert.ThrowsAsync<UserFriendlyException>(async () =>
            await _accessUnitsAppService.CreateOrEdit(new CreateOrEditAccessUnitDto
            {
                Code = "311",
                NameEn = "Lobby",
                IPAddress = "10.0.0.6"
            }));
    }

    [Fact]
    public async Task Should_Allow_Same_Name_With_Different_IpAddress()
    {
        //Arrange
        CreateTestAccessUnit("320", "Gate", "بوابة", "10.0.0.7");

        //Act
        await _accessUnitsAppService.CreateOrEdit(new CreateOrEditAccessUnitDto
        {
            Code = "321",
            NameEn = "Gate",
            NameAr = "بوابة",
            IPAddress = "10.0.0.8"
        });

        //Assert
        UsingDbContext(context => context.AccessUnits.Count(a => a.NameEn == "Gate").ShouldBe(2));
    }

    [Fact]
    public async Task Should_Allow_Same_Name_And_IpAddress_With_Different_DataSource()
    {
        //Arrange
        var first = CreateTestDataSource("DS2", "Source Two");
        var second = CreateTestDataSource("DS3", "Source Three");
        CreateTestAccessUnit("330", "Dock", "رصيف", "10.0.0.9", first.Id);

        //Act
        await _accessUnitsAppService.CreateOrEdit(new CreateOrEditAccessUnitDto
        {
            Code = "331",
            NameEn = "Dock",
            IPAddress = "10.0.0.9",
            TimeEventDataSourceId = second.Id
        });

        //Assert
        UsingDbContext(context => context.AccessUnits.Count(a => a.NameEn == "Dock").ShouldBe(2));
    }

    [Fact]
    public async Task Should_Default_NameAr_From_NameEn_When_Blank()
    {
        //Act
        await _accessUnitsAppService.CreateOrEdit(new CreateOrEditAccessUnitDto
        {
            Code = "340",
            NameEn = "Reception"
        });

        //Assert
        UsingDbContext(context => context.AccessUnits.Single(a => a.Code == "340").NameAr.ShouldBe("Reception"));
    }

    [Fact]
    public async Task Should_Keep_NameAr_When_Given()
    {
        //Act
        await _accessUnitsAppService.CreateOrEdit(new CreateOrEditAccessUnitDto
        {
            Code = "341",
            NameEn = "Canteen",
            NameAr = "مقصف"
        });

        //Assert
        UsingDbContext(context => context.AccessUnits.Single(a => a.Code == "341").NameAr.ShouldBe("مقصف"));
    }

    [Fact]
    public async Task Should_Ignore_Non_Numeric_Codes_When_Auto_Generating_Code()
    {
        //Arrange
        CreateTestAccessUnit("7", "Numeric", "رقمي", "10.0.1.1");
        CreateTestAccessUnit("ZZ99", "Lettered", "حرفي", "10.0.1.2");

        //Act
        await _accessUnitsAppService.CreateOrEdit(new CreateOrEditAccessUnitDto { NameEn = "Next In Line" });

        //Assert
        UsingDbContext(context => context.AccessUnits.Single(a => a.NameEn == "Next In Line").Code.ShouldBe("8"));
    }

    [Fact]
    public async Task Should_Save_And_Return_TimeEventDataSource()
    {
        //Arrange
        var source = CreateTestDataSource("DS4", "Branch Devices");

        //Act
        await _accessUnitsAppService.CreateOrEdit(new CreateOrEditAccessUnitDto
        {
            Code = "350",
            NameEn = "Branch Door",
            IPAddress = "10.0.2.1",
            TimeEventDataSourceId = source.Id
        });

        //Assert
        var result = await _accessUnitsAppService.GetAll(new GetAllAccessUnitsInput { Filter = "Branch Door" });
        var item = result.Items.Single();
        item.TimeEventDataSourceId.ShouldBe(source.Id);
        item.TimeEventDataSourceName.ShouldBe("Branch Devices");

        var forEdit = await _accessUnitsAppService.GetAccessUnitForEdit(new EntityDto(item.Id));
        forEdit.AccessUnit.TimeEventDataSourceId.ShouldBe(source.Id);
    }

    [Fact]
    public async Task Should_Get_TimeEventDataSources_For_Lookup()
    {
        //Arrange
        CreateTestDataSource("B", "Second Source");
        CreateTestDataSource("A", "First Source");

        //Act
        var sources = await _accessUnitsAppService.GetTimeEventDataSourcesForLookup();

        //Assert - ordered by code
        sources.Select(s => s.Code).ShouldBe(new[] { "A", "B" });
        sources[0].NameEn.ShouldBe("First Source");
    }

    [Fact]
    public async Task Should_Get_All_With_Filter()
    {
        //Arrange
        CreateTestAccessUnit("400", "Alpha Site", "ألفا");
        CreateTestAccessUnit("401", "Beta Site", "بيتا");

        //Act
        var result = await _accessUnitsAppService.GetAll(new GetAllAccessUnitsInput { Filter = "Alpha" });

        //Assert
        result.TotalCount.ShouldBe(1);
        result.Items.Single().NameEn.ShouldBe("Alpha Site");
    }

    [Fact]
    public async Task Should_Get_AccessUnit_For_Edit()
    {
        //Arrange
        var entity = CreateTestAccessUnit("500", "Editable", "قابل للتعديل");

        //Act
        var output = await _accessUnitsAppService.GetAccessUnitForEdit(new EntityDto(entity.Id));

        //Assert
        output.AccessUnit.ShouldNotBeNull();
        output.AccessUnit.Id.ShouldBe(entity.Id);
        output.AccessUnit.NameEn.ShouldBe("Editable");
    }

    [Fact]
    public async Task Should_Update_AccessUnit()
    {
        //Arrange
        var entity = CreateTestAccessUnit("600", "Old Name", "اسم قديم");

        //Act
        await _accessUnitsAppService.CreateOrEdit(new CreateOrEditAccessUnitDto
        {
            Id = entity.Id,
            Code = "600",
            NameEn = "New Name",
            NameAr = "اسم جديد",
            IPAddress = "192.168.1.1"
        });

        //Assert
        UsingDbContext(context =>
        {
            var unit = context.AccessUnits.Single(a => a.Id == entity.Id);
            unit.NameEn.ShouldBe("New Name");
            unit.IPAddress.ShouldBe("192.168.1.1");
        });
    }

    [Fact]
    public async Task Should_Delete_AccessUnit()
    {
        //Arrange
        var entity = CreateTestAccessUnit("700", "To Delete", "للحذف");

        //Act
        await _accessUnitsAppService.Delete(new EntityDto(entity.Id));

        //Assert - FullAuditedEntity performs a soft delete (row remains with IsDeleted = true)
        UsingDbContext(context =>
        {
            var unit = context.AccessUnits.IgnoreQueryFilters().Single(a => a.Id == entity.Id);
            unit.IsDeleted.ShouldBeTrue();
        });
    }
}
