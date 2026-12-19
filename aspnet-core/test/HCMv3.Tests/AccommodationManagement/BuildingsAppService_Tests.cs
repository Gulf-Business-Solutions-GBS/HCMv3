using System;
using System.Linq;
using System.Threading.Tasks;
using Abp.Application.Services.Dto;
using Abp.UI;
using HCMv3.AccommodationManagement;
using HCMv3.AccommodationManagement.Dto;
using Shouldly;
using Xunit;

namespace HCMv3.Tests.AccommodationManagement;

// ReSharper disable once InconsistentNaming
public class BuildingsAppService_Tests : AccommodationManagementAppServiceTestBase
{
    private BuildingsAppService CreateAppService()
    {
        return CreateService(() => new BuildingsAppService(
            FakeRepository.For<Building>(Context),
            FakeRepository.For<BuildingContract>(Context)));
    }

    private static CreateOrEditBuildingContractDto ContractRow(int year)
    {
        return new CreateOrEditBuildingContractDto
        {
            StartDate = new DateTime(year, 1, 1),
            EndDate = new DateTime(year, 12, 31)
        };
    }

    [Fact]
    public async Task Should_Create_Building_Without_Location()
    {
        var service = CreateAppService();

        await service.CreateOrEdit(new CreateOrEditBuildingDto { NameEn = "No Location", NameAr = "بدون موقع" });

        var result = await service.GetAll(new GetAllBuildingsInput());
        result.Items[0].LocationId.ShouldBeNull();
    }

    [Fact]
    public async Task Should_Default_NameAr_To_NameEn_When_Blank()
    {
        var service = CreateAppService();

        await service.CreateOrEdit(new CreateOrEditBuildingDto { NameEn = "Tower A" });

        var result = await service.GetAll(new GetAllBuildingsInput());
        result.Items[0].NameAr.ShouldBe("Tower A");
    }

    [Fact]
    public async Task Should_Save_Contracts_With_A_New_Building()
    {
        var service = CreateAppService();

        await service.CreateOrEdit(new CreateOrEditBuildingDto
        {
            NameEn = "Tower B",
            Contracts = [ContractRow(2025), ContractRow(2026)]
        });

        var id = (await service.GetAll(new GetAllBuildingsInput())).Items[0].Id;
        var forEdit = await service.GetBuildingForEdit(new EntityDto(id));
        forEdit.Building.Contracts.Count.ShouldBe(2);
        forEdit.Building.Contracts[0].BuildingId.ShouldBe(id);
        forEdit.Building.Contracts[0].StartDate.ShouldBe(new DateTime(2025, 1, 1));
    }

    [Fact]
    public async Task Should_Replace_Contracts_On_Edit()
    {
        var service = CreateAppService();
        await service.CreateOrEdit(new CreateOrEditBuildingDto
        {
            NameEn = "Tower C",
            Contracts = [ContractRow(2025), ContractRow(2026)]
        });
        var id = (await service.GetAll(new GetAllBuildingsInput())).Items[0].Id;
        var record = (await service.GetBuildingForEdit(new EntityDto(id))).Building;

        // Keep the first row with a new comment, drop the second, add a third.
        var kept = record.Contracts[0];
        kept.Comments = "renewed";
        record.Contracts = [kept, ContractRow(2027)];
        await service.CreateOrEdit(record);

        var saved = (await service.GetBuildingForEdit(new EntityDto(id))).Building.Contracts;
        saved.Count.ShouldBe(2);
        saved.ShouldContain(c => c.Id == kept.Id && c.Comments == "renewed");
        saved.ShouldContain(c => c.StartDate == new DateTime(2027, 1, 1));
    }

    [Fact]
    public async Task Should_Leave_Contracts_Alone_When_The_List_Is_Not_Sent()
    {
        var service = CreateAppService();
        await service.CreateOrEdit(new CreateOrEditBuildingDto { NameEn = "Tower D", Contracts = [ContractRow(2026)] });
        var id = (await service.GetAll(new GetAllBuildingsInput())).Items[0].Id;
        var record = (await service.GetBuildingForEdit(new EntityDto(id))).Building;

        record.Contracts = null;
        await service.CreateOrEdit(record);

        Context.BuildingContracts.Count().ShouldBe(1);
    }

    [Fact]
    public async Task Should_Throw_When_A_Contract_Ends_Before_It_Starts()
    {
        var row = ContractRow(2026);
        row.EndDate = new DateTime(2025, 12, 31);
        var service = CreateAppService();

        await Should.ThrowAsync<UserFriendlyException>(async () =>
            await service.CreateOrEdit(new CreateOrEditBuildingDto { NameEn = "Tower E", Contracts = [row] }));

        Context.Buildings.Count().ShouldBe(0);
    }

    [Fact]
    public async Task Should_Delete_Contracts_With_The_Building()
    {
        var service = CreateAppService();
        await service.CreateOrEdit(new CreateOrEditBuildingDto { NameEn = "Tower F", Contracts = [ContractRow(2026)] });
        var id = (await service.GetAll(new GetAllBuildingsInput())).Items[0].Id;

        await service.Delete(new EntityDto(id));

        Context.Buildings.Count().ShouldBe(0);
        Context.BuildingContracts.Count().ShouldBe(0);
    }

    private int CreateLocation(string code)
    {
        var entity = new Location
        {
            TenantId = AbpSession.TenantId ?? 1,
            Code = code,
            NameEn = code,
            NameAr = code
        };
        Context.Locations.Add(entity);
        Context.SaveChanges();
        return entity.Id;
    }

    [Fact]
    public async Task Should_Create_Building()
    {
        var locationId = CreateLocation("LOC1");
        var service = CreateAppService();

        await service.CreateOrEdit(new CreateOrEditBuildingDto
        {
            Code = "BLD1",
            NameEn = "Building One",
            NameAr = "المبنى الأول",
            LocationId = locationId
        });

        var result = await service.GetAll(new GetAllBuildingsInput());
        result.TotalCount.ShouldBe(1);
        result.Items[0].LocationName.ShouldBe("LOC1");
    }

    [Fact]
    public async Task Should_Throw_On_Duplicate_Name()
    {
        var locationId = CreateLocation("LOC2");
        var service = CreateAppService();

        await service.CreateOrEdit(new CreateOrEditBuildingDto
        {
            Code = "BLD2",
            NameEn = "Duplicate Building",
            NameAr = "مبنى مكرر",
            LocationId = locationId
        });

        await Should.ThrowAsync<UserFriendlyException>(async () =>
            await service.CreateOrEdit(new CreateOrEditBuildingDto
            {
                Code = "BLD3",
                NameEn = "Duplicate Building",
                NameAr = "مبنى آخر",
                LocationId = locationId
            }));
    }
}
