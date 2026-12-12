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
public class EmployeeWorkExperiencesAppService_Tests : AppTestBase
{
    private readonly IEmployeeWorkExperiencesAppService _appService;

    public EmployeeWorkExperiencesAppService_Tests()
    {
        LoginAsDefaultTenantAdmin();
        _appService = Resolve<IEmployeeWorkExperiencesAppService>();
    }

    private Employee CreateTestEmployee(string code)
    {
        Nationality nationality = null;
        Employee employee = null;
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

    private static CreateOrEditEmployeeWorkExperienceDto Input(
        int employeeId, DateTime start, DateTime end, string company = "Gulf Trading Co")
    {
        return new CreateOrEditEmployeeWorkExperienceDto
        {
            EmployeeId = employeeId,
            StartDate = start,
            EndDate = end,
            Company = company,
            Position = "Accountant",
            Location = "Kuwait City",
            ReasonForLeaving = "Career progression"
        };
    }

    private async Task<EmployeeWorkExperienceDto> SingleOf(int employeeId)
    {
        var result = await _appService.GetAll(new GetAllEmployeeWorkExperiencesInput { EmployeeId = employeeId });
        return result.Items.Single();
    }

    [Fact]
    public async Task Should_Create_And_Return_Every_Field_In_List_And_For_Edit()
    {
        //Arrange
        var employee = CreateTestEmployee("WE100");

        //Act
        await _appService.CreateOrEdit(Input(employee.Id, new DateTime(2015, 3, 10, 14, 30, 0), new DateTime(2018, 5, 9)));
        var row = await SingleOf(employee.Id);
        var output = await _appService.GetEmployeeWorkExperienceForEdit(new EntityDto(row.Id));

        //Assert
        row.EmployeeCode.ShouldBe("WE100");
        row.EmployeeFullNameEn.ShouldBe("Name WE100");
        row.StartDate.ShouldBe(new DateTime(2015, 3, 10));
        row.EndDate.ShouldBe(new DateTime(2018, 5, 9));
        row.TotalExperienceYears.ShouldBe(3);
        row.TotalExperienceMonths.ShouldBe(1);
        row.Company.ShouldBe("Gulf Trading Co");
        row.Position.ShouldBe("Accountant");
        row.Location.ShouldBe("Kuwait City");
        row.ReasonForLeaving.ShouldBe("Career progression");
        output.EmployeeCode.ShouldBe("WE100");
        output.EmployeeFullNameEn.ShouldBe("Name WE100");
        output.EmployeeWorkExperience.EmployeeId.ShouldBe(employee.Id);
        output.EmployeeWorkExperience.Company.ShouldBe("Gulf Trading Co");
        output.EmployeeWorkExperience.ReasonForLeaving.ShouldBe("Career progression");
    }

    [Fact]
    public async Task Should_Update_And_Recalculate_Total_Experience()
    {
        //Arrange
        var employee = CreateTestEmployee("WE110");
        await _appService.CreateOrEdit(Input(employee.Id, new DateTime(2015, 1, 1), new DateTime(2016, 1, 1)));
        var input = Input(employee.Id, new DateTime(2015, 1, 1), new DateTime(2017, 7, 1), "Other Co");
        input.Id = (await SingleOf(employee.Id)).Id;

        //Act
        await _appService.CreateOrEdit(input);

        //Assert
        var row = await SingleOf(employee.Id);
        row.Company.ShouldBe("Other Co");
        row.TotalExperienceYears.ShouldBe(2);
        row.TotalExperienceMonths.ShouldBe(6);
    }

    [Fact]
    public async Task Should_Delete()
    {
        //Arrange
        var employee = CreateTestEmployee("WE120");
        await _appService.CreateOrEdit(Input(employee.Id, new DateTime(2015, 1, 1), new DateTime(2016, 1, 1)));

        //Act
        await _appService.Delete(new EntityDto((await SingleOf(employee.Id)).Id));

        //Assert
        (await _appService.GetAll(new GetAllEmployeeWorkExperiencesInput { EmployeeId = employee.Id })).TotalCount.ShouldBe(0);
    }

    [Fact]
    public async Task Should_Fail_To_Get_A_Missing_Record_For_Edit()
    {
        await Should.ThrowAsync<EntityNotFoundException>(() =>
            _appService.GetEmployeeWorkExperienceForEdit(new EntityDto(999999)));
    }

    [Theory]
    [InlineData("employee", "Employee cannot be blank.")]
    [InlineData("company", "Company cannot be blank.")]
    [InlineData("start", "Start Date cannot be null.")]
    [InlineData("end", "End Date cannot be null.")]
    [InlineData("order", "End date cannot be earlier than start date.")]
    public async Task Should_Reject_An_Invalid_Field(string field, string message)
    {
        //Arrange
        var employee = CreateTestEmployee("WE130");
        var input = Input(
            field == "employee" ? 0 : employee.Id,
            field == "start" ? default : new DateTime(2015, 3, 5),
            field == "end" ? default : field == "order" ? new DateTime(2015, 3, 4) : new DateTime(2015, 3, 5),
            field == "company" ? " " : "Gulf Trading Co");

        //Act & Assert
        (await Should.ThrowAsync<UserFriendlyException>(() => _appService.CreateOrEdit(input)))
            .Message.ShouldBe(message);
    }

    [Theory]
    [InlineData(10, 12)] // shares the last day
    [InlineData(1, 5)] // shares the first day
    [InlineData(6, 8)] // inside
    [InlineData(1, 20)] // around
    public async Task Should_Reject_An_Overlap_And_Describe_The_Existing_Record(int startDay, int endDay)
    {
        //Arrange
        var employee = CreateTestEmployee("WE140");
        await _appService.CreateOrEdit(Input(employee.Id, new DateTime(2015, 3, 5), new DateTime(2015, 3, 10)));

        //Act
        var exception = await Should.ThrowAsync<UserFriendlyException>(() => _appService.CreateOrEdit(
            Input(employee.Id, new DateTime(2015, 3, startDay), new DateTime(2015, 3, endDay), "Other Co")));

        //Assert
        exception.Message.ShouldBe("Record already exists. Please check StartDate or EndDate should not overlap. " +
            "Employee: WE140 Name WE140, Company: Gulf Trading Co, Start Date: 05/03/2015, End Date: 10/03/2015");
    }

    [Fact]
    public async Task Should_Allow_Adjacent_Periods_And_Another_Employee()
    {
        //Arrange
        var employee = CreateTestEmployee("WE150");
        var other = CreateTestEmployee("WE151");
        var start = new DateTime(2015, 3, 5);
        var end = new DateTime(2015, 3, 10);
        await _appService.CreateOrEdit(Input(employee.Id, start, end));

        //Act
        await _appService.CreateOrEdit(Input(employee.Id, end.AddDays(1), new DateTime(9999, 12, 31)));
        await _appService.CreateOrEdit(Input(other.Id, start, end));

        //Assert
        (await _appService.GetAll(new GetAllEmployeeWorkExperiencesInput { EmployeeId = employee.Id })).TotalCount.ShouldBe(2);
        (await _appService.GetAll(new GetAllEmployeeWorkExperiencesInput { EmployeeId = other.Id })).TotalCount.ShouldBe(1);
    }

    [Theory]
    [InlineData("WE160")] // employee code
    [InlineData("Name WE160")] // employee name
    [InlineData("  Desert Oil ")] // company, untrimmed
    public async Task Should_Filter_Across_Employees(string filter)
    {
        //Arrange
        var employee = CreateTestEmployee("WE160");
        var other = CreateTestEmployee("WE161");
        await _appService.CreateOrEdit(Input(employee.Id, new DateTime(2015, 1, 1), new DateTime(2016, 1, 1), "Desert Oil"));
        await _appService.CreateOrEdit(Input(other.Id, new DateTime(2015, 1, 1), new DateTime(2016, 1, 1)));

        //Act
        var result = await _appService.GetAll(new GetAllEmployeeWorkExperiencesInput { Filter = filter });

        //Assert
        result.Items.Single().EmployeeId.ShouldBe(employee.Id);
    }

    [Fact]
    public async Task Should_Sort_By_Employee()
    {
        //Arrange
        var a = CreateTestEmployee("WEA1");
        var b = CreateTestEmployee("WEB1");
        await _appService.CreateOrEdit(Input(b.Id, new DateTime(2015, 1, 1), new DateTime(2016, 1, 1)));
        await _appService.CreateOrEdit(Input(a.Id, new DateTime(2015, 1, 1), new DateTime(2016, 1, 1)));

        //Act
        var result = await _appService.GetAll(new GetAllEmployeeWorkExperiencesInput { Sorting = "employee.code ASC", Filter = "WE" });

        //Assert
        result.Items.Select(i => i.EmployeeCode).ShouldBe(new[] { "WEA1", "WEB1" });
    }

    [Fact]
    public async Task Should_Offer_Employees_For_Lookup()
    {
        //Arrange
        CreateTestEmployee("WE1000");
        CreateTestEmployee("WE999");

        //Act
        var result = await _appService.GetEmployeesForLookup(new GetEmployeeWorkExperienceEmployeesInput { Filter = "WE" });

        //Assert
        result.Items.Select(i => i.Code).ShouldBe(new[] { "WE999", "WE1000" });
        result.Items[0].NameEn.ShouldBe("Name WE999");
    }

    [Fact]
    public void Should_Register_The_Work_Experience_Screen_With_A_Unique_Code_And_Permission()
    {
        //Act
        var screen = ScreenCatalog.All.Single(s => s.Route == "/app/admin/employee-work-experiences");

        //Assert
        ScreenCatalog.All.Count(s => s.Code == screen.Code).ShouldBe(1);
        Resolve<IPermissionManager>()
            .GetPermissionOrNull(AppPermissions.Pages_PersonnelAdministration_EmployeeWorkExperiences)
            .ShouldNotBeNull();
    }
}

// ReSharper disable once InconsistentNaming
public class EmployeeWorkExperience_CalculateTotalExperience_Tests
{
    [Theory]
    [InlineData("2015-01-01", "2015-01-01", 0, 0)]
    [InlineData("2015-01-01", "2016-01-01", 1, 0)]
    [InlineData("2015-01-01", "2015-12-31", 0, 11)]
    [InlineData("2015-03-10", "2018-05-09", 3, 1)] // the last month is not complete
    [InlineData("2015-03-10", "2018-05-10", 3, 2)]
    [InlineData("2015-11-01", "2017-02-01", 1, 3)] // across a year end
    [InlineData("2015-06-15", "2018-01-10", 2, 6)] // legacy failed here: January, earlier day
    [InlineData("2026-12-12", "9999-12-31", 7973, 0)] // open-ended, counted to that date as legacy
    public void Should_Count_Whole_Years_And_Months(string start, string end, int years, int months)
    {
        EmployeeWorkExperience.CalculateTotalExperience(DateTime.Parse(start), DateTime.Parse(end))
            .ShouldBe((years, months));
    }
}
