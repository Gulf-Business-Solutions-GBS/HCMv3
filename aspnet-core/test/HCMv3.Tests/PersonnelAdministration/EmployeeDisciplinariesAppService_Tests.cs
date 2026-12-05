using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using HCMv3.GeneralMasterInfo;
using HCMv3.PersonnelAdministration;
using HCMv3.PersonnelAdministration.Dto;
using Shouldly;
using Xunit;

namespace HCMv3.Tests.PersonnelAdministration;

// ReSharper disable once InconsistentNaming
public class EmployeeDisciplinariesAppService_Tests : AppTestBase
{
    private readonly IEmployeeDisciplinariesAppService _appService;

    public EmployeeDisciplinariesAppService_Tests()
    {
        LoginAsDefaultTenantAdmin();
        _appService = Resolve<IEmployeeDisciplinariesAppService>();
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

    private DisciplinaryType CreateTestDisciplinaryType(string code)
    {
        DisciplinaryType type = null;
        UsingDbContext(context =>
        {
            type = context.Set<DisciplinaryType>().Add(new DisciplinaryType
            {
                TenantId = AbpSession.TenantId ?? 1,
                Code = code,
                NameEn = code,
                NameAr = code
            }).Entity;
        });
        return type;
    }

    [Fact]
    public async Task Should_Create_EmployeeDisciplinary()
    {
        //Arrange
        var employee = CreateTestEmployee("ED100");
        var type = CreateTestDisciplinaryType("DT100");

        //Act
        await _appService.CreateOrEdit(new CreateOrEditEmployeeDisciplinaryDto
        {
            EmployeeId = employee.Id,
            DisciplinaryTypeId = type.Id,
            DisciplinaryDate = new DateTime(2024, 3, 15),
            DisciplinaryTime = new DateTime(2024, 3, 15, 9, 0, 0),
            Severity = Severity.Moderate
        });

        //Assert
        var result = await _appService.GetAll(new GetAllEmployeeDisciplinariesInput { EmployeeId = employee.Id });
        result.TotalCount.ShouldBe(1);
        result.Items[0].DisciplinaryTypeNameEn.ShouldBe("DT100");
    }

    private async Task CreateViolation(int employeeId, int typeId)
    {
        await _appService.CreateOrEdit(new CreateOrEditEmployeeDisciplinaryDto
        {
            EmployeeId = employeeId,
            DisciplinaryTypeId = typeId,
            DisciplinaryDate = new DateTime(2024, 3, 15),
            DisciplinaryTime = new DateTime(2024, 3, 15, 9, 0, 0),
            Severity = Severity.Minor
        });
    }

    [Fact]
    public async Task Should_List_Every_Employees_Violations_When_No_Employee_Given()
    {
        //Arrange
        var type = CreateTestDisciplinaryType("DT200");
        await CreateViolation(CreateTestEmployee("ED201").Id, type.Id);
        await CreateViolation(CreateTestEmployee("ED202").Id, type.Id);

        //Act
        var result = await _appService.GetAll(new GetAllEmployeeDisciplinariesInput());

        //Assert
        result.TotalCount.ShouldBe(2);
    }

    [Fact]
    public async Task Should_Filter_By_Employee_Code()
    {
        //Arrange
        var type = CreateTestDisciplinaryType("DT300");
        await CreateViolation(CreateTestEmployee("ED301").Id, type.Id);
        await CreateViolation(CreateTestEmployee("ED302").Id, type.Id);

        //Act
        var result = await _appService.GetAll(new GetAllEmployeeDisciplinariesInput { Filter = "ED302" });

        //Assert
        result.Items.ShouldHaveSingleItem().EmployeeCode.ShouldBe("ED302");
    }

    [Fact]
    public async Task Should_Offer_Employees_For_The_List_Picker()
    {
        //Arrange
        CreateTestEmployee("ED401");

        //Act
        var result = await _appService.GetEmployeesForLookup(new GetEmployeeDisciplinaryEmployeesInput { Filter = "ED401" });

        //Assert
        var employee = result.Items.ShouldHaveSingleItem();
        employee.Code.ShouldBe("ED401");
        employee.NameEn.ShouldBe("F L");
    }

    [Fact]
    public async Task Should_Return_Employee_Code_And_Name_For_Edit()
    {
        //Arrange
        var employee = CreateTestEmployee("ED501");
        await CreateViolation(employee.Id, CreateTestDisciplinaryType("DT500").Id);
        var id = (await _appService.GetAll(new GetAllEmployeeDisciplinariesInput { EmployeeId = employee.Id })).Items[0].Id;

        //Act
        var result = await _appService.GetEmployeeDisciplinaryForEdit(new Abp.Application.Services.Dto.EntityDto(id));

        //Assert
        result.EmployeeCode.ShouldBe("ED501");
        result.EmployeeFullNameEn.ShouldBe("F L");
    }

    [Fact]
    public void Should_Use_The_Four_LHRMS_Severities_With_Their_Stored_Values()
    {
        //Act
        var values = System.Enum.GetValues<Severity>()
            .ToDictionary(s => s.ToString(), s => (int)s);

        //Assert
        values.ShouldBe(new Dictionary<string, int>
        {
            ["Minor"] = 0,
            ["Moderate"] = 1,
            ["Serious"] = 2,
            ["Critical"] = 3
        });
    }

    [Fact]
    public void Should_Register_The_Employee_Violation_Screen()
    {
        //Act
        var screen = System.Linq.Enumerable.Single(HCMv3.Navigation.ScreenCatalog.All,
            s => s.Route == "/app/admin/employee-disciplinaries");

        //Assert
        System.Linq.Enumerable.Count(HCMv3.Navigation.ScreenCatalog.All, s => s.Code == screen.Code).ShouldBe(1);
        screen.PermissionName.ShouldBe(HCMv3.Authorization.AppPermissions.Pages_PersonnelAdministration_EmployeeDisciplinaries);
    }
}
