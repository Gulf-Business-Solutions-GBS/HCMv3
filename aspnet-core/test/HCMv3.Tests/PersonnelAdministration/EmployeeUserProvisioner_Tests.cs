using System;
using System.Linq;
using System.Threading.Tasks;
using Abp.UI;
using HCMv3.Authorization.Roles;
using HCMv3.Authorization.Users;
using HCMv3.GeneralMasterInfo;
using HCMv3.PersonnelAdministration;
using HCMv3.PersonnelAdministration.Dto;
using HCMv3.PersonnelAdministration.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using Xunit;

namespace HCMv3.Tests.PersonnelAdministration;

/// <summary>
/// Legacy <c>Employee.AddSystemUser</c>: a new employee gets a Login ID and a user. Driven through the employee
/// screen's service, which is where HR meets it.
/// </summary>
// ReSharper disable once InconsistentNaming
public class EmployeeUserProvisioner_Tests : AppTestBase
{
    private readonly IEmployeesAppService _employeesAppService;

    public EmployeeUserProvisioner_Tests()
    {
        LoginAsDefaultTenantAdmin();
        _employeesAppService = Resolve<IEmployeesAppService>();
    }

    private int CreateNationality()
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

        return nationality.Id;
    }

    private CreateOrEditEmployeeDto NewEmployee(string code, long civilId = 123456789012)
    {
        return new CreateOrEditEmployeeDto
        {
            Code = code,
            FirstNameEn = "John",
            LastNameEn = "Doe",
            FirstNameAr = "جون",
            LastNameAr = "دو",
            BirthDate = new DateTime(1990, 1, 1),
            JoiningDate = new DateTime(2020, 1, 1),
            ProbationDays = 90,
            NationalityId = CreateNationality(),
            CivilID = civilId
        };
    }

    private long CreateUser(string userName, string email = null)
    {
        User user = null;
        UsingDbContext(context =>
        {
            user = context.Users.Add(new User
            {
                TenantId = AbpSession.TenantId ?? 1,
                UserName = userName,
                EmailAddress = email ?? userName + "@test.local",
                Name = "Test",
                Surname = "User",
                IsActive = true,
                IsEmailConfirmed = true,
                Password = "hashed"
            }).Entity;

            user.SetNormalizedNames();
            context.SaveChanges();
        });

        return user.Id;
    }

    private Employee StoredEmployee(string code)
    {
        return UsingDbContext(context => context.Set<Employee>().Single(e => e.Code == code));
    }

    private User StoredUser(string userName)
    {
        return UsingDbContext(context => context.Users.SingleOrDefault(u => u.UserName == userName));
    }

    [Fact]
    public async Task Should_Use_The_Code_As_Login_ID_When_Left_Blank()
    {
        await _employeesAppService.CreateOrEdit(NewEmployee("E700"));

        StoredEmployee("E700").LoginID.ShouldBe("E700");
    }

    [Fact]
    public async Task Should_Create_A_User_Named_By_The_Login_ID_And_Link_It()
    {
        await _employeesAppService.CreateOrEdit(NewEmployee("E701"));

        var user = StoredUser("E701");
        user.ShouldNotBeNull();
        user.Name.ShouldBe("John");
        user.Surname.ShouldBe("Doe");
        user.IsActive.ShouldBeTrue();
        user.IsEmailConfirmed.ShouldBeTrue();
        StoredEmployee("E701").UserId.ShouldBe(user.Id);
    }

    [Fact]
    public async Task Should_Use_The_Entered_Login_ID_As_The_User_Name()
    {
        var input = NewEmployee("E702");
        input.LoginID = "john.doe";

        await _employeesAppService.CreateOrEdit(input);

        StoredEmployee("E702").LoginID.ShouldBe("john.doe");
        StoredUser("john.doe").ShouldNotBeNull();
        StoredUser("E702").ShouldBeNull();
    }

    [Fact]
    public async Task Should_Set_The_Legacy_Initial_Password_And_Force_A_Change_At_First_Logon()
    {
        await _employeesAppService.CreateOrEdit(NewEmployee("E703"));

        var user = StoredUser("E703");
        user.ShouldChangePasswordOnNextLogin.ShouldBeTrue();
        Resolve<IPasswordHasher<User>>()
            .VerifyHashedPassword(user, user.Password, "E703123")
            .ShouldNotBe(PasswordVerificationResult.Failed);
    }

    [Fact]
    public async Task Should_Give_The_New_User_Only_The_Default_Users_Role()
    {
        await _employeesAppService.CreateOrEdit(NewEmployee("E704"));

        var user = StoredUser("E704");
        var roleNames = UsingDbContext(context =>
            (from userRole in context.UserRoles
             join role in context.Roles on userRole.RoleId equals role.Id
             where userRole.UserId == user.Id
             select role.Name).ToList());

        roleNames.ShouldBe(new[] { StaticRoleNames.Tenants.DefaultUsers });
    }

    [Fact]
    public async Task Should_Use_The_Employees_Email_When_No_User_Has_It()
    {
        var input = NewEmployee("E705");
        input.Email = "john.doe@company.test";

        await _employeesAppService.CreateOrEdit(input);

        StoredUser("E705").EmailAddress.ShouldBe("john.doe@company.test");
    }

    [Fact]
    public async Task Should_Use_A_Placeholder_Email_When_The_Employee_Has_None()
    {
        await _employeesAppService.CreateOrEdit(NewEmployee("E706"));

        StoredUser("E706").EmailAddress.ShouldBe("E706@" + EmployeeUserProvisioner.PlaceholderEmailDomain);
    }

    [Fact]
    public async Task Should_Use_A_Placeholder_Email_When_Another_User_Has_The_Employees_Email()
    {
        CreateUser("somebody", "shared@company.test");

        var input = NewEmployee("E707");
        input.Email = "shared@company.test";

        await _employeesAppService.CreateOrEdit(input);

        StoredUser("E707").EmailAddress.ShouldBe("E707@" + EmployeeUserProvisioner.PlaceholderEmailDomain);
    }

    [Fact]
    public async Task Should_Link_An_Existing_User_With_That_Name_Instead_Of_Creating_One()
    {
        var existingUserId = CreateUser("e708");
        var usersBefore = UsingDbContext(context => context.Users.Count());

        await _employeesAppService.CreateOrEdit(NewEmployee("E708"));

        StoredEmployee("E708").UserId.ShouldBe(existingUserId);
        UsingDbContext(context => context.Users.Count()).ShouldBe(usersBefore);
    }

    [Fact]
    public async Task Should_Not_Link_A_User_That_Already_Belongs_To_Another_Employee()
    {
        var takenUserId = CreateUser("taken.login");
        var nationalityId = CreateNationality();
        UsingDbContext(context =>
        {
            context.Set<Employee>().Add(new Employee
            {
                TenantId = AbpSession.TenantId ?? 1,
                Code = "E709",
                FirstNameEn = "F",
                LastNameEn = "L",
                FirstNameAr = "ف",
                LastNameAr = "ل",
                BirthDate = new DateTime(1990, 1, 1),
                JoiningDate = new DateTime(2020, 1, 1),
                ProbationEndDate = new DateTime(2020, 4, 1),
                NationalityId = nationalityId,
                UserId = takenUserId
            });
        });
        var usersBefore = UsingDbContext(context => context.Users.Count());

        var input = NewEmployee("E710");
        input.LoginID = "taken.login";
        await _employeesAppService.CreateOrEdit(input);

        StoredEmployee("E710").UserId.ShouldBeNull();
        UsingDbContext(context => context.Users.Count()).ShouldBe(usersBefore);
    }

    [Fact]
    public async Task Should_Not_Create_A_User_When_An_Existing_Employee_Is_Edited()
    {
        var nationalityId = CreateNationality();
        Employee existing = null;
        UsingDbContext(context =>
        {
            existing = context.Set<Employee>().Add(new Employee
            {
                TenantId = AbpSession.TenantId ?? 1,
                Code = "E711",
                FirstNameEn = "F",
                LastNameEn = "L",
                FirstNameAr = "ف",
                LastNameAr = "ل",
                BirthDate = new DateTime(1990, 1, 1),
                JoiningDate = new DateTime(2020, 1, 1),
                ProbationEndDate = new DateTime(2020, 4, 1),
                NationalityId = nationalityId,
                CivilID = 523456789012
            }).Entity;
        });

        var edit = (await _employeesAppService.GetEmployeeForEdit(new Abp.Application.Services.Dto.EntityDto(existing.Id))).Employee;
        edit.FirstNameEn = "Changed";
        await _employeesAppService.CreateOrEdit(edit);

        StoredEmployee("E711").UserId.ShouldBeNull();
        StoredUser("E711").ShouldBeNull();
    }

    [Fact]
    public async Task Should_Refuse_The_Employee_When_The_Default_Users_Role_Is_Missing()
    {
        UsingDbContext(context =>
        {
            var role = context.Roles.Single(r =>
                r.TenantId == AbpSession.TenantId && r.Name == StaticRoleNames.Tenants.DefaultUsers);
            role.IsDeleted = true;
        });

        var exception = await Assert.ThrowsAsync<UserFriendlyException>(async () =>
            await _employeesAppService.CreateOrEdit(NewEmployee("E712")));

        exception.Message.ShouldContain(StaticRoleNames.Tenants.DefaultUsers);
        UsingDbContext(context => context.Set<Employee>().Any(e => e.Code == "E712")).ShouldBeFalse();
    }

    [Fact]
    public void Should_Keep_An_Entered_Login_ID()
    {
        var employee = new Employee { Code = "E713", LoginID = "kept.login" };

        Resolve<IEmployeeUserProvisioner>().AssignLoginIdIfEmpty(employee);

        employee.LoginID.ShouldBe("kept.login");
    }

    [Fact]
    public async Task Should_Do_Nothing_For_An_Employee_That_Already_Has_A_User()
    {
        var usersBefore = UsingDbContext(context => context.Users.Count());
        var employee = new Employee { TenantId = 1, Code = "E714", LoginID = "E714", UserId = 42 };

        await Resolve<IEmployeeUserProvisioner>().EnsureUserAsync(employee);

        employee.UserId.ShouldBe(42);
        UsingDbContext(context => context.Users.Count()).ShouldBe(usersBefore);
    }
}
