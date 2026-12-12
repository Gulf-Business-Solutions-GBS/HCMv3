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
using HCMv3.PersonnelAdministration;
using HCMv3.PersonnelAdministration.Dto;
using Shouldly;
using Xunit;

namespace HCMv3.Tests.PersonnelAdministration;

// ReSharper disable once InconsistentNaming
public class EmployeeDottedLineManagersAppService_Tests : AppTestBase
{
    private readonly IEmployeeDottedLineManagersAppService _appService;

    public EmployeeDottedLineManagersAppService_Tests()
    {
        LoginAsDefaultTenantAdmin();
        _appService = Resolve<IEmployeeDottedLineManagersAppService>();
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

    private static CreateOrEditEmployeeDottedLineManagerDto Input(
        int employeeId, int managerId, DateTime start, DateTime end)
    {
        return new CreateOrEditEmployeeDottedLineManagerDto
        {
            EmployeeId = employeeId,
            ManagerId = managerId,
            StartDate = start,
            EndDate = end
        };
    }

    private async Task<EmployeeDottedLineManagerDto> SingleOf(int employeeId)
    {
        var result = await _appService.GetAll(new GetAllEmployeeDottedLineManagersInput { EmployeeId = employeeId });
        return result.Items.Single();
    }

    [Fact]
    public async Task Should_Create_With_Every_Legacy_Field()
    {
        //Arrange
        var employee = CreateTestEmployee("DM100");
        var manager = CreateTestEmployee("DM101");

        //Act
        await _appService.CreateOrEdit(Input(employee.Id, manager.Id,
            new DateTime(2026, 3, 1, 14, 30, 0), new DateTime(2026, 3, 10)));

        //Assert
        var row = await SingleOf(employee.Id);
        row.EmployeeCode.ShouldBe("DM100");
        row.EmployeeFullNameEn.ShouldBe("Name DM100");
        row.ManagerCode.ShouldBe("DM101");
        row.ManagerFullNameEn.ShouldBe("Name DM101");
        row.StartDate.ShouldBe(new DateTime(2026, 3, 1));
        row.EndDate.ShouldBe(new DateTime(2026, 3, 10));
    }

    [Fact]
    public async Task Should_Allow_A_One_Day_Record()
    {
        //Arrange
        var employee = CreateTestEmployee("DM110");
        var manager = CreateTestEmployee("DM111");

        //Act
        await _appService.CreateOrEdit(Input(employee.Id, manager.Id, new DateTime(2026, 3, 1), new DateTime(2026, 3, 1)));

        //Assert
        (await SingleOf(employee.Id)).EndDate.ShouldBe(new DateTime(2026, 3, 1));
    }

    [Fact]
    public async Task Should_Get_Names_For_Edit()
    {
        //Arrange
        var employee = CreateTestEmployee("DM120");
        var manager = CreateTestEmployee("DM121");
        await _appService.CreateOrEdit(Input(employee.Id, manager.Id, new DateTime(2026, 3, 1), new DateTime(2026, 3, 5)));
        var row = await SingleOf(employee.Id);

        //Act
        var output = await _appService.GetEmployeeDottedLineManagerForEdit(new EntityDto(row.Id));

        //Assert
        output.EmployeeDottedLineManager.ManagerId.ShouldBe(manager.Id);
        output.EmployeeCode.ShouldBe("DM120");
        output.EmployeeFullNameEn.ShouldBe("Name DM120");
        output.ManagerCode.ShouldBe("DM121");
        output.ManagerFullNameEn.ShouldBe("Name DM121");
    }

    [Fact]
    public async Task Should_Fail_To_Get_A_Missing_Record_For_Edit()
    {
        await Should.ThrowAsync<EntityNotFoundException>(() =>
            _appService.GetEmployeeDottedLineManagerForEdit(new EntityDto(999999)));
    }

    [Fact]
    public async Task Should_Update_Without_Conflicting_With_Itself()
    {
        //Arrange
        var employee = CreateTestEmployee("DM130");
        var manager = CreateTestEmployee("DM131");
        var other = CreateTestEmployee("DM132");
        await _appService.CreateOrEdit(Input(employee.Id, manager.Id, new DateTime(2026, 3, 1), new DateTime(2026, 3, 5)));
        var input = Input(employee.Id, other.Id, new DateTime(2026, 3, 2), new DateTime(2026, 3, 8));
        input.Id = (await SingleOf(employee.Id)).Id;

        //Act
        await _appService.CreateOrEdit(input);

        //Assert
        var row = await SingleOf(employee.Id);
        row.ManagerId.ShouldBe(other.Id);
        row.EndDate.ShouldBe(new DateTime(2026, 3, 8));
    }

    [Fact]
    public async Task Should_Reject_Blank_Employee()
    {
        var manager = CreateTestEmployee("DM141");

        (await Should.ThrowAsync<UserFriendlyException>(() => _appService.CreateOrEdit(
            Input(0, manager.Id, new DateTime(2026, 3, 1), new DateTime(2026, 3, 5)))))
            .Message.ShouldBe("Employee cannot be blank.");
    }

    [Fact]
    public async Task Should_Reject_Blank_Manager()
    {
        var employee = CreateTestEmployee("DM142");

        (await Should.ThrowAsync<UserFriendlyException>(() => _appService.CreateOrEdit(
            Input(employee.Id, 0, new DateTime(2026, 3, 1), new DateTime(2026, 3, 5)))))
            .Message.ShouldBe("Manager cannot be blank.");
    }

    [Fact]
    public async Task Should_Reject_Blank_Dates()
    {
        var employee = CreateTestEmployee("DM143");
        var manager = CreateTestEmployee("DM144");

        (await Should.ThrowAsync<UserFriendlyException>(() => _appService.CreateOrEdit(
            Input(employee.Id, manager.Id, default, new DateTime(2026, 3, 5)))))
            .Message.ShouldBe("Start Date cannot be null.");
        (await Should.ThrowAsync<UserFriendlyException>(() => _appService.CreateOrEdit(
            Input(employee.Id, manager.Id, new DateTime(2026, 3, 1), default))))
            .Message.ShouldBe("End Date cannot be null.");
    }

    [Fact]
    public async Task Should_Reject_End_Before_Start()
    {
        var employee = CreateTestEmployee("DM145");
        var manager = CreateTestEmployee("DM146");

        (await Should.ThrowAsync<UserFriendlyException>(() => _appService.CreateOrEdit(
            Input(employee.Id, manager.Id, new DateTime(2026, 3, 5), new DateTime(2026, 3, 4)))))
            .Message.ShouldBe("End date cannot be earlier than start date.");
    }

    [Theory]
    [InlineData(10, 12)] // shares the last day
    [InlineData(1, 5)] // shares the first day
    [InlineData(6, 8)] // inside
    [InlineData(1, 20)] // around
    public async Task Should_Reject_An_Overlap_And_Name_The_Employee(int startDay, int endDay)
    {
        //Arrange
        var employee = CreateTestEmployee("DM150");
        var manager = CreateTestEmployee("DM151");
        var other = CreateTestEmployee("DM152");
        await _appService.CreateOrEdit(Input(employee.Id, manager.Id, new DateTime(2026, 3, 5), new DateTime(2026, 3, 10)));

        //Act
        var exception = await Should.ThrowAsync<UserFriendlyException>(() => _appService.CreateOrEdit(
            Input(employee.Id, other.Id, new DateTime(2026, 3, startDay), new DateTime(2026, 3, endDay))));

        //Assert
        exception.Message.ShouldBe("Dotted line manager conflict found with another dotted line manager for employee: DM150 Name DM150");
    }

    [Fact]
    public async Task Should_Allow_Adjacent_Periods_And_The_Same_Period_For_Another_Employee()
    {
        //Arrange
        var employee = CreateTestEmployee("DM160");
        var manager = CreateTestEmployee("DM161");
        var other = CreateTestEmployee("DM162");
        await _appService.CreateOrEdit(Input(employee.Id, manager.Id, new DateTime(2026, 3, 5), new DateTime(2026, 3, 10)));

        //Act
        await _appService.CreateOrEdit(Input(employee.Id, manager.Id, new DateTime(2026, 3, 11), new DateTime(2026, 3, 12)));
        await _appService.CreateOrEdit(Input(other.Id, manager.Id, new DateTime(2026, 3, 5), new DateTime(2026, 3, 10)));

        //Assert
        (await _appService.GetAll(new GetAllEmployeeDottedLineManagersInput { EmployeeId = employee.Id })).TotalCount.ShouldBe(2);
        (await _appService.GetAll(new GetAllEmployeeDottedLineManagersInput { EmployeeId = other.Id })).TotalCount.ShouldBe(1);
    }

    [Fact]
    public async Task Should_Free_The_Dates_When_A_Record_Is_Deleted()
    {
        //Arrange
        var employee = CreateTestEmployee("DM180");
        var manager = CreateTestEmployee("DM181");
        await _appService.CreateOrEdit(Input(employee.Id, manager.Id, new DateTime(2026, 3, 5), new DateTime(2026, 3, 10)));

        //Act
        await _appService.Delete(new EntityDto((await SingleOf(employee.Id)).Id));
        await _appService.CreateOrEdit(Input(employee.Id, manager.Id, new DateTime(2026, 3, 6), new DateTime(2026, 3, 7)));

        //Assert
        (await SingleOf(employee.Id)).StartDate.ShouldBe(new DateTime(2026, 3, 6));
    }

    [Theory]
    [InlineData("DM190")] // employee code
    [InlineData("Name DM191")] // manager name
    [InlineData("  DM191 ")] // manager code, untrimmed
    public async Task Should_Filter_Across_Employees(string filter)
    {
        //Arrange
        var employee = CreateTestEmployee("DM190");
        var manager = CreateTestEmployee("DM191");
        var other = CreateTestEmployee("DM192");
        var otherManager = CreateTestEmployee("DM193");
        await _appService.CreateOrEdit(Input(employee.Id, manager.Id, new DateTime(2026, 3, 5), new DateTime(2026, 3, 10)));
        await _appService.CreateOrEdit(Input(other.Id, otherManager.Id, new DateTime(2026, 3, 5), new DateTime(2026, 3, 10)));

        //Act
        var result = await _appService.GetAll(new GetAllEmployeeDottedLineManagersInput { Filter = filter });

        //Assert
        result.TotalCount.ShouldBe(1);
        result.Items.Single().EmployeeId.ShouldBe(employee.Id);
    }

    [Theory]
    [InlineData("employee.code ASC")]
    [InlineData("employee.fullNameEn ASC")]
    [InlineData("manager.fullNameEn ASC")]
    public async Task Should_Sort_By_The_List_Columns(string sorting)
    {
        //Arrange
        var a = CreateTestEmployee("DMA1");
        var b = CreateTestEmployee("DMB1");
        var managerA = CreateTestEmployee("DMC1");
        var managerB = CreateTestEmployee("DMD1");
        await _appService.CreateOrEdit(Input(b.Id, managerB.Id, new DateTime(2026, 3, 5), new DateTime(2026, 3, 10)));
        await _appService.CreateOrEdit(Input(a.Id, managerA.Id, new DateTime(2026, 3, 5), new DateTime(2026, 3, 10)));

        //Act
        var result = await _appService.GetAll(new GetAllEmployeeDottedLineManagersInput { Sorting = sorting, Filter = "DM" });

        //Assert
        result.Items.Select(i => i.EmployeeCode).ShouldBe(new[] { "DMA1", "DMB1" });
    }

    [Fact]
    public async Task Should_Offer_Employees_For_Lookup()
    {
        //Arrange
        CreateTestEmployee("DM1000");
        CreateTestEmployee("DM999");

        //Act
        var result = await _appService.GetEmployeesForLookup(new GetEmployeeDottedLineManagerEmployeesInput { Filter = "DM" });

        //Assert
        result.Items.Select(i => i.Code).ShouldBe(new[] { "DM999", "DM1000" });
        result.Items[0].NameEn.ShouldBe("Name DM999");
    }

    [Fact]
    public void Should_Register_The_Dotted_Line_Manager_Screen_With_A_Unique_Code_And_Permission()
    {
        //Act
        var screen = ScreenCatalog.All.Single(s => s.Route == "/app/admin/employee-dotted-line-managers");

        //Assert
        ScreenCatalog.All.Count(s => s.Code == screen.Code).ShouldBe(1);
        Resolve<IPermissionManager>()
            .GetPermissionOrNull(AppPermissions.Pages_PersonnelAdministration_EmployeeDottedLineManagers)
            .ShouldNotBeNull();
    }
}
