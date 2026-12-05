using System;
using System.Linq;
using System.Threading.Tasks;
using Abp.UI;
using HCMv3.GeneralMasterInfo;
using HCMv3.PayrollManagement;
using HCMv3.PersonnelAdministration;
using HCMv3.PersonnelAdministration.Dto;
using Shouldly;
using Xunit;

namespace HCMv3.Tests.PersonnelAdministration;

// ReSharper disable once InconsistentNaming
public class EmployeeDependantsAppService_Tests : AppTestBase
{
    private readonly IEmployeeDependantsAppService _appService;

    public EmployeeDependantsAppService_Tests()
    {
        LoginAsDefaultTenantAdmin();
        _appService = Resolve<IEmployeeDependantsAppService>();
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

    private DependantType CreateTestDependantType(string code)
    {
        DependantType dependantType = null;
        UsingDbContext(context =>
        {
            dependantType = context.Set<DependantType>().Add(new DependantType
            {
                TenantId = AbpSession.TenantId ?? 1,
                Code = code,
                NameEn = code,
                NameAr = code
            }).Entity;
        });
        return dependantType;
    }

    private TicketType CreateTestTicketType(string code)
    {
        TicketType ticketType = null;
        UsingDbContext(context =>
        {
            ticketType = context.Set<TicketType>().Add(new TicketType
            {
                TenantId = AbpSession.TenantId ?? 1,
                Code = code,
                NameEn = code,
                NameAr = code
            }).Entity;
        });
        return ticketType;
    }

    [Fact]
    public async Task Should_Create_Dependant()
    {
        //Arrange
        var employee = CreateTestEmployee("EDP100");
        var dependantType = CreateTestDependantType("DT100");
        var ticketType = CreateTestTicketType("DTT100");

        //Act
        await _appService.CreateOrEdit(new CreateOrEditEmployeeDependantDto
        {
            EmployeeId = employee.Id,
            NameEn = "Child One",
            NameAr = "الطفل الأول",
            DependantTypeId = dependantType.Id,
            BirthDate = new DateTime(2015, 1, 1),
            TicketTypeId = ticketType.Id,
            StartDate = new DateTime(2024, 1, 1),
            EndDate = new DateTime(9999, 12, 31)
        });

        //Assert
        var result = await _appService.GetAll(new GetAllEmployeeDependantsInput { EmployeeId = employee.Id });
        result.TotalCount.ShouldBe(1);
        result.Items[0].NameEn.ShouldBe("Child One");
    }

    private CreateOrEditEmployeeDependantDto NewDependant(int employeeId, int dependantTypeId, int ticketTypeId,
        DateTime startDate, DateTime endDate)
    {
        return new CreateOrEditEmployeeDependantDto
        {
            EmployeeId = employeeId,
            NameEn = "Child",
            NameAr = "طفل",
            DependantTypeId = dependantTypeId,
            BirthDate = new DateTime(2015, 1, 1),
            TicketTypeId = ticketTypeId,
            StartDate = startDate,
            EndDate = endDate
        };
    }

    private void AddException(int dependantId, DateTime startDate, DateTime endDate)
    {
        UsingDbContext(context =>
        {
            context.EmployeeDependantExceptions.Add(new EmployeeDependantException
            {
                TenantId = AbpSession.TenantId ?? 1,
                EmployeeDependantId = dependantId,
                ExceptionBenefitType = ExceptionBenefitType.Ticket,
                StartDate = startDate,
                EndDate = endDate,
                Amount = 10
            });
        });
    }

    [Fact]
    public async Task Should_Return_Id_Of_Created_Dependant()
    {
        //Arrange
        var employee = CreateTestEmployee("EDP300");
        var dependantType = CreateTestDependantType("DT300");
        var ticketType = CreateTestTicketType("DTT300");

        //Act
        var id = await _appService.CreateOrEdit(NewDependant(employee.Id, dependantType.Id, ticketType.Id,
            new DateTime(2024, 1, 1), new DateTime(9999, 12, 31)));

        //Assert
        id.ShouldBeGreaterThan(0);
        var forEdit = await _appService.GetEmployeeDependantForEdit(new Abp.Application.Services.Dto.EntityDto(id));
        forEdit.EmployeeDependant.Id.ShouldBe(id);
        forEdit.EmployeeCode.ShouldBe("EDP300");
        forEdit.EmployeeFullNameEn.ShouldBe("F L");
    }

    [Fact]
    public async Task Should_Move_EndDate_Up_To_StartDate_When_StartDate_Is_Later()
    {
        //Arrange
        var employee = CreateTestEmployee("EDP400");
        var dependantType = CreateTestDependantType("DT400");
        var ticketType = CreateTestTicketType("DTT400");

        //Act
        var id = await _appService.CreateOrEdit(NewDependant(employee.Id, dependantType.Id, ticketType.Id,
            new DateTime(2024, 6, 1), new DateTime(2024, 1, 1)));

        //Assert
        var forEdit = await _appService.GetEmployeeDependantForEdit(new Abp.Application.Services.Dto.EntityDto(id));
        forEdit.EmployeeDependant.EndDate.ShouldBe(new DateTime(2024, 6, 1));
    }

    [Fact]
    public async Task Should_Allow_Same_TicketType_In_Periods_That_Do_Not_Overlap()
    {
        //Arrange
        var employee = CreateTestEmployee("EDP500");
        var dependantType = CreateTestDependantType("DT500");
        var ticketType = CreateTestTicketType("DTT500");
        await _appService.CreateOrEdit(NewDependant(employee.Id, dependantType.Id, ticketType.Id,
            new DateTime(2023, 1, 1), new DateTime(2023, 12, 31)));

        //Act
        await _appService.CreateOrEdit(NewDependant(employee.Id, dependantType.Id, ticketType.Id,
            new DateTime(2024, 1, 1), new DateTime(9999, 12, 31)));

        //Assert
        var result = await _appService.GetAll(new GetAllEmployeeDependantsInput { EmployeeId = employee.Id });
        result.TotalCount.ShouldBe(2);
    }

    [Fact]
    public async Task Should_Throw_When_Dates_Change_Leave_An_Exception_Outside_The_Period()
    {
        //Arrange
        var employee = CreateTestEmployee("EDP600");
        var dependantType = CreateTestDependantType("DT600");
        var ticketType = CreateTestTicketType("DTT600");
        var input = NewDependant(employee.Id, dependantType.Id, ticketType.Id,
            new DateTime(2024, 1, 1), new DateTime(9999, 12, 31));
        var id = await _appService.CreateOrEdit(input);
        AddException(id, new DateTime(2024, 1, 1), new DateTime(2024, 12, 31));

        input.Id = id;
        input.StartDate = new DateTime(2024, 6, 1);

        //Act & Assert
        await Should.ThrowAsync<UserFriendlyException>(async () => await _appService.CreateOrEdit(input));
    }

    [Fact]
    public async Task Should_Save_When_Exceptions_Stay_Inside_The_New_Period()
    {
        //Arrange
        var employee = CreateTestEmployee("EDP700");
        var dependantType = CreateTestDependantType("DT700");
        var ticketType = CreateTestTicketType("DTT700");
        var input = NewDependant(employee.Id, dependantType.Id, ticketType.Id,
            new DateTime(2024, 1, 1), new DateTime(9999, 12, 31));
        var id = await _appService.CreateOrEdit(input);
        AddException(id, new DateTime(2024, 3, 1), new DateTime(2024, 6, 30));

        input.Id = id;
        input.StartDate = new DateTime(2024, 2, 1);
        input.EndDate = new DateTime(2024, 12, 31);

        //Act
        await _appService.CreateOrEdit(input);

        //Assert
        var forEdit = await _appService.GetEmployeeDependantForEdit(new Abp.Application.Services.Dto.EntityDto(id));
        forEdit.EmployeeDependant.StartDate.ShouldBe(new DateTime(2024, 2, 1));
    }

    [Fact]
    public async Task Should_Delete_Exceptions_With_The_Dependant()
    {
        //Arrange
        var employee = CreateTestEmployee("EDP800");
        var dependantType = CreateTestDependantType("DT800");
        var ticketType = CreateTestTicketType("DTT800");
        var id = await _appService.CreateOrEdit(NewDependant(employee.Id, dependantType.Id, ticketType.Id,
            new DateTime(2024, 1, 1), new DateTime(9999, 12, 31)));
        AddException(id, new DateTime(2024, 1, 1), new DateTime(2024, 12, 31));

        //Act
        await _appService.Delete(new Abp.Application.Services.Dto.EntityDto(id));

        //Assert
        UsingDbContext(context =>
        {
            context.EmployeeDependantExceptions.Count(e => e.EmployeeDependantId == id && !e.IsDeleted).ShouldBe(0);
            context.EmployeeDependants.Count(d => d.Id == id && !d.IsDeleted).ShouldBe(0);
        });
    }

    [Fact]
    public async Task Should_Filter_All_Employees_List_By_Employee_Code_Or_Dependant_Name()
    {
        //Arrange
        var employee = CreateTestEmployee("EDP900");
        var dependantType = CreateTestDependantType("DT900");
        var ticketType = CreateTestTicketType("DTT900");
        var input = NewDependant(employee.Id, dependantType.Id, ticketType.Id,
            new DateTime(2024, 1, 1), new DateTime(9999, 12, 31));
        input.NameEn = "Zebediah";
        await _appService.CreateOrEdit(input);

        //Act
        var byCode = await _appService.GetAll(new GetAllEmployeeDependantsInput { Filter = "EDP900" });
        var byName = await _appService.GetAll(new GetAllEmployeeDependantsInput { Filter = "Zebediah" });

        //Assert
        byCode.TotalCount.ShouldBe(1);
        byName.TotalCount.ShouldBe(1);
        byName.Items[0].EmployeeCode.ShouldBe("EDP900");
    }

    [Fact]
    public async Task Should_Leave_Out_Employee_Own_Ticket_Type_From_Lookup()
    {
        //Arrange
        var ownTicket = CreateTestTicketType("1");
        var childTicket = CreateTestTicketType("DTT1000");

        //Act
        var result = await _appService.GetTicketTypesForLookup();

        //Assert
        result.Items.ShouldNotContain(t => t.Id == ownTicket.Id);
        result.Items.ShouldContain(t => t.Id == childTicket.Id);
    }

    [Fact]
    public async Task Should_Find_Employees_For_Lookup_By_Code()
    {
        //Arrange
        var employee = CreateTestEmployee("EDP1100");

        //Act
        var result = await _appService.GetEmployeesForLookup(new GetEmployeeDependantEmployeesInput { Filter = "EDP1100" });

        //Assert
        result.Items.ShouldContain(e => e.Id == employee.Id && e.NameEn == "F L");
    }

    [Fact]
    public async Task Should_Throw_On_Overlapping_Dependant_For_Same_TicketType()
    {
        //Arrange
        var employee = CreateTestEmployee("EDP200");
        var dependantType = CreateTestDependantType("DT200");
        var ticketType = CreateTestTicketType("DTT200");

        await _appService.CreateOrEdit(new CreateOrEditEmployeeDependantDto
        {
            EmployeeId = employee.Id,
            NameEn = "Child One",
            NameAr = "الطفل الأول",
            DependantTypeId = dependantType.Id,
            BirthDate = new DateTime(2015, 1, 1),
            TicketTypeId = ticketType.Id,
            StartDate = new DateTime(2024, 1, 1),
            EndDate = new DateTime(9999, 12, 31)
        });

        //Act & Assert
        await Should.ThrowAsync<UserFriendlyException>(async () =>
            await _appService.CreateOrEdit(new CreateOrEditEmployeeDependantDto
            {
                EmployeeId = employee.Id,
                NameEn = "Child Two",
                NameAr = "الطفل الثاني",
                DependantTypeId = dependantType.Id,
                BirthDate = new DateTime(2016, 1, 1),
                TicketTypeId = ticketType.Id,
                StartDate = new DateTime(2024, 6, 1),
                EndDate = new DateTime(9999, 12, 31)
            }));
    }
}
