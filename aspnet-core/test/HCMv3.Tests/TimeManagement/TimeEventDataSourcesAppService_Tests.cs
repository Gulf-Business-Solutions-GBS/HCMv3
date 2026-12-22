using System.Linq;
using System.Threading.Tasks;
using Abp.Application.Services.Dto;
using Abp.Runtime.Validation;
using Abp.UI;
using HCMv3.GeneralMasterInfo;
using HCMv3.TimeManagement;
using HCMv3.TimeManagement.Dto;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using Xunit;

namespace HCMv3.Tests.TimeManagement;

// ReSharper disable once InconsistentNaming
public class TimeEventDataSourcesAppService_Tests : AppTestBase
{
    private readonly ITimeEventDataSourcesAppService _appService;

    public TimeEventDataSourcesAppService_Tests()
    {
        LoginAsDefaultTenantAdmin();
        _appService = Resolve<ITimeEventDataSourcesAppService>();
    }

    private TimeEventDataSource CreateTestDataSource(string code, string nameEn, string nameAr = null)
    {
        TimeEventDataSource entity = null;
        UsingDbContext(context =>
        {
            entity = context.TimeEventDataSources.Add(new TimeEventDataSource
            {
                TenantId = AbpSession.TenantId ?? 1,
                Code = code,
                NameEn = nameEn,
                NameAr = nameAr ?? nameEn,
                IsActive = true
            }).Entity;
        });
        return entity;
    }

    private TimeAttAPI CreateTestTimeAttApi(string tokenUrl)
    {
        TimeAttAPI entity = null;
        UsingDbContext(context =>
        {
            entity = context.TimeAttAPIs.Add(new TimeAttAPI
            {
                TenantId = AbpSession.TenantId ?? 1,
                TokenUrl = tokenUrl,
                Username = "user1"
            }).Entity;
        });
        return entity;
    }

    private static CreateOrEditTimeEventDataSourceDto ValidDto(string code = "HO", string nameEn = "Head Office")
    {
        return new CreateOrEditTimeEventDataSourceDto
        {
            Code = code,
            NameEn = nameEn,
            NameAr = nameEn + " AR",
            IsActive = true,
            SourceType = TimeAttendanceSourceType.Database
        };
    }

    [Fact]
    public async Task Should_Create_TimeEventDataSource()
    {
        //Act
        await _appService.CreateOrEdit(ValidDto());

        //Assert
        UsingDbContext(context =>
        {
            var source = context.TimeEventDataSources.Single(d => d.Code == "HO");
            source.NameEn.ShouldBe("Head Office");
            source.NameAr.ShouldBe("Head Office AR");
            source.IsActive.ShouldBeTrue();
            source.SourceType.ShouldBe(TimeAttendanceSourceType.Database);
        });
    }

    [Fact]
    public async Task Should_Default_NameAr_From_NameEn_When_Blank()
    {
        //Arrange
        var dto = ValidDto("B1", "Branch One");
        dto.NameAr = null;

        //Act
        await _appService.CreateOrEdit(dto);

        //Assert
        UsingDbContext(context => context.TimeEventDataSources.Single(d => d.Code == "B1").NameAr.ShouldBe("Branch One"));
    }

    [Fact]
    public async Task Should_Throw_When_Code_Is_Blank()
    {
        var dto = ValidDto();
        dto.Code = "   ";

        // A blank code is rejected by DTO validation before the service runs.
        await Assert.ThrowsAsync<AbpValidationException>(async () => await _appService.CreateOrEdit(dto));
    }

    [Fact]
    public async Task Should_Throw_When_Code_Has_Leading_Or_Trailing_Spaces()
    {
        var dto = ValidDto();
        dto.Code = " HO ";

        await Assert.ThrowsAsync<UserFriendlyException>(async () => await _appService.CreateOrEdit(dto));
    }

    [Fact]
    public async Task Should_Throw_On_Duplicate_Code()
    {
        //Arrange
        CreateTestDataSource("DUP", "Existing");

        //Act & Assert
        await Assert.ThrowsAsync<UserFriendlyException>(async () =>
            await _appService.CreateOrEdit(ValidDto("DUP", "Another Name")));
    }

    [Fact]
    public async Task Should_Throw_On_Duplicate_NameEn()
    {
        //Arrange
        CreateTestDataSource("N1", "Same Name", "عربي");

        //Act & Assert
        await Assert.ThrowsAsync<UserFriendlyException>(async () =>
            await _appService.CreateOrEdit(ValidDto("N2", "Same Name")));
    }

    [Fact]
    public async Task Should_Throw_On_Duplicate_NameAr()
    {
        //Arrange
        CreateTestDataSource("A1", "English One", "نفس الاسم");
        var dto = ValidDto("A2", "English Two");
        dto.NameAr = "نفس الاسم";

        //Act & Assert
        await Assert.ThrowsAsync<UserFriendlyException>(async () => await _appService.CreateOrEdit(dto));
    }

    [Fact]
    public async Task Should_Throw_When_SourceType_Is_Not_Defined()
    {
        var dto = ValidDto();
        dto.SourceType = (TimeAttendanceSourceType)99;

        await Assert.ThrowsAsync<UserFriendlyException>(async () => await _appService.CreateOrEdit(dto));
    }

    [Fact]
    public async Task Should_Throw_When_BioTime_Has_No_TimeAttAPI()
    {
        var dto = ValidDto();
        dto.SourceType = TimeAttendanceSourceType.BioTimeAPI;

        await Assert.ThrowsAsync<UserFriendlyException>(async () => await _appService.CreateOrEdit(dto));
    }

    [Fact]
    public async Task Should_Create_BioTime_Source_With_TimeAttAPI()
    {
        //Arrange
        var api = CreateTestTimeAttApi("https://biotime.example/token");
        var dto = ValidDto("BIO", "BioTime Server");
        dto.SourceType = TimeAttendanceSourceType.BioTimeAPI;
        dto.TimeAttAPIId = api.Id;

        //Act
        await _appService.CreateOrEdit(dto);

        //Assert
        var result = await _appService.GetAll(new GetAllTimeEventDataSourcesInput { Filter = "BIO" });
        var item = result.Items.Single();
        item.SourceType.ShouldBe(TimeAttendanceSourceType.BioTimeAPI);
        item.TimeAttAPIId.ShouldBe(api.Id);
        item.TimeAttAPITokenUrl.ShouldBe("https://biotime.example/token");
    }

    [Fact]
    public async Task Should_Get_All_With_Filter()
    {
        //Arrange
        CreateTestDataSource("F1", "Alpha Source");
        CreateTestDataSource("F2", "Beta Source");

        //Act
        var result = await _appService.GetAll(new GetAllTimeEventDataSourcesInput { Filter = "Alpha" });

        //Assert
        result.TotalCount.ShouldBe(1);
        result.Items.Single().Code.ShouldBe("F1");
    }

    [Fact]
    public async Task Should_Get_TimeEventDataSource_For_Edit()
    {
        //Arrange
        var entity = CreateTestDataSource("E1", "Editable");

        //Act
        var output = await _appService.GetTimeEventDataSourceForEdit(new EntityDto(entity.Id));

        //Assert
        output.TimeEventDataSource.Id.ShouldBe(entity.Id);
        output.TimeEventDataSource.Code.ShouldBe("E1");
        output.TimeEventDataSource.IsActive.ShouldBeTrue();
    }

    [Fact]
    public async Task Should_Update_TimeEventDataSource()
    {
        //Arrange
        var entity = CreateTestDataSource("U1", "Old Name");

        //Act
        await _appService.CreateOrEdit(new CreateOrEditTimeEventDataSourceDto
        {
            Id = entity.Id,
            Code = "U1",
            NameEn = "New Name",
            NameAr = "اسم جديد",
            IsActive = false,
            SourceType = TimeAttendanceSourceType.Database
        });

        //Assert
        UsingDbContext(context =>
        {
            var source = context.TimeEventDataSources.Single(d => d.Id == entity.Id);
            source.NameEn.ShouldBe("New Name");
            source.IsActive.ShouldBeFalse();
        });
    }

    [Fact]
    public async Task Should_Delete_TimeEventDataSource()
    {
        //Arrange
        var entity = CreateTestDataSource("D1", "To Delete");

        //Act
        await _appService.Delete(new EntityDto(entity.Id));

        //Assert - soft delete
        UsingDbContext(context =>
            context.TimeEventDataSources.IgnoreQueryFilters().Single(d => d.Id == entity.Id).IsDeleted.ShouldBeTrue());
    }

    [Fact]
    public async Task Should_Not_Delete_TimeEventDataSource_Used_By_AccessUnit()
    {
        //Arrange
        var entity = CreateTestDataSource("D2", "In Use");
        UsingDbContext(context =>
        {
            context.AccessUnits.Add(new AccessUnit
            {
                TenantId = AbpSession.TenantId ?? 1,
                Code = "9001",
                NameEn = "Door",
                NameAr = "باب",
                TimeEventDataSourceId = entity.Id
            });
        });

        //Act & Assert
        await Assert.ThrowsAsync<UserFriendlyException>(async () => await _appService.Delete(new EntityDto(entity.Id)));
    }

    [Fact]
    public async Task Should_Get_TimeAttAPIs_For_Lookup()
    {
        //Arrange
        var api = CreateTestTimeAttApi("https://lookup.example/token");

        //Act
        var apis = await _appService.GetTimeAttAPIsForLookup();

        //Assert
        apis.ShouldContain(a => a.Id == api.Id && a.TokenUrl == "https://lookup.example/token");
    }
}
