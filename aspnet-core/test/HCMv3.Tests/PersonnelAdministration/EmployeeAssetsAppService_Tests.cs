using System;
using System.Threading.Tasks;
using Abp.UI;
using HCMv3.GeneralMasterInfo;
using HCMv3.PersonnelAdministration;
using HCMv3.PersonnelAdministration.Dto;
using Shouldly;
using Xunit;

namespace HCMv3.Tests.PersonnelAdministration;

// ReSharper disable once InconsistentNaming
public class EmployeeAssetsAppService_Tests : AppTestBase
{
    private readonly IEmployeeAssetsAppService _appService;

    public EmployeeAssetsAppService_Tests()
    {
        LoginAsDefaultTenantAdmin();
        _appService = Resolve<IEmployeeAssetsAppService>();
    }

    private Employee CreateTestEmployee(string code)
    {
        Nationality nationality = null;
        UsingDbContext(context =>
        {
            nationality = context.Nationalities.Add(new Nationality
            {
                TenantId = AbpSession.TenantId ?? 1,
                Code = Guid.NewGuid().ToString("N").Substring(0, 8),
                NameEn = "N",
                NameAr = "N"
            }).Entity;
        });

        Employee employee = null;
        UsingDbContext(context =>
        {
            employee = context.Set<Employee>().Add(new Employee
            {
                TenantId = AbpSession.TenantId ?? 1,
                Code = code,
                FirstNameEn = "F",
                LastNameEn = "L",
                FirstNameAr = "ف",
                LastNameAr = "ل",
                FullNameEn = "F L",
                FullNameAr = "ف ل",
                BirthDate = new DateTime(1990, 1, 1),
                JoiningDate = new DateTime(2020, 1, 1),
                ProbationEndDate = new DateTime(2020, 4, 1),
                NationalityId = nationality.Id
            }).Entity;
        });
        return employee;
    }

    private Asset CreateTestAsset(string code)
    {
        Asset asset = null;
        UsingDbContext(context =>
        {
            asset = context.Set<Asset>().Add(new Asset
            {
                TenantId = AbpSession.TenantId ?? 1,
                Code = code,
                NameEn = code,
                NameAr = code
            }).Entity;
        });
        return asset;
    }

    [Fact]
    public async Task Should_Create_EmployeeAsset()
    {
        //Arrange
        var employee = CreateTestEmployee("EA100");
        var asset = CreateTestAsset("AS100");

        //Act
        await _appService.CreateOrEdit(new CreateOrEditEmployeeAssetDto
        {
            EmployeeId = employee.Id,
            AssetId = asset.Id,
            StartDate = new DateTime(2024, 1, 1),
            EndDate = new DateTime(2024, 12, 31),
            AssetDeductionMode = AssetDeductionMode.Full
        });

        //Assert
        var result = await _appService.GetAll(new GetAllEmployeeAssetsInput { EmployeeId = employee.Id });
        result.TotalCount.ShouldBe(1);
    }

    [Fact]
    public async Task Should_Throw_When_EndDate_Earlier_Than_StartDate()
    {
        //Arrange
        var employee = CreateTestEmployee("EA200");
        var asset = CreateTestAsset("AS200");

        //Act & Assert
        await Assert.ThrowsAsync<UserFriendlyException>(async () =>
            await _appService.CreateOrEdit(new CreateOrEditEmployeeAssetDto
            {
                EmployeeId = employee.Id,
                AssetId = asset.Id,
                StartDate = new DateTime(2024, 12, 31),
                EndDate = new DateTime(2024, 1, 1)
            }));
    }

    private void AssignDirectly(int employeeId, int assetId, DateTime startDate, DateTime endDate)
    {
        UsingDbContext(context =>
        {
            context.EmployeeAssets.Add(new EmployeeAsset
            {
                TenantId = AbpSession.TenantId ?? 1,
                EmployeeId = employeeId,
                AssetId = assetId,
                StartDate = startDate,
                EndDate = endDate
            });
        });
    }

    [Fact]
    public async Task Should_Throw_Naming_The_Holder_When_Asset_Period_Overlaps()
    {
        //Arrange
        var holder = CreateTestEmployee("EA300");
        var other = CreateTestEmployee("EA301");
        var asset = CreateTestAsset("AS300");
        AssignDirectly(holder.Id, asset.Id, new DateTime(2024, 1, 1), new DateTime(2024, 6, 30));

        //Act & Assert
        var exception = await Assert.ThrowsAsync<UserFriendlyException>(async () =>
            await _appService.CreateOrEdit(new CreateOrEditEmployeeAssetDto
            {
                EmployeeId = other.Id,
                AssetId = asset.Id,
                StartDate = new DateTime(2024, 6, 30),
                EndDate = new DateTime(2024, 12, 31)
            }));
        exception.Message.ShouldContain("EA300");
        exception.Message.ShouldContain("AS300");
        exception.Message.ShouldContain("30/06/2024");
    }

    [Fact]
    public async Task Should_Allow_Same_Asset_For_A_Period_That_Does_Not_Overlap()
    {
        //Arrange
        var holder = CreateTestEmployee("EA400");
        var other = CreateTestEmployee("EA401");
        var asset = CreateTestAsset("AS400");
        AssignDirectly(holder.Id, asset.Id, new DateTime(2024, 1, 1), new DateTime(2024, 6, 30));

        //Act
        await _appService.CreateOrEdit(new CreateOrEditEmployeeAssetDto
        {
            EmployeeId = other.Id,
            AssetId = asset.Id,
            StartDate = new DateTime(2024, 7, 1),
            EndDate = new DateTime(2024, 12, 31)
        });

        //Assert
        var result = await _appService.GetAll(new GetAllEmployeeAssetsInput { EmployeeId = other.Id });
        result.TotalCount.ShouldBe(1);
    }

    [Fact]
    public async Task Should_List_All_Employees_Filtered_By_Employee_Code()
    {
        //Arrange
        var first = CreateTestEmployee("EAF500");
        var second = CreateTestEmployee("EAF501");
        var firstAsset = CreateTestAsset("ASF500");
        var secondAsset = CreateTestAsset("ASF501");
        AssignDirectly(first.Id, firstAsset.Id, new DateTime(2024, 1, 1), new DateTime(2024, 12, 31));
        AssignDirectly(second.Id, secondAsset.Id, new DateTime(2024, 1, 1), new DateTime(2024, 12, 31));

        //Act
        var result = await _appService.GetAll(new GetAllEmployeeAssetsInput { Filter = "EAF501" });

        //Assert
        var item = result.Items.ShouldHaveSingleItem();
        item.EmployeeCode.ShouldBe("EAF501");
        item.AssetCode.ShouldBe("ASF501");
        item.AssetNameEn.ShouldBe("ASF501");
    }

    [Fact]
    public async Task Should_List_All_Employees_Filtered_By_Asset_Name()
    {
        //Arrange
        var employee = CreateTestEmployee("EAF600");
        var asset = CreateTestAsset("ASF600");
        AssignDirectly(employee.Id, asset.Id, new DateTime(2024, 1, 1), new DateTime(2024, 12, 31));

        //Act
        var result = await _appService.GetAll(new GetAllEmployeeAssetsInput { Filter = "ASF600" });

        //Assert
        result.Items.ShouldHaveSingleItem().EmployeeId.ShouldBe(employee.Id);
    }
}
