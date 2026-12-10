using System;
using System.Threading.Tasks;
using Abp.Application.Services.Dto;
using Abp.Timing;
using Abp.UI;
using HCMv3.GeneralMasterInfo;
using HCMv3.GeneralMasterInfo.Dto;
using HCMv3.PersonnelAdministration;
using Shouldly;
using Xunit;

namespace HCMv3.Tests.GeneralMasterInfo;

/// <summary>
/// The legacy (LHRMS) Asset rules that depend on who holds the asset: Allocation Status is calculated from
/// today's Employee Asset rows, and an asset in use cannot be made Inactive.
/// </summary>
// ReSharper disable once InconsistentNaming
public class AssetsAppService_Allocation_Tests : AppTestBase
{
    private readonly IAssetsAppService _appService;

    public AssetsAppService_Allocation_Tests()
    {
        LoginAsDefaultTenantAdmin();
        _appService = Resolve<IAssetsAppService>();
    }

    private int TenantId => AbpSession.TenantId ?? 1;

    private static CreateOrEditAssetDto NewAsset(string name)
    {
        return new CreateOrEditAssetDto
        {
            NameEn = name,
            NameAr = name,
            Year = 2026,
            ExpiryDate = new DateTime(2030, 1, 1)
        };
    }

    private async Task<AssetDto> CreateAssetAsync(string name)
    {
        await _appService.CreateOrEdit(NewAsset(name));
        return await GetByNameAsync(name);
    }

    private async Task<AssetDto> GetByNameAsync(string name)
    {
        var result = await _appService.GetAll(new GetAllAssetsInput { Filter = name, MaxResultCount = 10 });
        return result.Items.ShouldHaveSingleItem();
    }

    /// <summary>Gives the asset to a new employee from <paramref name="fromDays"/> to <paramref name="toDays"/> relative to today.</summary>
    private void Assign(int assetId, string employeeCode, int fromDays, int toDays)
    {
        UsingDbContext(context =>
        {
            var nationality = context.Nationalities.Add(new Nationality
            {
                TenantId = TenantId,
                Code = Guid.NewGuid().ToString("N").Substring(0, 8),
                NameEn = "N",
                NameAr = "N"
            }).Entity;
            context.SaveChanges();

            var employee = context.Set<Employee>().Add(new Employee
            {
                TenantId = TenantId,
                Code = employeeCode,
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
            context.SaveChanges();

            var today = Clock.Now.Date;
            context.EmployeeAssets.Add(new EmployeeAsset
            {
                TenantId = TenantId,
                EmployeeId = employee.Id,
                AssetId = assetId,
                StartDate = today.AddDays(fromDays),
                EndDate = today.AddDays(toDays)
            });
            context.SaveChanges();
        });
    }

    private static CreateOrEditAssetDto EditOf(AssetDto asset, AssetStatus status)
    {
        var edit = NewAsset(asset.NameEn);
        edit.Id = asset.Id;
        edit.Code = asset.Code;
        edit.Status = status;
        return edit;
    }

    [Fact]
    public async Task Should_Show_Occupied_When_An_Employee_Holds_The_Asset_Today()
    {
        //Arrange
        var asset = await CreateAssetAsync("Alloc Occupied Car");
        Assign(asset.Id, "ALC100", -10, 10);

        //Act
        var listed = await GetByNameAsync("Alloc Occupied Car");

        //Assert
        listed.AssetAllocationStatus.ShouldBe(AssetAllocationStatus.Occupied);
    }

    [Fact]
    public async Task Should_Show_Unoccupied_When_Nobody_Holds_The_Asset()
    {
        //Act
        var asset = await CreateAssetAsync("Alloc Free Car");

        //Assert
        asset.AssetAllocationStatus.ShouldBe(AssetAllocationStatus.Unoccupied);
    }

    [Fact]
    public async Task Should_Show_Unoccupied_When_The_Holding_Period_Has_Ended()
    {
        //Arrange
        var asset = await CreateAssetAsync("Alloc Returned Car");
        Assign(asset.Id, "ALC200", -60, -30);

        //Act
        var listed = await GetByNameAsync("Alloc Returned Car");

        //Assert
        listed.AssetAllocationStatus.ShouldBe(AssetAllocationStatus.Unoccupied);
    }

    [Fact]
    public async Task Should_Ignore_Allocation_Status_Sent_By_The_Client()
    {
        //Arrange
        var input = NewAsset("Alloc Client Says Occupied");
        input.AssetAllocationStatus = AssetAllocationStatus.Occupied;

        //Act
        await _appService.CreateOrEdit(input);

        //Assert
        (await GetByNameAsync("Alloc Client Says Occupied"))
            .AssetAllocationStatus.ShouldBe(AssetAllocationStatus.Unoccupied);
    }

    [Fact]
    public async Task Should_Return_Calculated_Allocation_Status_For_Edit()
    {
        //Arrange
        var asset = await CreateAssetAsync("Alloc For Edit Car");
        Assign(asset.Id, "ALC300", -10, 10);

        //Act
        var forEdit = await _appService.GetAssetForEdit(new EntityDto(asset.Id));

        //Assert
        forEdit.Asset.AssetAllocationStatus.ShouldBe(AssetAllocationStatus.Occupied);
    }

    [Fact]
    public async Task Should_Throw_Naming_The_Holder_When_Inactivating_An_Asset_In_Use()
    {
        //Arrange
        var asset = await CreateAssetAsync("Alloc In Use Car");
        Assign(asset.Id, "ALC400", -10, 10);

        //Act & Assert
        var exception = await Assert.ThrowsAsync<UserFriendlyException>(
            async () => await _appService.CreateOrEdit(EditOf(asset, AssetStatus.Inactive)));
        exception.Message.ShouldContain("ALC400");
        exception.Message.ShouldContain("Alloc In Use Car");
    }

    [Fact]
    public async Task Should_Inactivate_An_Asset_Nobody_Holds_Today()
    {
        //Arrange
        var asset = await CreateAssetAsync("Alloc Idle Car");
        Assign(asset.Id, "ALC500", -60, -30);

        //Act
        await _appService.CreateOrEdit(EditOf(asset, AssetStatus.Inactive));

        //Assert
        (await GetByNameAsync("Alloc Idle Car")).Status.ShouldBe(AssetStatus.Inactive);
    }

    [Fact]
    public async Task Should_Keep_An_Asset_In_Use_Editable_While_It_Stays_Active()
    {
        //Arrange
        var asset = await CreateAssetAsync("Alloc Active Car");
        Assign(asset.Id, "ALC600", -10, 10);
        var edit = EditOf(asset, AssetStatus.Active);
        edit.Brand = "Toyota";

        //Act
        await _appService.CreateOrEdit(edit);

        //Assert
        (await GetByNameAsync("Alloc Active Car")).Brand.ShouldBe("Toyota");
    }
}
