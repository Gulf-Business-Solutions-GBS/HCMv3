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
public class EmployeeBenefitExceptionsAppService_Tests : AppTestBase
{
    private readonly IEmployeeBenefitExceptionsAppService _appService;

    public EmployeeBenefitExceptionsAppService_Tests()
    {
        LoginAsDefaultTenantAdmin();
        _appService = Resolve<IEmployeeBenefitExceptionsAppService>();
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

    [Fact]
    public async Task Should_Create_EmployeeBenefitException()
    {
        //Arrange
        var employee = CreateTestEmployee("EBE100");

        //Act
        await _appService.CreateOrEdit(new CreateOrEditEmployeeBenefitExceptionDto
        {
            EmployeeId = employee.Id,
            ExceptionBenefitType = ExceptionBenefitType.HealthReimbursment,
            StartDate = new DateTime(2024, 1, 1),
            EndDate = new DateTime(9999, 12, 31),
            Amount = 500
        });

        //Assert
        var result = await _appService.GetAll(new GetAllEmployeeBenefitExceptionsInput { EmployeeId = employee.Id });
        result.TotalCount.ShouldBe(1);
    }

    [Fact]
    public async Task Should_Throw_When_Overlapping_ExceptionBenefitType()
    {
        //Arrange
        var employee = CreateTestEmployee("EBE200");

        await _appService.CreateOrEdit(new CreateOrEditEmployeeBenefitExceptionDto
        {
            EmployeeId = employee.Id,
            ExceptionBenefitType = ExceptionBenefitType.Ticket,
            StartDate = new DateTime(2024, 1, 1),
            EndDate = new DateTime(9999, 12, 31),
            Amount = 200
        });

        //Act & Assert
        await Assert.ThrowsAsync<UserFriendlyException>(async () =>
            await _appService.CreateOrEdit(new CreateOrEditEmployeeBenefitExceptionDto
            {
                EmployeeId = employee.Id,
                ExceptionBenefitType = ExceptionBenefitType.Ticket,
                StartDate = new DateTime(2024, 6, 1),
                EndDate = new DateTime(9999, 12, 31),
                Amount = 300
            }));
    }

    private static CreateOrEditEmployeeBenefitExceptionDto Input(
        int employeeId, ExceptionBenefitType type, DateTime start, DateTime end, double amount = 100, string comments = null)
    {
        return new CreateOrEditEmployeeBenefitExceptionDto
        {
            EmployeeId = employeeId,
            ExceptionBenefitType = type,
            StartDate = start,
            EndDate = end,
            Amount = amount,
            Comments = comments
        };
    }

    private async Task<EmployeeBenefitExceptionDto> SingleOf(int employeeId)
    {
        return (await _appService.GetAll(new GetAllEmployeeBenefitExceptionsInput { EmployeeId = employeeId })).Items.Single();
    }

    [Fact]
    public async Task Should_Save_Every_Legacy_Field()
    {
        //Arrange
        var employee = CreateTestEmployee("EBE300");

        //Act
        await _appService.CreateOrEdit(Input(employee.Id, ExceptionBenefitType.HealthReimbursment,
            new DateTime(2026, 3, 1, 14, 30, 0), new DateTime(9999, 12, 31), 312.375, "Board approval"));

        //Assert
        var row = await SingleOf(employee.Id);
        row.EmployeeCode.ShouldBe("EBE300");
        row.EmployeeFullNameEn.ShouldBe("Name EBE300");
        row.ExceptionBenefitType.ShouldBe(ExceptionBenefitType.HealthReimbursment);
        row.StartDate.ShouldBe(new DateTime(2026, 3, 1));
        row.EndDate.ShouldBe(new DateTime(9999, 12, 31));
        row.Amount.ShouldBe(312.375);
        row.Comments.ShouldBe("Board approval");
    }

    [Fact]
    public async Task Should_Get_For_Edit_With_The_Employee_Name()
    {
        //Arrange
        var employee = CreateTestEmployee("EBE310");
        await _appService.CreateOrEdit(Input(employee.Id, ExceptionBenefitType.Ticket, new DateTime(2026, 3, 1), new DateTime(2026, 3, 5), 75));

        //Act
        var output = await _appService.GetEmployeeBenefitExceptionForEdit(new EntityDto((await SingleOf(employee.Id)).Id));

        //Assert
        output.EmployeeBenefitException.EmployeeId.ShouldBe(employee.Id);
        output.EmployeeBenefitException.Amount.ShouldBe(75);
        output.EmployeeCode.ShouldBe("EBE310");
        output.EmployeeFullNameEn.ShouldBe("Name EBE310");
    }

    [Fact]
    public async Task Should_Fail_To_Get_A_Missing_Record_For_Edit()
    {
        await Should.ThrowAsync<EntityNotFoundException>(() =>
            _appService.GetEmployeeBenefitExceptionForEdit(new EntityDto(999999)));
    }

    [Fact]
    public async Task Should_Update_Without_Overlapping_Itself()
    {
        //Arrange
        var employee = CreateTestEmployee("EBE320");
        await _appService.CreateOrEdit(Input(employee.Id, ExceptionBenefitType.Ticket, new DateTime(2026, 3, 1), new DateTime(2026, 3, 5)));
        var input = Input(employee.Id, ExceptionBenefitType.Ticket, new DateTime(2026, 3, 2), new DateTime(2026, 3, 9), 0, "Changed");
        input.Id = (await SingleOf(employee.Id)).Id;

        //Act
        await _appService.CreateOrEdit(input);

        //Assert
        var row = await SingleOf(employee.Id);
        row.EndDate.ShouldBe(new DateTime(2026, 3, 9));
        row.Amount.ShouldBe(0);
        row.Comments.ShouldBe("Changed");
    }

    [Fact]
    public async Task Should_Free_The_Dates_When_Deleted()
    {
        //Arrange
        var employee = CreateTestEmployee("EBE330");
        await _appService.CreateOrEdit(Input(employee.Id, ExceptionBenefitType.Ticket, new DateTime(2026, 3, 1), new DateTime(2026, 3, 5)));

        //Act
        await _appService.Delete(new EntityDto((await SingleOf(employee.Id)).Id));
        await _appService.CreateOrEdit(Input(employee.Id, ExceptionBenefitType.Ticket, new DateTime(2026, 3, 2), new DateTime(2026, 3, 3)));

        //Assert
        (await SingleOf(employee.Id)).StartDate.ShouldBe(new DateTime(2026, 3, 2));
    }

    [Fact]
    public async Task Should_Reject_Blank_Employee()
    {
        (await Should.ThrowAsync<UserFriendlyException>(() => _appService.CreateOrEdit(
            Input(0, ExceptionBenefitType.Ticket, new DateTime(2026, 3, 1), new DateTime(2026, 3, 5)))))
            .Message.ShouldBe("Employee cannot be blank.");
    }

    [Fact]
    public async Task Should_Reject_Blank_Dates()
    {
        var employee = CreateTestEmployee("EBE340");

        (await Should.ThrowAsync<UserFriendlyException>(() => _appService.CreateOrEdit(
            Input(employee.Id, ExceptionBenefitType.Ticket, default, new DateTime(2026, 3, 5)))))
            .Message.ShouldBe("Start Date cannot be null.");
        (await Should.ThrowAsync<UserFriendlyException>(() => _appService.CreateOrEdit(
            Input(employee.Id, ExceptionBenefitType.Ticket, new DateTime(2026, 3, 1), default))))
            .Message.ShouldBe("End Date cannot be null.");
    }

    [Fact]
    public async Task Should_Reject_End_Before_Start()
    {
        var employee = CreateTestEmployee("EBE350");

        (await Should.ThrowAsync<UserFriendlyException>(() => _appService.CreateOrEdit(
            Input(employee.Id, ExceptionBenefitType.Ticket, new DateTime(2026, 3, 5), new DateTime(2026, 3, 4)))))
            .Message.ShouldBe("End date cannot be earlier than start date.");
    }

    [Theory]
    [InlineData(10, 12)] // shares the last day
    [InlineData(1, 5)] // shares the first day
    [InlineData(6, 8)] // inside
    [InlineData(1, 20)] // around
    public async Task Should_Reject_An_Overlap_And_Name_The_Existing_Period(int startDay, int endDay)
    {
        //Arrange
        var employee = CreateTestEmployee("EBE360");
        await _appService.CreateOrEdit(Input(employee.Id, ExceptionBenefitType.Ticket, new DateTime(2026, 3, 5), new DateTime(2026, 3, 10)));

        //Act
        var exception = await Should.ThrowAsync<UserFriendlyException>(() => _appService.CreateOrEdit(
            Input(employee.Id, ExceptionBenefitType.Ticket, new DateTime(2026, 3, startDay), new DateTime(2026, 3, endDay))));

        //Assert
        exception.Message.ShouldBe("Employee Benefit Exception information can't be overlapped. Employee: EBE360 Name EBE360, " +
                                   "Exception Benefit Type: Ticket, Start Date: 05/03/2026, End Date: 10/03/2026");
    }

    [Fact]
    public async Task Should_Allow_Adjacent_Periods_Another_Type_And_Another_Employee()
    {
        //Arrange
        var employee = CreateTestEmployee("EBE370");
        var other = CreateTestEmployee("EBE371");
        await _appService.CreateOrEdit(Input(employee.Id, ExceptionBenefitType.Ticket, new DateTime(2026, 3, 5), new DateTime(2026, 3, 10)));

        //Act
        await _appService.CreateOrEdit(Input(employee.Id, ExceptionBenefitType.Ticket, new DateTime(2026, 3, 11), new DateTime(2026, 3, 12)));
        await _appService.CreateOrEdit(Input(employee.Id, ExceptionBenefitType.HealthReimbursment, new DateTime(2026, 3, 5), new DateTime(2026, 3, 10)));
        await _appService.CreateOrEdit(Input(other.Id, ExceptionBenefitType.Ticket, new DateTime(2026, 3, 5), new DateTime(2026, 3, 10)));

        //Assert
        (await _appService.GetAll(new GetAllEmployeeBenefitExceptionsInput { EmployeeId = employee.Id })).TotalCount.ShouldBe(3);
        (await _appService.GetAll(new GetAllEmployeeBenefitExceptionsInput { EmployeeId = other.Id })).TotalCount.ShouldBe(1);
    }

    [Theory]
    [InlineData("EBE380")] // employee code
    [InlineData("Name EBE380")] // employee name
    [InlineData("  Family visit ")] // comments, untrimmed
    public async Task Should_Filter_Across_Employees(string filter)
    {
        //Arrange
        var employee = CreateTestEmployee("EBE380");
        var other = CreateTestEmployee("EBE381");
        await _appService.CreateOrEdit(Input(employee.Id, ExceptionBenefitType.Ticket, new DateTime(2026, 3, 5), new DateTime(2026, 3, 10), 10, "Family visit"));
        await _appService.CreateOrEdit(Input(other.Id, ExceptionBenefitType.Ticket, new DateTime(2026, 3, 5), new DateTime(2026, 3, 10), 10, "Other"));

        //Act
        var result = await _appService.GetAll(new GetAllEmployeeBenefitExceptionsInput { Filter = filter });

        //Assert
        result.TotalCount.ShouldBe(1);
        result.Items.Single().EmployeeId.ShouldBe(employee.Id);
    }

    [Theory]
    [InlineData("employee.code ASC")]
    [InlineData("employee.fullNameEn ASC")]
    [InlineData("exceptionBenefitType ASC")]
    [InlineData("startDate ASC")]
    [InlineData("endDate ASC")]
    [InlineData("amount ASC")]
    [InlineData("comments ASC")]
    public async Task Should_Sort_By_The_List_Columns(string sorting)
    {
        //Arrange
        var a = CreateTestEmployee("EBEA1");
        var b = CreateTestEmployee("EBEB1");
        await _appService.CreateOrEdit(Input(b.Id, ExceptionBenefitType.HealthReimbursment, new DateTime(2026, 3, 6), new DateTime(2026, 3, 12), 20, "Y"));
        await _appService.CreateOrEdit(Input(a.Id, ExceptionBenefitType.Ticket, new DateTime(2026, 3, 5), new DateTime(2026, 3, 10), 10, "X"));

        //Act
        var result = await _appService.GetAll(new GetAllEmployeeBenefitExceptionsInput { Sorting = sorting, Filter = "EBE" });

        //Assert
        result.Items.Select(i => i.EmployeeCode).ShouldBe(new[] { "EBEA1", "EBEB1" });
    }

    [Fact]
    public async Task Should_Offer_Employees_For_Lookup()
    {
        //Arrange
        CreateTestEmployee("EBE1000");
        CreateTestEmployee("EBE999");

        //Act
        var result = await _appService.GetEmployeesForLookup(new GetEmployeeBenefitExceptionEmployeesInput { Filter = "EBE" });

        //Assert
        result.Items.Select(i => i.Code).ShouldBe(new[] { "EBE999", "EBE1000" });
        result.Items[0].NameEn.ShouldBe("Name EBE999");
    }

    [Fact]
    public void Should_Register_The_Screen_With_A_Unique_Code_And_Permission()
    {
        //Act
        var screen = ScreenCatalog.All.Single(s => s.Route == "/app/admin/employee-benefit-exceptions");

        //Assert
        ScreenCatalog.All.Count(s => s.Code == screen.Code).ShouldBe(1);
        Resolve<IPermissionManager>()
            .GetPermissionOrNull(AppPermissions.Pages_PersonnelAdministration_EmployeeBenefitExceptions)
            .ShouldNotBeNull();
    }
}
