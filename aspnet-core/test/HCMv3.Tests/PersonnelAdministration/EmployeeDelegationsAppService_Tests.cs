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
using HCMv3.Workflow;
using Shouldly;
using Xunit;

namespace HCMv3.Tests.PersonnelAdministration;

// ReSharper disable once InconsistentNaming
public class EmployeeDelegationsAppService_Tests : AppTestBase
{
    private readonly IEmployeeDelegationsAppService _appService;

    public EmployeeDelegationsAppService_Tests()
    {
        LoginAsDefaultTenantAdmin();
        _appService = Resolve<IEmployeeDelegationsAppService>();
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

    private static CreateOrEditEmployeeDelegationDto Input(
        int employeeId, int delegateToId, DateTime start, DateTime end, string comments = null)
    {
        return new CreateOrEditEmployeeDelegationDto
        {
            EmployeeId = employeeId,
            DelegateToId = delegateToId,
            StartDate = start,
            EndDate = end,
            Comments = comments
        };
    }

    private async Task<EmployeeDelegationDto> SingleOf(int employeeId)
    {
        var result = await _appService.GetAll(new GetAllEmployeeDelegationsInput { EmployeeId = employeeId });
        return result.Items.Single();
    }

    [Fact]
    public async Task Should_Create_EmployeeDelegation()
    {
        //Arrange
        var employee = CreateTestEmployee("DL100");
        var delegateTo = CreateTestEmployee("DL101");

        //Act
        await _appService.CreateOrEdit(new CreateOrEditEmployeeDelegationDto
        {
            EmployeeId = employee.Id,
            DelegateToId = delegateTo.Id,
            StartDate = new DateTime(2020, 1, 1),
            EndDate = new DateTime(2020, 6, 1)
        });

        //Assert
        var result = await _appService.GetAll(new GetAllEmployeeDelegationsInput { EmployeeId = employee.Id });
        result.TotalCount.ShouldBe(1);
        result.Items[0].DelegateToId.ShouldBe(delegateTo.Id);
    }

    [Fact]
    public async Task Should_Get_EmployeeDelegation_For_Edit()
    {
        //Arrange
        var employee = CreateTestEmployee("DL200");
        var delegateTo = CreateTestEmployee("DL201");

        await _appService.CreateOrEdit(new CreateOrEditEmployeeDelegationDto
        {
            EmployeeId = employee.Id,
            DelegateToId = delegateTo.Id,
            StartDate = new DateTime(2020, 1, 1),
            EndDate = new DateTime(2020, 6, 1),
            Comments = "Test"
        });

        var created = await _appService.GetAll(new GetAllEmployeeDelegationsInput { EmployeeId = employee.Id });
        var id = created.Items[0].Id;

        //Act
        var result = await _appService.GetEmployeeDelegationForEdit(new EntityDto(id));

        //Assert
        result.EmployeeDelegation.ShouldNotBeNull();
        result.EmployeeDelegation.Comments.ShouldBe("Test");
    }

    [Fact]
    public async Task Should_Update_EmployeeDelegation()
    {
        //Arrange
        var employee = CreateTestEmployee("DL300");
        var delegateTo = CreateTestEmployee("DL301");

        await _appService.CreateOrEdit(new CreateOrEditEmployeeDelegationDto
        {
            EmployeeId = employee.Id,
            DelegateToId = delegateTo.Id,
            StartDate = new DateTime(2020, 1, 1),
            EndDate = new DateTime(2020, 6, 1)
        });

        var created = await _appService.GetAll(new GetAllEmployeeDelegationsInput { EmployeeId = employee.Id });
        var id = created.Items[0].Id;

        //Act
        await _appService.CreateOrEdit(new CreateOrEditEmployeeDelegationDto
        {
            Id = id,
            EmployeeId = employee.Id,
            DelegateToId = delegateTo.Id,
            StartDate = new DateTime(2020, 1, 1),
            EndDate = new DateTime(2020, 12, 31),
            Comments = "Updated"
        });

        //Assert
        var result = await _appService.GetEmployeeDelegationForEdit(new EntityDto(id));
        result.EmployeeDelegation.EndDate.ShouldBe(new DateTime(2020, 12, 31));
        result.EmployeeDelegation.Comments.ShouldBe("Updated");
    }

    [Fact]
    public async Task Should_Delete_EmployeeDelegation()
    {
        //Arrange
        var employee = CreateTestEmployee("DL400");
        var delegateTo = CreateTestEmployee("DL401");

        await _appService.CreateOrEdit(new CreateOrEditEmployeeDelegationDto
        {
            EmployeeId = employee.Id,
            DelegateToId = delegateTo.Id,
            StartDate = new DateTime(2020, 1, 1),
            EndDate = new DateTime(2020, 6, 1)
        });

        var created = await _appService.GetAll(new GetAllEmployeeDelegationsInput { EmployeeId = employee.Id });
        var id = created.Items[0].Id;

        //Act
        await _appService.Delete(new EntityDto(id));

        //Assert
        var result = await _appService.GetAll(new GetAllEmployeeDelegationsInput { EmployeeId = employee.Id });
        result.TotalCount.ShouldBe(0);
    }

    [Fact]
    public async Task Should_Throw_On_EndDate_Earlier_Than_StartDate()
    {
        //Arrange
        var employee = CreateTestEmployee("DL500");
        var delegateTo = CreateTestEmployee("DL501");

        //Act & Assert
        await Assert.ThrowsAsync<UserFriendlyException>(async () =>
            await _appService.CreateOrEdit(new CreateOrEditEmployeeDelegationDto
            {
                EmployeeId = employee.Id,
                DelegateToId = delegateTo.Id,
                StartDate = new DateTime(2020, 6, 1),
                EndDate = new DateTime(2020, 1, 1)
            }));
    }

    [Fact]
    public async Task Should_Throw_On_Overlapping_Delegation_Period()
    {
        //Arrange
        var employee = CreateTestEmployee("DL600");
        var delegateTo1 = CreateTestEmployee("DL601");
        var delegateTo2 = CreateTestEmployee("DL602");

        await _appService.CreateOrEdit(new CreateOrEditEmployeeDelegationDto
        {
            EmployeeId = employee.Id,
            DelegateToId = delegateTo1.Id,
            StartDate = new DateTime(2020, 1, 1),
            EndDate = new DateTime(2020, 12, 31)
        });

        //Act & Assert - overlapping period for the same employee
        await Assert.ThrowsAsync<UserFriendlyException>(async () =>
            await _appService.CreateOrEdit(new CreateOrEditEmployeeDelegationDto
            {
                EmployeeId = employee.Id,
                DelegateToId = delegateTo2.Id,
                StartDate = new DateTime(2020, 6, 1),
                EndDate = new DateTime(2021, 6, 1)
            }));
    }

    [Fact]
    public async Task Should_Create_Delegation_With_Every_Legacy_Field()
    {
        //Arrange
        var employee = CreateTestEmployee("DL100");
        var cover = CreateTestEmployee("DL101");

        //Act
        await _appService.CreateOrEdit(Input(employee.Id, cover.Id,
            new DateTime(2026, 3, 1, 14, 30, 0), new DateTime(2026, 3, 10), "Annual leave"));

        //Assert
        var row = await SingleOf(employee.Id);
        row.EmployeeCode.ShouldBe("DL100");
        row.EmployeeFullNameEn.ShouldBe("Name DL100");
        row.DelegateToCode.ShouldBe("DL101");
        row.DelegateToFullNameEn.ShouldBe("Name DL101");
        row.StartDate.ShouldBe(new DateTime(2026, 3, 1));
        row.EndDate.ShouldBe(new DateTime(2026, 3, 10));
        row.Comments.ShouldBe("Annual leave");
    }

    [Fact]
    public async Task Should_Allow_A_One_Day_Delegation()
    {
        //Arrange
        var employee = CreateTestEmployee("DL110");
        var cover = CreateTestEmployee("DL111");

        //Act
        await _appService.CreateOrEdit(Input(employee.Id, cover.Id, new DateTime(2026, 3, 1), new DateTime(2026, 3, 1)));

        //Assert
        (await SingleOf(employee.Id)).EndDate.ShouldBe(new DateTime(2026, 3, 1));
    }

    [Fact]
    public async Task Should_Get_Names_For_Edit()
    {
        //Arrange
        var employee = CreateTestEmployee("DL120");
        var cover = CreateTestEmployee("DL121");
        await _appService.CreateOrEdit(Input(employee.Id, cover.Id, new DateTime(2026, 3, 1), new DateTime(2026, 3, 5)));
        var row = await SingleOf(employee.Id);

        //Act
        var output = await _appService.GetEmployeeDelegationForEdit(new EntityDto(row.Id));

        //Assert
        output.EmployeeDelegation.DelegateToId.ShouldBe(cover.Id);
        output.EmployeeCode.ShouldBe("DL120");
        output.EmployeeFullNameEn.ShouldBe("Name DL120");
        output.DelegateToCode.ShouldBe("DL121");
        output.DelegateToFullNameEn.ShouldBe("Name DL121");
    }

    [Fact]
    public async Task Should_Fail_To_Get_A_Missing_Delegation_For_Edit()
    {
        await Should.ThrowAsync<EntityNotFoundException>(() =>
            _appService.GetEmployeeDelegationForEdit(new EntityDto(999999)));
    }

    [Fact]
    public async Task Should_Update_Without_Conflicting_With_Itself()
    {
        //Arrange
        var employee = CreateTestEmployee("DL130");
        var cover = CreateTestEmployee("DL131");
        var other = CreateTestEmployee("DL132");
        await _appService.CreateOrEdit(Input(employee.Id, cover.Id, new DateTime(2026, 3, 1), new DateTime(2026, 3, 5)));
        var input = Input(employee.Id, other.Id, new DateTime(2026, 3, 2), new DateTime(2026, 3, 8), "Changed");
        input.Id = (await SingleOf(employee.Id)).Id;

        //Act
        await _appService.CreateOrEdit(input);

        //Assert
        var row = await SingleOf(employee.Id);
        row.DelegateToId.ShouldBe(other.Id);
        row.EndDate.ShouldBe(new DateTime(2026, 3, 8));
        row.Comments.ShouldBe("Changed");
    }

    [Fact]
    public async Task Should_Reject_Blank_Employee()
    {
        var cover = CreateTestEmployee("DL141");

        (await Should.ThrowAsync<UserFriendlyException>(() => _appService.CreateOrEdit(
            Input(0, cover.Id, new DateTime(2026, 3, 1), new DateTime(2026, 3, 5)))))
            .Message.ShouldBe("Employee cannot be blank.");
    }

    [Fact]
    public async Task Should_Reject_Blank_Delegate()
    {
        var employee = CreateTestEmployee("DL142");

        (await Should.ThrowAsync<UserFriendlyException>(() => _appService.CreateOrEdit(
            Input(employee.Id, 0, new DateTime(2026, 3, 1), new DateTime(2026, 3, 5)))))
            .Message.ShouldBe("Delegate To cannot be blank.");
    }

    [Fact]
    public async Task Should_Reject_Blank_Dates()
    {
        var employee = CreateTestEmployee("DL143");
        var cover = CreateTestEmployee("DL144");

        (await Should.ThrowAsync<UserFriendlyException>(() => _appService.CreateOrEdit(
            Input(employee.Id, cover.Id, default, new DateTime(2026, 3, 5)))))
            .Message.ShouldBe("Start Date cannot be null.");
        (await Should.ThrowAsync<UserFriendlyException>(() => _appService.CreateOrEdit(
            Input(employee.Id, cover.Id, new DateTime(2026, 3, 1), default))))
            .Message.ShouldBe("End Date cannot be null.");
    }

    [Fact]
    public async Task Should_Reject_End_Before_Start()
    {
        var employee = CreateTestEmployee("DL145");
        var cover = CreateTestEmployee("DL146");

        (await Should.ThrowAsync<UserFriendlyException>(() => _appService.CreateOrEdit(
            Input(employee.Id, cover.Id, new DateTime(2026, 3, 5), new DateTime(2026, 3, 4)))))
            .Message.ShouldBe("End date cannot be earlier than start date.");
    }

    [Fact]
    public async Task Should_Reject_Delegating_To_The_Same_Employee()
    {
        var employee = CreateTestEmployee("DL147");

        (await Should.ThrowAsync<UserFriendlyException>(() => _appService.CreateOrEdit(
            Input(employee.Id, employee.Id, new DateTime(2026, 3, 1), new DateTime(2026, 3, 5)))))
            .Message.ShouldBe("An employee cannot delegate to themselves.");
    }

    [Theory]
    [InlineData(10, 12)] // shares the last day
    [InlineData(1, 5)] // shares the first day
    [InlineData(6, 8)] // inside
    [InlineData(1, 20)] // around
    public async Task Should_Reject_An_Overlap_And_Name_The_Employee(int startDay, int endDay)
    {
        //Arrange
        var employee = CreateTestEmployee("DL150");
        var cover = CreateTestEmployee("DL151");
        var other = CreateTestEmployee("DL152");
        await _appService.CreateOrEdit(Input(employee.Id, cover.Id, new DateTime(2026, 3, 5), new DateTime(2026, 3, 10)));

        //Act
        var exception = await Should.ThrowAsync<UserFriendlyException>(() => _appService.CreateOrEdit(
            Input(employee.Id, other.Id, new DateTime(2026, 3, startDay), new DateTime(2026, 3, endDay))));

        //Assert
        exception.Message.ShouldBe("Delegation conflict found with another delegation for employee: DL150 Name DL150");
    }

    [Fact]
    public async Task Should_Allow_Adjacent_Periods_And_The_Same_Period_For_Another_Employee()
    {
        //Arrange
        var employee = CreateTestEmployee("DL160");
        var cover = CreateTestEmployee("DL161");
        var other = CreateTestEmployee("DL162");
        await _appService.CreateOrEdit(Input(employee.Id, cover.Id, new DateTime(2026, 3, 5), new DateTime(2026, 3, 10)));

        //Act
        await _appService.CreateOrEdit(Input(employee.Id, cover.Id, new DateTime(2026, 3, 11), new DateTime(2026, 3, 12)));
        await _appService.CreateOrEdit(Input(other.Id, cover.Id, new DateTime(2026, 3, 5), new DateTime(2026, 3, 10)));

        //Assert
        (await _appService.GetAll(new GetAllEmployeeDelegationsInput { EmployeeId = employee.Id })).TotalCount.ShouldBe(2);
        (await _appService.GetAll(new GetAllEmployeeDelegationsInput { EmployeeId = other.Id })).TotalCount.ShouldBe(1);
    }

    [Fact]
    public async Task Should_Count_A_Delegation_Awaiting_Approval_As_An_Overlap()
    {
        //Arrange
        var employee = CreateTestEmployee("DL170");
        var cover = CreateTestEmployee("DL171");
        UsingDbContext(context => context.Set<EmployeeDelegation>().Add(new EmployeeDelegation
        {
            TenantId = AbpSession.TenantId ?? 1,
            EmployeeId = employee.Id,
            DelegateToId = cover.Id,
            StartDate = new DateTime(2026, 3, 5),
            EndDate = new DateTime(2026, 3, 10),
            WorkflowStatus = RequestStatus.Open
        }));

        //Act & Assert
        await Should.ThrowAsync<UserFriendlyException>(() => _appService.CreateOrEdit(
            Input(employee.Id, cover.Id, new DateTime(2026, 3, 8), new DateTime(2026, 3, 9))));
    }

    [Fact]
    public async Task Should_Free_The_Dates_When_A_Delegation_Is_Deleted()
    {
        //Arrange
        var employee = CreateTestEmployee("DL180");
        var cover = CreateTestEmployee("DL181");
        await _appService.CreateOrEdit(Input(employee.Id, cover.Id, new DateTime(2026, 3, 5), new DateTime(2026, 3, 10)));

        //Act
        await _appService.Delete(new EntityDto((await SingleOf(employee.Id)).Id));
        await _appService.CreateOrEdit(Input(employee.Id, cover.Id, new DateTime(2026, 3, 6), new DateTime(2026, 3, 7)));

        //Assert
        (await SingleOf(employee.Id)).StartDate.ShouldBe(new DateTime(2026, 3, 6));
    }

    [Theory]
    [InlineData("DL190")] // employee code
    [InlineData("Name DL191")] // delegate name
    [InlineData("  Haj trip ")] // comments, untrimmed
    public async Task Should_Filter_Across_Employees(string filter)
    {
        //Arrange
        var employee = CreateTestEmployee("DL190");
        var cover = CreateTestEmployee("DL191");
        var other = CreateTestEmployee("DL192");
        var otherCover = CreateTestEmployee("DL193");
        await _appService.CreateOrEdit(Input(employee.Id, cover.Id, new DateTime(2026, 3, 5), new DateTime(2026, 3, 10), "Haj trip"));
        await _appService.CreateOrEdit(Input(other.Id, otherCover.Id, new DateTime(2026, 3, 5), new DateTime(2026, 3, 10), "Training"));

        //Act
        var result = await _appService.GetAll(new GetAllEmployeeDelegationsInput { Filter = filter });

        //Assert
        result.TotalCount.ShouldBe(1);
        result.Items.Single().EmployeeId.ShouldBe(employee.Id);
    }

    [Theory]
    [InlineData("employee.code ASC")]
    [InlineData("employee.fullNameEn ASC")]
    [InlineData("delegateTo.fullNameEn ASC")]
    [InlineData("comments ASC")]
    public async Task Should_Sort_By_The_List_Columns(string sorting)
    {
        //Arrange
        var a = CreateTestEmployee("DLA1");
        var b = CreateTestEmployee("DLB1");
        var coverA = CreateTestEmployee("DLC1");
        var coverB = CreateTestEmployee("DLD1");
        await _appService.CreateOrEdit(Input(b.Id, coverB.Id, new DateTime(2026, 3, 5), new DateTime(2026, 3, 10), "Y"));
        await _appService.CreateOrEdit(Input(a.Id, coverA.Id, new DateTime(2026, 3, 5), new DateTime(2026, 3, 10), "X"));

        //Act
        var result = await _appService.GetAll(new GetAllEmployeeDelegationsInput { Sorting = sorting, Filter = "DL" });

        //Assert
        result.Items.Select(i => i.EmployeeCode).ShouldBe(new[] { "DLA1", "DLB1" });
    }

    [Fact]
    public async Task Should_Offer_Employees_For_Lookup()
    {
        //Arrange
        CreateTestEmployee("DL1000");
        CreateTestEmployee("DL999");

        //Act
        var result = await _appService.GetEmployeesForLookup(new GetEmployeeDelegationEmployeesInput { Filter = "DL" });

        //Assert
        result.Items.Select(i => i.Code).ShouldBe(new[] { "DL999", "DL1000" });
        result.Items[0].NameEn.ShouldBe("Name DL999");
    }

    [Fact]
    public void Should_Register_The_Delegation_Screen_With_A_Unique_Code_And_Permission()
    {
        //Act
        var screen = ScreenCatalog.All.Single(s => s.Route == "/app/admin/employee-delegations");

        //Assert
        ScreenCatalog.All.Count(s => s.Code == screen.Code).ShouldBe(1);
        Resolve<IPermissionManager>()
            .GetPermissionOrNull(AppPermissions.Pages_PersonnelAdministration_EmployeeDelegations)
            .ShouldNotBeNull();
    }
}
