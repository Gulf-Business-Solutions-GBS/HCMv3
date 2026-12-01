using System;
using System.Threading.Tasks;
using Abp.UI;
using HCMv3.GeneralMasterInfo;
using HCMv3.PersonnelAdministration;
using HCMv3.PersonnelAdministration.Dto;
using Shouldly;
using Xunit;

namespace HCMv3.Tests.PersonnelAdministration;

// ReSharper disable once InconsistentNaming
public class EmployeeRemunerationsAppService_Tests : AppTestBase
{
    private readonly IEmployeeRemunerationsAppService _appService;

    public EmployeeRemunerationsAppService_Tests()
    {
        LoginAsDefaultTenantAdmin();
        _appService = Resolve<IEmployeeRemunerationsAppService>();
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

    [Fact]
    public async Task Should_Create_EmployeeRemuneration()
    {
        //Arrange
        var employee = CreateTestEmployee("ER100");

        //Act
        await _appService.CreateOrEdit(new CreateOrEditEmployeeRemunerationDto
        {
            EmployeeId = employee.Id,
            PaymentDate = new DateTime(2024, 3, 15),
            PaymentNumber = 3,
            PaymentUnit = PaymentUnit.Days
        });

        //Assert
        var result = await _appService.GetAll(new GetAllEmployeeRemunerationsInput { EmployeeId = employee.Id });
        result.TotalCount.ShouldBe(1);
    }

    [Fact]
    public async Task Should_Throw_When_PaymentNumber_Is_Zero()
    {
        //Arrange
        var employee = CreateTestEmployee("ER200");

        //Act & Assert
        await Assert.ThrowsAsync<UserFriendlyException>(async () =>
            await _appService.CreateOrEdit(new CreateOrEditEmployeeRemunerationDto
            {
                EmployeeId = employee.Id,
                PaymentDate = new DateTime(2024, 3, 15),
                PaymentNumber = 0
            }));
    }

    [Fact]
    public async Task Should_Show_LHRMS_Message_When_PaymentNumber_Is_Zero()
    {
        //Arrange
        var employee = CreateTestEmployee("ER300");

        //Act
        var ex = await Assert.ThrowsAsync<UserFriendlyException>(async () =>
            await _appService.CreateOrEdit(new CreateOrEditEmployeeRemunerationDto
            {
                EmployeeId = employee.Id,
                PaymentDate = new DateTime(2024, 3, 15),
                PaymentNumber = 0,
                PaymentUnit = PaymentUnit.Hours
            }));

        //Assert
        ex.Message.ShouldBe("Payment Number cannot be blank or zero.");
    }

    [Fact]
    public async Task Should_Return_Employee_Code_And_Name_Sorted_By_Employee_Code()
    {
        //Arrange
        var employee = CreateTestEmployee("ER400");
        await _appService.CreateOrEdit(new CreateOrEditEmployeeRemunerationDto
        {
            EmployeeId = employee.Id,
            PaymentDate = new DateTime(2024, 3, 15),
            PaymentNumber = 6,
            PaymentUnit = PaymentUnit.Hours,
            Comments = "Half day"
        });

        //Act
        var result = await _appService.GetAll(new GetAllEmployeeRemunerationsInput
        {
            EmployeeId = employee.Id,
            Sorting = "employee.code ASC"
        });

        //Assert
        var row = result.Items.ShouldHaveSingleItem();
        row.EmployeeCode.ShouldBe("ER400");
        row.EmployeeFullNameEn.ShouldBe(employee.FullNameEn);
        row.PaymentUnit.ShouldBe(PaymentUnit.Hours);
        row.PaymentNumber.ShouldBe(6);
        row.Comments.ShouldBe("Half day");
    }

    [Fact]
    public async Task Should_Keep_Hidden_WageType_When_Edited()
    {
        //Arrange
        var employee = CreateTestEmployee("ER500");
        var wageTypeId = UsingDbContext(context =>
        {
            var wageType = context.WageTypes.Add(new HCMv3.PayrollManagement.WageType
            {
                TenantId = AbpSession.TenantId ?? 1,
                Code = "1012",
                NameEn = "Incentive",
                NameAr = "Incentive"
            }).Entity;
            context.SaveChanges();
            return wageType.Id;
        });
        await _appService.CreateOrEdit(new CreateOrEditEmployeeRemunerationDto
        {
            EmployeeId = employee.Id,
            WageTypeId = wageTypeId,
            PaymentDate = new DateTime(2024, 3, 15),
            PaymentNumber = 2,
            PaymentUnit = PaymentUnit.Days
        });
        var id = (await _appService.GetAll(new GetAllEmployeeRemunerationsInput { EmployeeId = employee.Id })).Items[0].Id;

        //Act -- the screen round-trips the loaded DTO, so the hidden WageTypeId comes back unchanged.
        var edit = (await _appService.GetEmployeeRemunerationForEdit(new Abp.Application.Services.Dto.EntityDto(id))).EmployeeRemuneration;
        edit.PaymentNumber = 4;
        await _appService.CreateOrEdit(edit);

        //Assert
        var saved = (await _appService.GetEmployeeRemunerationForEdit(new Abp.Application.Services.Dto.EntityDto(id))).EmployeeRemuneration;
        saved.WageTypeId.ShouldBe(wageTypeId);
        saved.PaymentNumber.ShouldBe(4);
    }

    [Fact]
    public async Task Should_Delete_EmployeeRemuneration()
    {
        //Arrange
        var employee = CreateTestEmployee("ER600");
        await _appService.CreateOrEdit(new CreateOrEditEmployeeRemunerationDto
        {
            EmployeeId = employee.Id,
            PaymentDate = new DateTime(2024, 3, 15),
            PaymentNumber = 1,
            PaymentUnit = PaymentUnit.Days
        });
        var id = (await _appService.GetAll(new GetAllEmployeeRemunerationsInput { EmployeeId = employee.Id })).Items[0].Id;

        //Act
        await _appService.Delete(new Abp.Application.Services.Dto.EntityDto(id));

        //Assert
        (await _appService.GetAll(new GetAllEmployeeRemunerationsInput { EmployeeId = employee.Id })).TotalCount.ShouldBe(0);
    }

    [Fact]
    public async Task Should_List_All_Employees_And_Filter_By_Code_Or_Comments()
    {
        //Arrange
        var first = CreateTestEmployee("ER700");
        var second = CreateTestEmployee("ER701");
        foreach (var employee in new[] { first, second })
        {
            await _appService.CreateOrEdit(new CreateOrEditEmployeeRemunerationDto
            {
                EmployeeId = employee.Id,
                PaymentDate = new DateTime(2024, 3, 15),
                PaymentNumber = 1,
                PaymentUnit = PaymentUnit.Days,
                Comments = "note-" + employee.Code
            });
        }

        //Act
        var all = await _appService.GetAll(new GetAllEmployeeRemunerationsInput { Filter = "ER70" });
        var byCode = await _appService.GetAll(new GetAllEmployeeRemunerationsInput { Filter = "ER700" });
        var byComment = await _appService.GetAll(new GetAllEmployeeRemunerationsInput { Filter = "note-ER701" });

        //Assert
        all.TotalCount.ShouldBe(2);
        byCode.Items.ShouldHaveSingleItem().EmployeeId.ShouldBe(first.Id);
        byComment.Items.ShouldHaveSingleItem().EmployeeId.ShouldBe(second.Id);
    }

    [Fact]
    public async Task Should_Filter_Employees_For_Lookup()
    {
        //Arrange
        var employee = CreateTestEmployee("ER800");
        CreateTestEmployee("ER801");

        //Act
        var result = await _appService.GetEmployeesForLookup(new GetEmployeeRemunerationEmployeesInput { Filter = " ER800 " });

        //Assert
        var item = result.Items.ShouldHaveSingleItem();
        item.Id.ShouldBe(employee.Id);
        item.Code.ShouldBe("ER800");
    }

    [Fact]
    public async Task Should_Return_The_Employee_For_Edit()
    {
        //Arrange
        var employee = CreateTestEmployee("ER900");
        await _appService.CreateOrEdit(new CreateOrEditEmployeeRemunerationDto
        {
            EmployeeId = employee.Id,
            PaymentDate = new DateTime(2024, 3, 15),
            PaymentNumber = 1,
            PaymentUnit = PaymentUnit.Days
        });
        var id = (await _appService.GetAll(new GetAllEmployeeRemunerationsInput { EmployeeId = employee.Id })).Items[0].Id;

        //Act
        var output = await _appService.GetEmployeeRemunerationForEdit(new Abp.Application.Services.Dto.EntityDto(id));

        //Assert
        output.EmployeeCode.ShouldBe("ER900");
        output.EmployeeFullNameEn.ShouldBe(employee.FullNameEn);
    }

    [Fact]
    public async Task Should_Throw_When_Employee_Is_Not_Chosen()
    {
        //Act
        var ex = await Assert.ThrowsAsync<UserFriendlyException>(async () =>
            await _appService.CreateOrEdit(new CreateOrEditEmployeeRemunerationDto
            {
                PaymentDate = new DateTime(2024, 3, 15),
                PaymentNumber = 1,
                PaymentUnit = PaymentUnit.Days
            }));

        //Assert
        ex.Message.ShouldBe("Employee cannot be blank.");
    }

    [Fact]
    public void Should_Register_The_Remuneration_Screen_With_A_Unique_Code_And_Permission()
    {
        //Act
        var screen = System.Linq.Enumerable.Single(HCMv3.Navigation.ScreenCatalog.All,
            s => s.Route == "/app/admin/employee-remunerations");

        //Assert
        System.Linq.Enumerable.Count(HCMv3.Navigation.ScreenCatalog.All, s => s.Code == screen.Code).ShouldBe(1);
        Resolve<Abp.Authorization.IPermissionManager>()
            .GetPermissionOrNull(HCMv3.Authorization.AppPermissions.Pages_PersonnelAdministration_EmployeeRemunerations)
            .ShouldNotBeNull();
    }
}
