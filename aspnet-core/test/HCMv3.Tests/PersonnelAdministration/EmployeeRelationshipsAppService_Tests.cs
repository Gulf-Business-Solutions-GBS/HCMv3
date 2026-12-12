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
public class EmployeeRelationshipsAppService_Tests : AppTestBase
{
    private readonly IEmployeeRelationshipsAppService _appService;

    public EmployeeRelationshipsAppService_Tests()
    {
        LoginAsDefaultTenantAdmin();
        _appService = Resolve<IEmployeeRelationshipsAppService>();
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

    private RelationshipType CreateTestRelationshipType(string code)
    {
        RelationshipType relationshipType = null;
        UsingDbContext(context =>
        {
            relationshipType = context.Set<RelationshipType>().Add(new RelationshipType
            {
                TenantId = AbpSession.TenantId ?? 1,
                Code = code,
                NameEn = code,
                NameAr = code
            }).Entity;
        });
        return relationshipType;
    }

    [Fact]
    public async Task Should_Create_EmployeeRelationship()
    {
        //Arrange
        var employee = CreateTestEmployee("R100");
        var relatedEmployee = CreateTestEmployee("R101");
        var relationshipType = CreateTestRelationshipType("RT100");

        //Act
        await _appService.CreateOrEdit(new CreateOrEditEmployeeRelationshipDto
        {
            EmployeeId = employee.Id,
            RelationshipTypeId = relationshipType.Id,
            RelatedEmployeeId = relatedEmployee.Id,
            StartDate = new DateTime(2020, 1, 1),
            EndDate = new DateTime(2020, 6, 1)
        });

        //Assert
        var result = await _appService.GetAll(new GetAllEmployeeRelationshipsInput { EmployeeId = employee.Id });
        result.TotalCount.ShouldBe(1);
        result.Items[0].RelatedEmployeeId.ShouldBe(relatedEmployee.Id);
    }

    [Fact]
    public async Task Should_Get_EmployeeRelationship_For_Edit()
    {
        //Arrange
        var employee = CreateTestEmployee("R200");
        var relatedEmployee = CreateTestEmployee("R201");
        var relationshipType = CreateTestRelationshipType("RT200");

        await _appService.CreateOrEdit(new CreateOrEditEmployeeRelationshipDto
        {
            EmployeeId = employee.Id,
            RelationshipTypeId = relationshipType.Id,
            RelatedEmployeeId = relatedEmployee.Id,
            StartDate = new DateTime(2020, 1, 1),
            EndDate = new DateTime(2020, 6, 1)
        });

        var created = await _appService.GetAll(new GetAllEmployeeRelationshipsInput { EmployeeId = employee.Id });
        var id = created.Items[0].Id;

        //Act
        var result = await _appService.GetEmployeeRelationshipForEdit(new EntityDto(id));

        //Assert
        result.EmployeeRelationship.ShouldNotBeNull();
        result.EmployeeRelationship.RelationshipTypeId.ShouldBe(relationshipType.Id);
    }

    [Fact]
    public async Task Should_Update_EmployeeRelationship()
    {
        //Arrange
        var employee = CreateTestEmployee("R300");
        var relatedEmployee = CreateTestEmployee("R301");
        var relationshipType = CreateTestRelationshipType("RT300");

        await _appService.CreateOrEdit(new CreateOrEditEmployeeRelationshipDto
        {
            EmployeeId = employee.Id,
            RelationshipTypeId = relationshipType.Id,
            RelatedEmployeeId = relatedEmployee.Id,
            StartDate = new DateTime(2020, 1, 1),
            EndDate = new DateTime(2020, 6, 1)
        });

        var created = await _appService.GetAll(new GetAllEmployeeRelationshipsInput { EmployeeId = employee.Id });
        var id = created.Items[0].Id;

        //Act
        await _appService.CreateOrEdit(new CreateOrEditEmployeeRelationshipDto
        {
            Id = id,
            EmployeeId = employee.Id,
            RelationshipTypeId = relationshipType.Id,
            RelatedEmployeeId = relatedEmployee.Id,
            StartDate = new DateTime(2020, 1, 1),
            EndDate = new DateTime(2020, 12, 31)
        });

        //Assert
        var result = await _appService.GetEmployeeRelationshipForEdit(new EntityDto(id));
        result.EmployeeRelationship.EndDate.ShouldBe(new DateTime(2020, 12, 31));
    }

    [Fact]
    public async Task Should_Delete_EmployeeRelationship()
    {
        //Arrange
        var employee = CreateTestEmployee("R400");
        var relatedEmployee = CreateTestEmployee("R401");
        var relationshipType = CreateTestRelationshipType("RT400");

        await _appService.CreateOrEdit(new CreateOrEditEmployeeRelationshipDto
        {
            EmployeeId = employee.Id,
            RelationshipTypeId = relationshipType.Id,
            RelatedEmployeeId = relatedEmployee.Id,
            StartDate = new DateTime(2020, 1, 1),
            EndDate = new DateTime(2020, 6, 1)
        });

        var created = await _appService.GetAll(new GetAllEmployeeRelationshipsInput { EmployeeId = employee.Id });
        var id = created.Items[0].Id;

        //Act
        await _appService.Delete(new EntityDto(id));

        //Assert
        var result = await _appService.GetAll(new GetAllEmployeeRelationshipsInput { EmployeeId = employee.Id });
        result.TotalCount.ShouldBe(0);
    }

    [Fact]
    public async Task Should_Throw_On_EndDate_Earlier_Than_StartDate()
    {
        //Arrange
        var employee = CreateTestEmployee("R500");
        var relatedEmployee = CreateTestEmployee("R501");
        var relationshipType = CreateTestRelationshipType("RT500");

        //Act & Assert
        await Assert.ThrowsAsync<UserFriendlyException>(async () =>
            await _appService.CreateOrEdit(new CreateOrEditEmployeeRelationshipDto
            {
                EmployeeId = employee.Id,
                RelationshipTypeId = relationshipType.Id,
                RelatedEmployeeId = relatedEmployee.Id,
                StartDate = new DateTime(2020, 6, 1),
                EndDate = new DateTime(2020, 1, 1)
            }));
    }

    [Fact]
    public async Task Should_Throw_On_Overlapping_Relationship_For_Same_Employee_And_Type()
    {
        //Arrange
        var employee = CreateTestEmployee("R600");
        var relatedEmployee1 = CreateTestEmployee("R601");
        var relatedEmployee2 = CreateTestEmployee("R602");
        var relationshipType = CreateTestRelationshipType("RT600");

        await _appService.CreateOrEdit(new CreateOrEditEmployeeRelationshipDto
        {
            EmployeeId = employee.Id,
            RelationshipTypeId = relationshipType.Id,
            RelatedEmployeeId = relatedEmployee1.Id,
            StartDate = new DateTime(2020, 1, 1),
            EndDate = new DateTime(2020, 12, 31)
        });

        //Act & Assert - overlapping period for same employee + relationship type
        await Assert.ThrowsAsync<UserFriendlyException>(async () =>
            await _appService.CreateOrEdit(new CreateOrEditEmployeeRelationshipDto
            {
                EmployeeId = employee.Id,
                RelationshipTypeId = relationshipType.Id,
                RelatedEmployeeId = relatedEmployee2.Id,
                StartDate = new DateTime(2020, 6, 1),
                EndDate = new DateTime(2021, 6, 1)
            }));
    }

    private static CreateOrEditEmployeeRelationshipDto Input(
        int employeeId, int relationshipTypeId, int relatedEmployeeId, DateTime start, DateTime end)
    {
        return new CreateOrEditEmployeeRelationshipDto
        {
            EmployeeId = employeeId,
            RelationshipTypeId = relationshipTypeId,
            RelatedEmployeeId = relatedEmployeeId,
            StartDate = start,
            EndDate = end
        };
    }

    private async Task<EmployeeRelationshipDto> SingleOf(int employeeId)
    {
        var result = await _appService.GetAll(new GetAllEmployeeRelationshipsInput { EmployeeId = employeeId });
        return result.Items.Single();
    }

    [Fact]
    public async Task Should_Return_Every_Legacy_Field_In_List_And_For_Edit()
    {
        //Arrange
        var employee = CreateTestEmployee("RL100");
        var related = CreateTestEmployee("RL101");
        var type = CreateTestRelationshipType("RLT100");

        //Act
        await _appService.CreateOrEdit(Input(employee.Id, type.Id, related.Id,
            new DateTime(2026, 3, 1, 14, 30, 0), new DateTime(2026, 3, 10)));
        var row = await SingleOf(employee.Id);
        var output = await _appService.GetEmployeeRelationshipForEdit(new EntityDto(row.Id));

        //Assert
        row.EmployeeCode.ShouldBe("RL100");
        row.EmployeeFullNameEn.ShouldBe("Name RL100");
        row.RelationshipTypeName.ShouldBe("RLT100");
        row.RelatedEmployeeCode.ShouldBe("RL101");
        row.RelatedEmployeeFullNameEn.ShouldBe("Name RL101");
        row.StartDate.ShouldBe(new DateTime(2026, 3, 1));
        row.EndDate.ShouldBe(new DateTime(2026, 3, 10));
        output.EmployeeCode.ShouldBe("RL100");
        output.EmployeeFullNameEn.ShouldBe("Name RL100");
        output.RelationshipTypeName.ShouldBe("RLT100");
        output.RelatedEmployeeCode.ShouldBe("RL101");
        output.RelatedEmployeeFullNameEn.ShouldBe("Name RL101");
    }

    [Fact]
    public async Task Should_Fail_To_Get_A_Missing_Record_For_Edit()
    {
        await Should.ThrowAsync<EntityNotFoundException>(() =>
            _appService.GetEmployeeRelationshipForEdit(new EntityDto(999999)));
    }

    [Theory]
    [InlineData("employee", "Employee cannot be blank.")]
    [InlineData("type", "Relationship Type cannot be blank.")]
    [InlineData("related", "Related Employee cannot be blank.")]
    [InlineData("start", "Start Date cannot be null.")]
    [InlineData("end", "End Date cannot be null.")]
    public async Task Should_Reject_A_Blank_Field(string blank, string message)
    {
        //Arrange
        var employee = CreateTestEmployee("RL110");
        var related = CreateTestEmployee("RL111");
        var type = CreateTestRelationshipType("RLT110");
        var input = Input(
            blank == "employee" ? 0 : employee.Id,
            blank == "type" ? 0 : type.Id,
            blank == "related" ? 0 : related.Id,
            blank == "start" ? default : new DateTime(2026, 3, 1),
            blank == "end" ? default : new DateTime(2026, 3, 5));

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
        var employee = CreateTestEmployee("RL120");
        var related = CreateTestEmployee("RL121");
        var other = CreateTestEmployee("RL122");
        var type = CreateTestRelationshipType("RLT120");
        await _appService.CreateOrEdit(Input(employee.Id, type.Id, related.Id, new DateTime(2026, 3, 5), new DateTime(2026, 3, 10)));

        //Act
        var exception = await Should.ThrowAsync<UserFriendlyException>(() => _appService.CreateOrEdit(
            Input(employee.Id, type.Id, other.Id, new DateTime(2026, 3, startDay), new DateTime(2026, 3, endDay))));

        //Assert
        exception.Message.ShouldBe("Record already exists. Please check StartDate or EndDate should not overlap. " +
            "Employee: RL120 Name RL120, Relationship Type: RLT120, Related Employee: RL121 Name RL121, " +
            "Start Date: 05/03/2026, End Date: 10/03/2026");
    }

    [Fact]
    public async Task Should_Allow_Adjacent_Periods_Another_Type_And_Another_Employee()
    {
        //Arrange
        var employee = CreateTestEmployee("RL130");
        var related = CreateTestEmployee("RL131");
        var type = CreateTestRelationshipType("RLT130");
        var otherType = CreateTestRelationshipType("RLT131");
        var start = new DateTime(2026, 3, 5);
        var end = new DateTime(2026, 3, 10);
        await _appService.CreateOrEdit(Input(employee.Id, type.Id, related.Id, start, end));

        //Act
        await _appService.CreateOrEdit(Input(employee.Id, type.Id, related.Id, end.AddDays(1), end.AddDays(1)));
        await _appService.CreateOrEdit(Input(employee.Id, otherType.Id, related.Id, start, end));
        await _appService.CreateOrEdit(Input(related.Id, type.Id, employee.Id, start, end));

        //Assert
        (await _appService.GetAll(new GetAllEmployeeRelationshipsInput { EmployeeId = employee.Id })).TotalCount.ShouldBe(3);
        (await _appService.GetAll(new GetAllEmployeeRelationshipsInput { EmployeeId = related.Id })).TotalCount.ShouldBe(1);
    }

    [Theory]
    [InlineData("RL140")] // employee code
    [InlineData("Name RL141")] // related employee name
    [InlineData("  RLT140 ")] // relationship type, untrimmed
    public async Task Should_Filter_Across_Employees(string filter)
    {
        //Arrange
        var employee = CreateTestEmployee("RL140");
        var related = CreateTestEmployee("RL141");
        var other = CreateTestEmployee("RL142");
        var otherRelated = CreateTestEmployee("RL143");
        var type = CreateTestRelationshipType("RLT140");
        var otherType = CreateTestRelationshipType("RLT141");
        await _appService.CreateOrEdit(Input(employee.Id, type.Id, related.Id, new DateTime(2026, 3, 5), new DateTime(2026, 3, 10)));
        await _appService.CreateOrEdit(Input(other.Id, otherType.Id, otherRelated.Id, new DateTime(2026, 3, 5), new DateTime(2026, 3, 10)));

        //Act
        var result = await _appService.GetAll(new GetAllEmployeeRelationshipsInput { Filter = filter });

        //Assert
        result.Items.Single().EmployeeId.ShouldBe(employee.Id);
    }

    [Theory]
    [InlineData("employee.code ASC")]
    [InlineData("employee.fullNameEn ASC")]
    [InlineData("relationshipType.nameEn ASC")]
    [InlineData("relatedEmployee.fullNameEn ASC")]
    public async Task Should_Sort_By_The_List_Columns(string sorting)
    {
        //Arrange
        var a = CreateTestEmployee("RLA1");
        var b = CreateTestEmployee("RLB1");
        var relatedA = CreateTestEmployee("RLC1");
        var relatedB = CreateTestEmployee("RLD1");
        var typeA = CreateTestRelationshipType("RLTA");
        var typeB = CreateTestRelationshipType("RLTB");
        await _appService.CreateOrEdit(Input(b.Id, typeB.Id, relatedB.Id, new DateTime(2026, 3, 5), new DateTime(2026, 3, 10)));
        await _appService.CreateOrEdit(Input(a.Id, typeA.Id, relatedA.Id, new DateTime(2026, 3, 5), new DateTime(2026, 3, 10)));

        //Act
        var result = await _appService.GetAll(new GetAllEmployeeRelationshipsInput { Sorting = sorting, Filter = "RL" });

        //Assert
        result.Items.Select(i => i.EmployeeCode).ShouldBe(new[] { "RLA1", "RLB1" });
    }

    [Fact]
    public async Task Should_Offer_Employees_For_Lookup()
    {
        //Arrange
        CreateTestEmployee("RL1000");
        CreateTestEmployee("RL999");

        //Act
        var result = await _appService.GetEmployeesForLookup(new GetEmployeeRelationshipEmployeesInput { Filter = "RL" });

        //Assert
        result.Items.Select(i => i.Code).ShouldBe(new[] { "RL999", "RL1000" });
        result.Items[0].NameEn.ShouldBe("Name RL999");
    }

    [Fact]
    public async Task Should_Offer_Relationship_Types_For_Lookup()
    {
        //Arrange
        var type = CreateTestRelationshipType("RLT150");

        //Act
        var result = await _appService.GetRelationshipTypesForLookup();

        //Assert
        result.Items.Single(i => i.Id == type.Id).NameEn.ShouldBe("RLT150");
    }

    [Fact]
    public void Should_Register_The_Relationship_Screen_With_A_Unique_Code_And_Permission()
    {
        //Act
        var screen = ScreenCatalog.All.Single(s => s.Route == "/app/admin/employee-relationships");

        //Assert
        ScreenCatalog.All.Count(s => s.Code == screen.Code).ShouldBe(1);
        Resolve<IPermissionManager>()
            .GetPermissionOrNull(AppPermissions.Pages_PersonnelAdministration_EmployeeRelationships)
            .ShouldNotBeNull();
    }
}
