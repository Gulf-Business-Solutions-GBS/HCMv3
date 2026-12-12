using System;
using System.Linq;
using System.Threading.Tasks;
using Abp.Application.Services.Dto;
using Abp.Authorization;
using Abp.Domain.Entities;
using Abp.UI;
using HCMv3.Authorization;
using HCMv3.GeneralMasterInfo;
using HCMv3.Navigation;
using HCMv3.OrganizationManagement;
using HCMv3.PersonnelAdministration;
using HCMv3.PersonnelAdministration.Dto;
using Shouldly;
using Xunit;

namespace HCMv3.Tests.PersonnelAdministration;

// ReSharper disable once InconsistentNaming
public class EmployeeExtdWorkLocationsAppService_Tests : AppTestBase
{
    private readonly IEmployeeExtdWorkLocationsAppService _appService;

    public EmployeeExtdWorkLocationsAppService_Tests()
    {
        LoginAsDefaultTenantAdmin();
        _appService = Resolve<IEmployeeExtdWorkLocationsAppService>();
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
                FirstNameEn = "Name",
                LastNameEn = code,
                FirstNameAr = "ف",
                LastNameAr = "ل",
                FullNameEn = "Name " + code,
                FullNameAr = "ف ل",
                BirthDate = new DateTime(1990, 1, 1),
                JoiningDate = new DateTime(2020, 1, 1),
                ProbationEndDate = new DateTime(2020, 4, 1),
                NationalityId = nationality.Id
            }).Entity;
        });
        return employee;
    }

    private WorkLocation CreateTestWorkLocation(string code)
    {
        WorkLocation location = null;
        UsingDbContext(context =>
        {
            location = context.Set<WorkLocation>().Add(new WorkLocation
            {
                TenantId = AbpSession.TenantId ?? 1,
                Code = code,
                NameEn = code,
                NameAr = code
            }).Entity;
        });
        return location;
    }

    [Fact]
    public async Task Should_Create_EmployeeExtdWorkLocation()
    {
        //Arrange
        var employee = CreateTestEmployee("EEWL100");
        var location = CreateTestWorkLocation("WL100");

        //Act
        await _appService.CreateOrEdit(new CreateOrEditEmployeeExtdWorkLocationDto
        {
            EmployeeId = employee.Id,
            WorkLocationId = location.Id,
            StartDate = new DateTime(2024, 1, 1),
            EndDate = new DateTime(2024, 12, 31)
        });

        //Assert
        var result = await _appService.GetAll(new GetAllEmployeeExtdWorkLocationsInput { EmployeeId = employee.Id });
        result.TotalCount.ShouldBe(1);
    }

    [Fact]
    public async Task Should_Throw_When_Overlapping_WorkLocation()
    {
        //Arrange
        var employee = CreateTestEmployee("EEWL200");
        var location = CreateTestWorkLocation("WL200");

        await _appService.CreateOrEdit(new CreateOrEditEmployeeExtdWorkLocationDto
        {
            EmployeeId = employee.Id,
            WorkLocationId = location.Id,
            StartDate = new DateTime(2024, 1, 1),
            EndDate = new DateTime(2024, 12, 31)
        });

        //Act & Assert
        await Assert.ThrowsAsync<UserFriendlyException>(async () =>
            await _appService.CreateOrEdit(new CreateOrEditEmployeeExtdWorkLocationDto
            {
                EmployeeId = employee.Id,
                WorkLocationId = location.Id,
                StartDate = new DateTime(2024, 6, 1),
                EndDate = new DateTime(2024, 12, 31)
            }));
    }

    private void CreateTestOrgAssignment(int employeeId, int? workLocationId, DateTime start, DateTime end)
    {
        UsingDbContext(context =>
        {
            context.Set<EmployeeOrgAssignment>().Add(new EmployeeOrgAssignment
            {
                TenantId = AbpSession.TenantId ?? 1,
                EmployeeId = employeeId,
                WorkLocationId = workLocationId,
                StartDate = start,
                EndDate = end
            });
        });
    }

    private static CreateOrEditEmployeeExtdWorkLocationDto Input(int employeeId, int workLocationId, DateTime start, DateTime end)
    {
        return new CreateOrEditEmployeeExtdWorkLocationDto
        {
            EmployeeId = employeeId,
            WorkLocationId = workLocationId,
            StartDate = start,
            EndDate = end
        };
    }

    private static DateTime March(int day) => new DateTime(2026, 3, day);

    private async Task<EmployeeExtdWorkLocationDto> SingleOf(int employeeId)
    {
        return (await _appService.GetAll(new GetAllEmployeeExtdWorkLocationsInput { EmployeeId = employeeId })).Items.Single();
    }

    private async Task ShouldRejectAsync(CreateOrEditEmployeeExtdWorkLocationDto input, string message)
    {
        (await Should.ThrowAsync<UserFriendlyException>(() => _appService.CreateOrEdit(input))).Message.ShouldBe(message);
    }

    [Fact]
    public async Task Should_Save_Every_Legacy_Field()
    {
        //Arrange
        var employee = CreateTestEmployee("EEWL300");
        var location = CreateTestWorkLocation("WL300");

        //Act
        await _appService.CreateOrEdit(Input(employee.Id, location.Id, new DateTime(2026, 3, 1, 14, 30, 0), March(9)));

        //Assert
        var row = await SingleOf(employee.Id);
        row.EmployeeCode.ShouldBe("EEWL300");
        row.EmployeeFullNameEn.ShouldBe("Name EEWL300");
        row.WorkLocationId.ShouldBe(location.Id);
        row.WorkLocationNameEn.ShouldBe("WL300");
        row.StartDate.ShouldBe(March(1));
        row.EndDate.ShouldBe(March(9));
    }

    [Fact]
    public async Task Should_Get_For_Edit_With_The_Employee_Name()
    {
        //Arrange
        var employee = CreateTestEmployee("EEWL310");
        var location = CreateTestWorkLocation("WL310");
        await _appService.CreateOrEdit(Input(employee.Id, location.Id, March(1), March(5)));

        //Act
        var output = await _appService.GetEmployeeExtdWorkLocationForEdit(new EntityDto((await SingleOf(employee.Id)).Id));

        //Assert
        output.EmployeeExtdWorkLocation.EmployeeId.ShouldBe(employee.Id);
        output.EmployeeExtdWorkLocation.WorkLocationId.ShouldBe(location.Id);
        output.EmployeeExtdWorkLocation.StartDate.ShouldBe(March(1));
        output.EmployeeExtdWorkLocation.EndDate.ShouldBe(March(5));
        output.EmployeeCode.ShouldBe("EEWL310");
        output.EmployeeFullNameEn.ShouldBe("Name EEWL310");
    }

    [Fact]
    public async Task Should_Fail_To_Get_A_Missing_Record_For_Edit()
    {
        await Should.ThrowAsync<EntityNotFoundException>(() =>
            _appService.GetEmployeeExtdWorkLocationForEdit(new EntityDto(999999)));
    }

    [Fact]
    public async Task Should_Update_Without_Overlapping_Itself()
    {
        //Arrange
        var employee = CreateTestEmployee("EEWL320");
        var location = CreateTestWorkLocation("WL320");
        await _appService.CreateOrEdit(Input(employee.Id, location.Id, March(1), March(5)));
        var input = Input(employee.Id, location.Id, March(2), March(9));
        input.Id = (await SingleOf(employee.Id)).Id;

        //Act
        await _appService.CreateOrEdit(input);

        //Assert
        var row = await SingleOf(employee.Id);
        row.StartDate.ShouldBe(March(2));
        row.EndDate.ShouldBe(March(9));
    }

    [Fact]
    public async Task Should_Free_The_Dates_When_Deleted()
    {
        //Arrange
        var employee = CreateTestEmployee("EEWL330");
        var location = CreateTestWorkLocation("WL330");
        await _appService.CreateOrEdit(Input(employee.Id, location.Id, March(1), March(5)));

        //Act
        await _appService.Delete(new EntityDto((await SingleOf(employee.Id)).Id));
        await _appService.CreateOrEdit(Input(employee.Id, location.Id, March(2), March(3)));

        //Assert
        (await SingleOf(employee.Id)).StartDate.ShouldBe(March(2));
    }

    [Fact]
    public async Task Should_Reject_Blank_Fields_And_End_Before_Start()
    {
        var employee = CreateTestEmployee("EEWL340");
        var location = CreateTestWorkLocation("WL340");

        await ShouldRejectAsync(Input(0, location.Id, March(1), March(5)), "Employee cannot be blank.");
        await ShouldRejectAsync(Input(employee.Id, 0, March(1), March(5)), "Work location cannot be blank.");
        await ShouldRejectAsync(Input(employee.Id, location.Id, default, March(5)), "Start Date cannot be null.");
        await ShouldRejectAsync(Input(employee.Id, location.Id, March(1), default), "End Date cannot be null.");
        await ShouldRejectAsync(Input(employee.Id, location.Id, March(5), March(4)), "End date cannot be earlier than start date.");
    }

    [Theory]
    [InlineData(10, 12)] // shares the last day
    [InlineData(1, 5)] // shares the first day
    [InlineData(6, 8)] // inside
    [InlineData(1, 20)] // around
    public async Task Should_Reject_An_Overlap_And_Name_The_Existing_Period(int startDay, int endDay)
    {
        var employee = CreateTestEmployee("EEWL360");
        var location = CreateTestWorkLocation("WL360");
        await _appService.CreateOrEdit(Input(employee.Id, location.Id, March(5), March(10)));

        await ShouldRejectAsync(Input(employee.Id, location.Id, March(startDay), March(endDay)),
            "Record already exists. Please check StartDate or EndDate should not overlap. Employee: EEWL360 Name EEWL360, " +
            "Work Location: WL360, Start Date: 05/03/2026, End Date: 10/03/2026");
    }

    [Theory]
    [InlineData(10, 12)] // shares the last day
    [InlineData(1, 5)] // shares the first day
    [InlineData(6, 8)] // inside
    public async Task Should_Reject_The_Default_Work_Location_Of_The_Org_Assignment(int startDay, int endDay)
    {
        var employee = CreateTestEmployee("EEWL365");
        var location = CreateTestWorkLocation("WL365");
        CreateTestOrgAssignment(employee.Id, location.Id, March(5), March(10));

        await ShouldRejectAsync(Input(employee.Id, location.Id, March(startDay), March(endDay)),
            "Default Worklocation already exists in OrgAssignment. Please check StartDate or EndDate should not overlap. " +
            "Employee: EEWL365 Name EEWL365, Work Location: WL365, Start Date: 05/03/2026, End Date: 10/03/2026");
    }

    [Fact]
    public async Task Should_Allow_The_Default_Work_Location_Outside_The_Org_Assignment_And_Other_Locations_Within_It()
    {
        //Arrange
        var employee = CreateTestEmployee("EEWL366");
        var colleague = CreateTestEmployee("EEWL367");
        var own = CreateTestWorkLocation("WL366");
        var additional = CreateTestWorkLocation("WL367");
        CreateTestOrgAssignment(employee.Id, own.Id, March(5), March(10));
        CreateTestOrgAssignment(employee.Id, null, March(11), March(20));
        CreateTestOrgAssignment(colleague.Id, additional.Id, March(5), March(10));

        //Act
        await _appService.CreateOrEdit(Input(employee.Id, own.Id, March(11), March(12)));
        await _appService.CreateOrEdit(Input(employee.Id, additional.Id, March(5), March(10)));

        //Assert
        (await _appService.GetAll(new GetAllEmployeeExtdWorkLocationsInput { EmployeeId = employee.Id })).TotalCount.ShouldBe(2);
    }

    [Fact]
    public async Task Should_Allow_Adjacent_Periods_Another_Location_And_Another_Employee()
    {
        //Arrange
        var employee = CreateTestEmployee("EEWL370");
        var other = CreateTestEmployee("EEWL371");
        var location = CreateTestWorkLocation("WL370");
        var otherLocation = CreateTestWorkLocation("WL371");
        await _appService.CreateOrEdit(Input(employee.Id, location.Id, March(5), March(10)));

        //Act
        await _appService.CreateOrEdit(Input(employee.Id, location.Id, March(11), March(12)));
        await _appService.CreateOrEdit(Input(employee.Id, otherLocation.Id, March(5), March(10)));
        await _appService.CreateOrEdit(Input(other.Id, location.Id, March(5), March(10)));

        //Assert
        (await _appService.GetAll(new GetAllEmployeeExtdWorkLocationsInput { EmployeeId = employee.Id })).TotalCount.ShouldBe(3);
        (await _appService.GetAll(new GetAllEmployeeExtdWorkLocationsInput { EmployeeId = other.Id })).TotalCount.ShouldBe(1);
    }

    [Theory]
    [InlineData("EEWL380")] // employee code
    [InlineData("Name EEWL380")] // employee name
    [InlineData("  WL380X ")] // work location, untrimmed
    public async Task Should_Filter_Across_Employees(string filter)
    {
        //Arrange
        var employee = CreateTestEmployee("EEWL380");
        var other = CreateTestEmployee("EEWL381");
        await _appService.CreateOrEdit(Input(employee.Id, CreateTestWorkLocation("WL380X").Id, March(5), March(10)));
        await _appService.CreateOrEdit(Input(other.Id, CreateTestWorkLocation("WL381X").Id, March(5), March(10)));

        //Act
        var result = await _appService.GetAll(new GetAllEmployeeExtdWorkLocationsInput { Filter = filter });

        //Assert
        result.TotalCount.ShouldBe(1);
        result.Items.Single().EmployeeId.ShouldBe(employee.Id);
    }

    [Theory]
    [InlineData("employee.code ASC")]
    [InlineData("employee.fullNameEn ASC")]
    [InlineData("workLocation.nameEn ASC")]
    [InlineData("startDate ASC")]
    [InlineData("endDate ASC")]
    public async Task Should_Sort_By_The_List_Columns(string sorting)
    {
        //Arrange
        var a = CreateTestEmployee("EEWLA1");
        var b = CreateTestEmployee("EEWLB1");
        var locationA = CreateTestWorkLocation("WLA1");
        var locationB = CreateTestWorkLocation("WLB1");
        await _appService.CreateOrEdit(Input(b.Id, locationB.Id, March(6), March(12)));
        await _appService.CreateOrEdit(Input(a.Id, locationA.Id, March(5), March(10)));

        //Act
        var result = await _appService.GetAll(new GetAllEmployeeExtdWorkLocationsInput { Sorting = sorting, Filter = "EEWL" });

        //Assert
        result.Items.Select(i => i.EmployeeCode).ShouldBe(new[] { "EEWLA1", "EEWLB1" });
    }

    [Fact]
    public async Task Should_Offer_Employees_For_Lookup()
    {
        //Arrange
        CreateTestEmployee("EEWL1000");
        CreateTestEmployee("EEWL999");

        //Act
        var result = await _appService.GetEmployeesForLookup(new GetEmployeeExtdWorkLocationEmployeesInput { Filter = "EEWL" });

        //Assert
        result.Items.Select(i => i.Code).ShouldBe(new[] { "EEWL999", "EEWL1000" });
        result.Items[0].NameEn.ShouldBe("Name EEWL999");
    }

    [Fact]
    public async Task Should_Offer_Work_Locations_For_Lookup_By_Name()
    {
        //Arrange
        CreateTestWorkLocation("ZZWL2");
        CreateTestWorkLocation("ZZWL1");

        //Act
        var result = await _appService.GetWorkLocationsForLookup();

        //Assert
        result.Items.Where(i => i.Code.StartsWith("ZZWL")).Select(i => i.NameEn).ShouldBe(new[] { "ZZWL1", "ZZWL2" });
    }

    [Fact]
    public void Should_Register_The_Screen_With_A_Unique_Code_And_Permission()
    {
        //Act
        var screen = ScreenCatalog.All.Single(s => s.Route == "/app/admin/employee-extd-work-locations");

        //Assert
        ScreenCatalog.All.Count(s => s.Code == screen.Code).ShouldBe(1);
        Resolve<IPermissionManager>()
            .GetPermissionOrNull(AppPermissions.Pages_PersonnelAdministration_EmployeeExtdWorkLocations)
            .ShouldNotBeNull();
    }
}
