using System;
using System.Linq;
using System.Threading.Tasks;
using Abp.UI;
using HCMv3.AccommodationManagement;
using HCMv3.AccommodationManagement.Dto;
using Shouldly;
using Xunit;

namespace HCMv3.Tests.AccommodationManagement;

// ReSharper disable once InconsistentNaming
public class EmployeeAccommodationsAppService_Tests : AccommodationManagementAppServiceTestBase
{
    private EmployeeAccommodationsAppService CreateAppService()
    {
        return CreateService(() => new EmployeeAccommodationsAppService(
            FakeRepository.For<EmployeeAccommodation>(Context),
            FakeRepository.For<AccommodationServices>(Context),
            FakeRepository.For<HCMv3.PersonnelAdministration.Employee>(Context)));
    }

    private int CreateAccommodationType(string code)
    {
        var entity = new AccommodationType { TenantId = AbpSession.TenantId ?? 1, Code = code, NameEn = code, NameAr = code };
        Context.AccommodationTypes.Add(entity);
        Context.SaveChanges();
        return entity.Id;
    }

    private int CreateServiceType(string code)
    {
        var entity = new AccommodationServiceType { TenantId = AbpSession.TenantId ?? 1, Code = code, NameEn = code, NameAr = code };
        Context.AccommodationServiceTypes.Add(entity);
        Context.SaveChanges();
        return entity.Id;
    }

    private static CreateOrEditAccommodationServicesDto ServiceRow(int serviceTypeId, int? id = null)
    {
        return new CreateOrEditAccommodationServicesDto
        {
            Id = id,
            AccommodationServiceTypeId = serviceTypeId,
            StartDate = new DateTime(2026, 1, 1),
            EndDate = new DateTime(2026, 1, 31)
        };
    }

    [Fact]
    public async Task Should_Create_Without_Any_Place_Field()
    {
        var employeeId = CreateEmployee("EMP10");
        var service = CreateAppService();

        await service.CreateOrEdit(new CreateOrEditEmployeeAccommodationDto
        {
            EmployeeId = employeeId,
            StartDate = new DateTime(2026, 1, 1),
            EndDate = new DateTime(2026, 6, 30),
            AccommodationTypeId = CreateAccommodationType("T10")
        });

        var result = await service.GetAll(new GetAllEmployeeAccommodationsInput());
        result.TotalCount.ShouldBe(1);
        result.Items[0].LocationId.ShouldBeNull();
        result.Items[0].BedId.ShouldBeNull();
    }

    [Fact]
    public async Task Should_Name_The_Employee_Code_In_The_Overlap_Message()
    {
        var employeeId = CreateEmployee("EMP11");
        var typeId = CreateAccommodationType("T11");
        var service = CreateAppService();
        var input = new CreateOrEditEmployeeAccommodationDto
        {
            EmployeeId = employeeId,
            StartDate = new DateTime(2026, 1, 1),
            EndDate = new DateTime(2026, 6, 30),
            AccommodationTypeId = typeId
        };
        await service.CreateOrEdit(input);

        var exception = await Should.ThrowAsync<UserFriendlyException>(async () => await service.CreateOrEdit(input));

        exception.Message.ShouldContain("EMP11");
    }

    [Fact]
    public async Task Should_Save_Services_With_A_New_Accommodation()
    {
        var employeeId = CreateEmployee("EMP12");
        var serviceTypeId = CreateServiceType("S12");
        var service = CreateAppService();

        await service.CreateOrEdit(new CreateOrEditEmployeeAccommodationDto
        {
            EmployeeId = employeeId,
            StartDate = new DateTime(2026, 1, 1),
            EndDate = new DateTime(2026, 6, 30),
            AccommodationTypeId = CreateAccommodationType("T12"),
            Services = [ServiceRow(serviceTypeId), ServiceRow(serviceTypeId)]
        });

        var id = (await service.GetAll(new GetAllEmployeeAccommodationsInput())).Items[0].Id;
        var forEdit = await service.GetEmployeeAccommodationForEdit(new Abp.Application.Services.Dto.EntityDto(id));
        forEdit.EmployeeAccommodation.Services.Count.ShouldBe(2);
        forEdit.EmployeeAccommodation.Services[0].EmployeeAccommodationId.ShouldBe(id);
    }

    [Fact]
    public async Task Should_Replace_Services_On_Edit()
    {
        var employeeId = CreateEmployee("EMP13");
        var serviceTypeId = CreateServiceType("S13");
        var otherServiceTypeId = CreateServiceType("S13B");
        var service = CreateAppService();
        await service.CreateOrEdit(new CreateOrEditEmployeeAccommodationDto
        {
            EmployeeId = employeeId,
            StartDate = new DateTime(2026, 1, 1),
            EndDate = new DateTime(2026, 6, 30),
            AccommodationTypeId = CreateAccommodationType("T13"),
            Services = [ServiceRow(serviceTypeId), ServiceRow(serviceTypeId)]
        });
        var id = (await service.GetAll(new GetAllEmployeeAccommodationsInput())).Items[0].Id;
        var record = (await service.GetEmployeeAccommodationForEdit(new Abp.Application.Services.Dto.EntityDto(id))).EmployeeAccommodation;

        // Keep the first row with a new type, drop the second, add a third.
        var kept = record.Services[0];
        kept.AccommodationServiceTypeId = otherServiceTypeId;
        record.Services = [kept, ServiceRow(serviceTypeId)];
        await service.CreateOrEdit(record);

        var saved = (await service.GetEmployeeAccommodationForEdit(new Abp.Application.Services.Dto.EntityDto(id))).EmployeeAccommodation.Services;
        saved.Count.ShouldBe(2);
        saved.ShouldContain(s => s.Id == kept.Id && s.AccommodationServiceTypeId == otherServiceTypeId);
    }

    [Fact]
    public async Task Should_Leave_Services_Alone_When_The_List_Is_Not_Sent()
    {
        var employeeId = CreateEmployee("EMP14");
        var service = CreateAppService();
        await service.CreateOrEdit(new CreateOrEditEmployeeAccommodationDto
        {
            EmployeeId = employeeId,
            StartDate = new DateTime(2026, 1, 1),
            EndDate = new DateTime(2026, 6, 30),
            AccommodationTypeId = CreateAccommodationType("T14"),
            Services = [ServiceRow(CreateServiceType("S14"))]
        });
        var id = (await service.GetAll(new GetAllEmployeeAccommodationsInput())).Items[0].Id;
        var record = (await service.GetEmployeeAccommodationForEdit(new Abp.Application.Services.Dto.EntityDto(id))).EmployeeAccommodation;

        record.Services = null;
        await service.CreateOrEdit(record);

        Context.AccommodationServices.Count().ShouldBe(1);
    }

    [Fact]
    public async Task Should_Throw_When_A_Service_Ends_Before_It_Starts()
    {
        var employeeId = CreateEmployee("EMP15");
        var row = ServiceRow(CreateServiceType("S15"));
        row.EndDate = new DateTime(2025, 12, 31);
        var service = CreateAppService();

        await Should.ThrowAsync<UserFriendlyException>(async () =>
            await service.CreateOrEdit(new CreateOrEditEmployeeAccommodationDto
            {
                EmployeeId = employeeId,
                StartDate = new DateTime(2026, 1, 1),
                EndDate = new DateTime(2026, 6, 30),
                AccommodationTypeId = CreateAccommodationType("T15"),
                Services = [row]
            }));

        Context.EmployeeAccommodations.Count().ShouldBe(0);
    }

    [Fact]
    public async Task Should_Throw_When_A_Service_Has_No_Type()
    {
        var employeeId = CreateEmployee("EMP16");
        var service = CreateAppService();

        await Should.ThrowAsync<UserFriendlyException>(async () =>
            await service.CreateOrEdit(new CreateOrEditEmployeeAccommodationDto
            {
                EmployeeId = employeeId,
                StartDate = new DateTime(2026, 1, 1),
                EndDate = new DateTime(2026, 6, 30),
                AccommodationTypeId = CreateAccommodationType("T16"),
                Services = [ServiceRow(0)]
            }));
    }

    [Fact]
    public async Task Should_Delete_Services_With_The_Accommodation()
    {
        var employeeId = CreateEmployee("EMP17");
        var service = CreateAppService();
        await service.CreateOrEdit(new CreateOrEditEmployeeAccommodationDto
        {
            EmployeeId = employeeId,
            StartDate = new DateTime(2026, 1, 1),
            EndDate = new DateTime(2026, 6, 30),
            AccommodationTypeId = CreateAccommodationType("T17"),
            Services = [ServiceRow(CreateServiceType("S17"))]
        });
        var id = (await service.GetAll(new GetAllEmployeeAccommodationsInput())).Items[0].Id;

        await service.Delete(new Abp.Application.Services.Dto.EntityDto(id));

        Context.EmployeeAccommodations.Count().ShouldBe(0);
        Context.AccommodationServices.Count().ShouldBe(0);
    }

    private int CreateEmployee(string code)
    {
        var nationality = new HCMv3.GeneralMasterInfo.Nationality
        {
            TenantId = AbpSession.TenantId ?? 1,
            Code = code,
            NameEn = code,
            NameAr = code
        };
        Context.Nationalities.Add(nationality);
        Context.SaveChanges();

        var employee = new HCMv3.PersonnelAdministration.Employee
        {
            TenantId = AbpSession.TenantId ?? 1,
            Code = code,
            FirstNameEn = code,
            LastNameEn = code,
            FirstNameAr = code,
            LastNameAr = code,
            NationalityId = nationality.Id
        };
        Context.Employees.Add(employee);
        Context.SaveChanges();
        return employee.Id;
    }

    private (int locationId, int buildingId, int floorId, int flatId, int roomId, int bedId, int accommodationTypeId) CreateFullChain(string code)
    {
        var location = new Location { TenantId = AbpSession.TenantId ?? 1, Code = code, NameEn = code, NameAr = code };
        Context.Locations.Add(location);
        Context.SaveChanges();

        var building = new Building { TenantId = AbpSession.TenantId ?? 1, Code = code, NameEn = code, NameAr = code, LocationId = location.Id };
        Context.Buildings.Add(building);
        Context.SaveChanges();

        var floor = new Floor { TenantId = AbpSession.TenantId ?? 1, Code = code, NameEn = code, NameAr = code, BuildingId = building.Id };
        Context.Floors.Add(floor);
        Context.SaveChanges();

        var flat = new Flat { TenantId = AbpSession.TenantId ?? 1, Code = code, NameEn = code, NameAr = code, FloorId = floor.Id };
        Context.Flats.Add(flat);
        Context.SaveChanges();

        var room = new Room { TenantId = AbpSession.TenantId ?? 1, Code = code, NameEn = code, NameAr = code, FlatId = flat.Id };
        Context.Rooms.Add(room);
        Context.SaveChanges();

        var bed = new Bed { TenantId = AbpSession.TenantId ?? 1, Code = code, NameEn = code, NameAr = code, RoomId = room.Id };
        Context.Beds.Add(bed);
        Context.SaveChanges();

        var accommodationType = new AccommodationType { TenantId = AbpSession.TenantId ?? 1, Code = code, NameEn = code, NameAr = code };
        Context.AccommodationTypes.Add(accommodationType);
        Context.SaveChanges();

        return (location.Id, building.Id, floor.Id, flat.Id, room.Id, bed.Id, accommodationType.Id);
    }

    [Fact]
    public async Task Should_Create_EmployeeAccommodation()
    {
        var employeeId = CreateEmployee("EMP1");
        var chain = CreateFullChain("C1");
        var service = CreateAppService();

        await service.CreateOrEdit(new CreateOrEditEmployeeAccommodationDto
        {
            EmployeeId = employeeId,
            StartDate = new DateTime(2026, 1, 1),
            EndDate = new DateTime(2026, 6, 30),
            AccommodationTypeId = chain.accommodationTypeId,
            DeductionAmount = 150,
            LocationId = chain.locationId,
            BuildingId = chain.buildingId,
            FloorId = chain.floorId,
            FlatId = chain.flatId,
            RoomId = chain.roomId,
            BedId = chain.bedId
        });

        var result = await service.GetAll(new GetAllEmployeeAccommodationsInput());
        result.TotalCount.ShouldBe(1);
        result.Items[0].DeductionAmount.ShouldBe(150);
        result.Items[0].EmployeeCode.ShouldBe("EMP1");
    }

    [Fact]
    public async Task Should_Throw_When_EndDate_Earlier_Than_StartDate()
    {
        var employeeId = CreateEmployee("EMP2");
        var chain = CreateFullChain("C2");
        var service = CreateAppService();

        await Should.ThrowAsync<UserFriendlyException>(async () =>
            await service.CreateOrEdit(new CreateOrEditEmployeeAccommodationDto
            {
                EmployeeId = employeeId,
                StartDate = new DateTime(2026, 6, 30),
                EndDate = new DateTime(2026, 1, 1),
                AccommodationTypeId = chain.accommodationTypeId,
                LocationId = chain.locationId,
                BuildingId = chain.buildingId,
                FloorId = chain.floorId,
                FlatId = chain.flatId,
                RoomId = chain.roomId,
                BedId = chain.bedId
            }));
    }

    [Fact]
    public async Task Should_Throw_On_Overlapping_Date_Range_For_Same_Employee()
    {
        var employeeId = CreateEmployee("EMP3");
        var chain = CreateFullChain("C3");
        var service = CreateAppService();

        await service.CreateOrEdit(new CreateOrEditEmployeeAccommodationDto
        {
            EmployeeId = employeeId,
            StartDate = new DateTime(2026, 1, 1),
            EndDate = new DateTime(2026, 6, 30),
            AccommodationTypeId = chain.accommodationTypeId,
            LocationId = chain.locationId,
            BuildingId = chain.buildingId,
            FloorId = chain.floorId,
            FlatId = chain.flatId,
            RoomId = chain.roomId,
            BedId = chain.bedId
        });

        await Should.ThrowAsync<UserFriendlyException>(async () =>
            await service.CreateOrEdit(new CreateOrEditEmployeeAccommodationDto
            {
                EmployeeId = employeeId,
                StartDate = new DateTime(2026, 6, 1),
                EndDate = new DateTime(2026, 12, 31),
                AccommodationTypeId = chain.accommodationTypeId,
                LocationId = chain.locationId,
                BuildingId = chain.buildingId,
                FloorId = chain.floorId,
                FlatId = chain.flatId,
                RoomId = chain.roomId,
                BedId = chain.bedId
            }));
    }
}
