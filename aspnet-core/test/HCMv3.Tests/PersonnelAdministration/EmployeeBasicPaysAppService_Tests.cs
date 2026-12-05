using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Abp.Application.Services.Dto;
using Abp.Authorization;
using Abp.Domain.Entities;
using Abp.MultiTenancy;
using Abp.UI;
using HCMv3.Authorization;
using HCMv3.Authorization.Users;
using HCMv3.GeneralMasterInfo;
using HCMv3.PayrollManagement;
using HCMv3.PersonnelAdministration;
using HCMv3.PersonnelAdministration.Dto;
using Shouldly;
using Xunit;

namespace HCMv3.Tests.PersonnelAdministration;

// ReSharper disable once InconsistentNaming
public class EmployeeBasicPaysAppService_Tests : AppTestBase
{
    private readonly IEmployeeBasicPaysAppService _appService;

    public EmployeeBasicPaysAppService_Tests()
    {
        LoginAsDefaultTenantAdmin();
        _appService = Resolve<IEmployeeBasicPaysAppService>();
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

    [Fact]
    public async Task Should_Create_BasicPay()
    {
        //Arrange
        var employee = CreateTestEmployee("BP100");

        //Act
        await _appService.CreateOrEdit(new CreateOrEditEmployeeBasicPayDto
        {
            EmployeeId = employee.Id,
            StartDate = new DateTime(2024, 1, 1),
            PayType = PayType.Regular,
            PayInterval = PayInterval.Monthly
        });

        //Assert
        var result = await _appService.GetAll(new GetAllEmployeeBasicPaysInput { EmployeeId = employee.Id });
        result.TotalCount.ShouldBe(1);
        result.Items[0].EndDate.Year.ShouldBe(9999);
    }

    [Fact]
    public async Task Should_Throw_On_Duplicate_StartDate()
    {
        //Arrange
        var employee = CreateTestEmployee("BP200");

        await _appService.CreateOrEdit(new CreateOrEditEmployeeBasicPayDto
        {
            EmployeeId = employee.Id,
            StartDate = new DateTime(2024, 1, 1)
        });

        //Act & Assert
        await Assert.ThrowsAsync<UserFriendlyException>(async () =>
            await _appService.CreateOrEdit(new CreateOrEditEmployeeBasicPayDto
            {
                EmployeeId = employee.Id,
                StartDate = new DateTime(2024, 1, 1)
            }));
    }

    [Fact]
    public async Task Should_Delete_BasicPay()
    {
        //Arrange
        var employee = CreateTestEmployee("BP300");
        await _appService.CreateOrEdit(new CreateOrEditEmployeeBasicPayDto
        {
            EmployeeId = employee.Id,
            StartDate = new DateTime(2024, 1, 1)
        });

        var created = await _appService.GetAll(new GetAllEmployeeBasicPaysInput { EmployeeId = employee.Id });
        var id = created.Items[0].Id;

        //Act
        await _appService.Delete(new EntityDto(id));

        //Assert
        var result = await _appService.GetAll(new GetAllEmployeeBasicPaysInput { EmployeeId = employee.Id });
        result.TotalCount.ShouldBe(0);
    }

    [Fact]
    public async Task Should_Return_Id_Of_Created_BasicPay()
    {
        //Arrange
        var employee = CreateTestEmployee("BP400");

        //Act
        var id = await CreateAsync(employee.Id, new DateTime(2024, 1, 1));

        //Assert
        var edit = await _appService.GetEmployeeBasicPayForEdit(new EntityDto(id));
        edit.EmployeeBasicPay.EmployeeId.ShouldBe(employee.Id);
        edit.EmployeeBasicPay.StartDate.ShouldBe(new DateTime(2024, 1, 1));
    }

    [Fact]
    public async Task Should_End_Previous_BasicPay_The_Day_Before_A_Later_One()
    {
        //Arrange
        var employee = CreateTestEmployee("BP500");
        await CreateAsync(employee.Id, new DateTime(2024, 1, 1));

        //Act
        await CreateAsync(employee.Id, new DateTime(2024, 7, 1));

        //Assert
        var records = await GetPeriodsAsync(employee.Id);
        records[0].EndDate.ShouldBe(new DateTime(2024, 6, 30));
        records[1].EndDate.ShouldBe(new DateTime(9999, 12, 31));
    }

    [Fact]
    public async Task Should_End_Inserted_Earlier_BasicPay_The_Day_Before_The_Next_One()
    {
        //Arrange
        var employee = CreateTestEmployee("BP600");
        await CreateAsync(employee.Id, new DateTime(2024, 7, 1));

        //Act
        await CreateAsync(employee.Id, new DateTime(2024, 1, 1));

        //Assert
        var records = await GetPeriodsAsync(employee.Id);
        records[0].EndDate.ShouldBe(new DateTime(2024, 6, 30));
        records[1].EndDate.ShouldBe(new DateTime(9999, 12, 31));
    }

    [Fact]
    public async Task Should_Recalculate_End_Dates_When_Effective_Date_Is_Edited()
    {
        //Arrange
        var employee = CreateTestEmployee("BP700");
        await CreateAsync(employee.Id, new DateTime(2024, 1, 1));
        var laterId = await CreateAsync(employee.Id, new DateTime(2024, 7, 1));

        //Act
        var edit = (await _appService.GetEmployeeBasicPayForEdit(new EntityDto(laterId))).EmployeeBasicPay;
        edit.StartDate = new DateTime(2024, 4, 1);
        await _appService.CreateOrEdit(edit);

        //Assert
        var records = await GetPeriodsAsync(employee.Id);
        records[0].EndDate.ShouldBe(new DateTime(2024, 3, 31));
        records[1].StartDate.ShouldBe(new DateTime(2024, 4, 1));
        records[1].EndDate.ShouldBe(new DateTime(9999, 12, 31));
    }

    [Fact]
    public async Task Should_Reopen_Previous_BasicPay_When_Latest_Is_Deleted()
    {
        //Arrange
        var employee = CreateTestEmployee("BP800");
        await CreateAsync(employee.Id, new DateTime(2024, 1, 1));
        var laterId = await CreateAsync(employee.Id, new DateTime(2024, 7, 1));

        //Act
        await _appService.Delete(new EntityDto(laterId));

        //Assert
        var records = await GetPeriodsAsync(employee.Id);
        records.Count.ShouldBe(1);
        records[0].EndDate.ShouldBe(new DateTime(9999, 12, 31));
    }

    // ------------------------------------------------------------------ header and lines saved together

    [Fact]
    public async Task Should_Create_BasicPay_With_Its_Lines_In_One_Save()
    {
        var employee = CreateTestEmployee("BPL100");
        var basic = CreateWageType("BPL100A");
        var housing = CreateWageType("BPL100B");
        var currency = CreateCurrency("BPL100C");

        var id = await SaveAsync(employee.Id, null, Line(basic, currency, 400), Line(housing, currency, 150.25));

        var lines = await GetLinesAsync(id);
        lines.Select(l => l.WageTypeId).ShouldBe(new[] { basic, housing }, ignoreOrder: true);
        lines.Single(l => l.WageTypeId == basic).WageTypeName.ShouldBe("BPL100A");
        (await GetPeriodsAsync(employee.Id)).Single().Amount.ShouldBe(550.25);
    }

    [Fact]
    public async Task Should_Add_Change_And_Remove_Lines_In_One_Save()
    {
        var employee = CreateTestEmployee("BPL200");
        var basic = CreateWageType("BPL200A");
        var housing = CreateWageType("BPL200B");
        var transport = CreateWageType("BPL200C");
        var currency = CreateCurrency("BPL200D");
        var id = await SaveAsync(employee.Id, null, Line(basic, currency, 400), Line(housing, currency, 100));
        var kept = (await GetLinesAsync(id)).Single(l => l.WageTypeId == basic);

        kept.Amount = 450;
        await SaveAsync(employee.Id, id, kept, Line(transport, currency, 50));

        var lines = await GetLinesAsync(id);
        lines.Count.ShouldBe(2);
        lines.Single(l => l.Id == kept.Id).Amount.ShouldBe(450);
        lines.ShouldContain(l => l.WageTypeId == transport);
        lines.ShouldNotContain(l => l.WageTypeId == housing);
        (await GetPeriodsAsync(employee.Id)).Single().Amount.ShouldBe(500);
    }

    [Fact]
    public async Task Should_Leave_Lines_Alone_When_None_Are_Sent()
    {
        var employee = CreateTestEmployee("BPL300");
        var id = await SaveAsync(employee.Id, null, Line(CreateWageType("BPL300A"), CreateCurrency("BPL300B"), 400));

        await SaveAsync(employee.Id, id, (EmployeeBasicPayLineDto[])null);

        (await GetLinesAsync(id)).Single().Amount.ShouldBe(400);
        (await GetPeriodsAsync(employee.Id)).Single().Amount.ShouldBe(400);
    }

    [Fact]
    public async Task Should_Keep_Hidden_Dependant_Values_When_A_Line_Is_Changed()
    {
        var employee = CreateTestEmployee("BPL350");
        var id = await SaveAsync(employee.Id, null, Line(CreateWageType("BPL350A"), CreateCurrency("BPL350B"), 400));
        var line = (await GetLinesAsync(id)).Single();
        UsingDbContext(context => context.Set<EmployeeBasicPayDetail>().Single(d => d.Id == line.Id).DependantNumber = 25);

        line.Amount = 500;
        await SaveAsync(employee.Id, id, line);

        UsingDbContext(context =>
            context.Set<EmployeeBasicPayDetail>().Single(d => d.Id == line.Id).DependantNumber.ShouldBe(25));
    }

    [Fact]
    public async Task Should_Reject_Two_Lines_With_The_Same_WageType()
    {
        var employee = CreateTestEmployee("BPL400");
        var basic = CreateWageType("BPL400A");
        var currency = CreateCurrency("BPL400B");

        await Should.ThrowAsync<UserFriendlyException>(() =>
            SaveAsync(employee.Id, null, Line(basic, currency, 400), Line(basic, currency, 100)));

        (await GetPeriodsAsync(employee.Id)).ShouldBeEmpty();
    }

    [Fact]
    public async Task Should_Reject_A_New_BasicPay_Saved_With_No_Lines()
    {
        var employee = CreateTestEmployee("BPL410");

        await Should.ThrowAsync<UserFriendlyException>(() =>
            SaveAsync(employee.Id, null, Array.Empty<EmployeeBasicPayLineDto>()));

        (await GetPeriodsAsync(employee.Id)).ShouldBeEmpty();
    }

    [Fact]
    public async Task Should_Reject_Removing_Every_Line_Of_A_BasicPay()
    {
        var employee = CreateTestEmployee("BPL420");
        var id = await SaveAsync(employee.Id, null, Line(CreateWageType("BPL420A"), CreateCurrency("BPL420B"), 400));

        await Should.ThrowAsync<UserFriendlyException>(() =>
            SaveAsync(employee.Id, id, Array.Empty<EmployeeBasicPayLineDto>()));

        (await GetLinesAsync(id)).Single().Amount.ShouldBe(400);
    }

    [Fact]
    public async Task Should_Allow_Two_Lines_To_Swap_WageTypes()
    {
        var employee = CreateTestEmployee("BPL500");
        var basic = CreateWageType("BPL500A");
        var housing = CreateWageType("BPL500B");
        var currency = CreateCurrency("BPL500C");
        var id = await SaveAsync(employee.Id, null, Line(basic, currency, 400), Line(housing, currency, 100));
        var lines = await GetLinesAsync(id);
        var first = lines.Single(l => l.WageTypeId == basic);
        var second = lines.Single(l => l.WageTypeId == housing);

        first.WageTypeId = housing;
        second.WageTypeId = basic;
        await SaveAsync(employee.Id, id, first, second);

        var saved = await GetLinesAsync(id);
        saved.Single(l => l.Id == first.Id).WageTypeId.ShouldBe(housing);
        saved.Single(l => l.Id == second.Id).WageTypeId.ShouldBe(basic);
    }

    [Fact]
    public async Task Should_Reject_A_New_Line_Without_An_Amount()
    {
        var employee = CreateTestEmployee("BPL600");
        var line = Line(CreateWageType("BPL600A"), CreateCurrency("BPL600B"), 0);

        await Should.ThrowAsync<UserFriendlyException>(() => SaveAsync(employee.Id, null, line));
    }

    [Fact]
    public async Task Should_Not_Change_A_Line_Of_Another_BasicPay()
    {
        var employee = CreateTestEmployee("BPL700");
        var other = CreateTestEmployee("BPL701");
        var basic = CreateWageType("BPL700A");
        var currency = CreateCurrency("BPL700B");
        var id = await SaveAsync(employee.Id, null, Line(basic, currency, 400));
        var foreignLine = (await GetLinesAsync(await SaveAsync(other.Id, null, Line(basic, currency, 900)))).Single();

        foreignLine.Amount = 1;
        await Should.ThrowAsync<EntityNotFoundException>(() => SaveAsync(employee.Id, id, foreignLine));
    }

    [Fact]
    public async Task Should_Hide_And_Protect_Lines_Without_The_Detail_Permissions()
    {
        var employee = CreateTestEmployee("BPL800");
        var id = await SaveAsync(employee.Id, null, Line(CreateWageType("BPL800A"), CreateCurrency("BPL800B"), 400));
        var line = (await GetLinesAsync(id)).Single();
        await LoginAsUserWithAsync(
            AppPermissions.Pages_PersonnelAdministration_EmployeeBasicPays,
            AppPermissions.Pages_PersonnelAdministration_EmployeeBasicPays_Edit);

        (await GetLinesAsync(id)).ShouldBeNull();
        line.Amount = 900;
        await Should.ThrowAsync<AbpAuthorizationException>(() => SaveAsync(employee.Id, id, line));
        // Wiping every line is refused for everyone before any permission is looked at (see
        // Should_Reject_Removing_Every_Line_Of_A_BasicPay), so the line survives here too.
        await Should.ThrowAsync<UserFriendlyException>(() => SaveAsync(employee.Id, id));
        LoginAsDefaultTenantAdmin();
        (await GetLinesAsync(id)).Single().Amount.ShouldBe(400);
    }

    [Fact]
    public async Task Should_Still_Edit_The_Header_Of_An_Older_BasicPay_That_Has_No_Lines()
    {
        var employee = CreateTestEmployee("BPL430");
        var id = await CreateAsync(employee.Id, new DateTime(2024, 1, 1));

        var edit = (await _appService.GetEmployeeBasicPayForEdit(new EntityDto(id))).EmployeeBasicPay;
        edit.Details.ShouldBeEmpty();
        edit.StartDate = new DateTime(2024, 2, 1);
        await _appService.CreateOrEdit(edit);

        (await GetPeriodsAsync(employee.Id)).Single().StartDate.ShouldBe(new DateTime(2024, 2, 1));
    }

    private async Task LoginAsUserWithAsync(params string[] permissions)
    {
        var userName = "bp" + Guid.NewGuid().ToString("N").Substring(0, 8);
        var user = new User
        {
            TenantId = AbpSession.TenantId,
            UserName = userName,
            Name = "Limited",
            Surname = "User",
            EmailAddress = userName + "@example.com",
            IsEmailConfirmed = true,
            Password = "AM4OLBpptxBYmM79lGOX9egzZk3vIQU3d/gFCJzaBjAPXzYIK3tQ2N7X4fcrHtElTw=="
        };
        user.SetNormalizedNames();
        UsingDbContext(context => context.Users.Add(user));

        await WithUnitOfWorkAsync(async () =>
        {
            var userManager = Resolve<UserManager>();
            var saved = await userManager.GetUserByIdAsync(user.Id);
            foreach (var permission in permissions)
            {
                await userManager.GrantPermissionAsync(saved, Resolve<IPermissionManager>().GetPermission(permission));
            }
        });

        LoginAsTenant(AbpTenantBase.DefaultTenantName, userName);
    }

    private int CreateWageType(string code)
    {
        WageType wageType = null;
        UsingDbContext(context => wageType = context.Set<WageType>().Add(new WageType
        {
            TenantId = AbpSession.TenantId ?? 1, Code = code, NameEn = code, NameAr = code
        }).Entity);
        return wageType.Id;
    }

    private int CreateCurrency(string code)
    {
        Currency currency = null;
        UsingDbContext(context => currency = context.Set<Currency>().Add(new Currency
        {
            TenantId = AbpSession.TenantId ?? 1, Code = code, NameEn = code, NameAr = code
        }).Entity);
        return currency.Id;
    }

    private static EmployeeBasicPayLineDto Line(int wageTypeId, int currencyId, double amount) =>
        new() { WageTypeId = wageTypeId, CurrencyId = currencyId, Amount = amount };

    private Task<int> SaveAsync(int employeeId, int? id, params EmployeeBasicPayLineDto[] lines) =>
        _appService.CreateOrEdit(new CreateOrEditEmployeeBasicPayDto
        {
            Id = id,
            EmployeeId = employeeId,
            StartDate = new DateTime(2024, 1, 1),
            PayType = PayType.Regular,
            PayInterval = PayInterval.Monthly,
            Details = lines?.ToList()
        });

    private async Task<List<EmployeeBasicPayLineDto>> GetLinesAsync(int id) =>
        (await _appService.GetEmployeeBasicPayForEdit(new EntityDto(id))).EmployeeBasicPay.Details;

    private Task<int> CreateAsync(int employeeId, DateTime effectiveDate)
    {
        return _appService.CreateOrEdit(new CreateOrEditEmployeeBasicPayDto
        {
            EmployeeId = employeeId,
            StartDate = effectiveDate,
            PayType = PayType.Regular,
            PayInterval = PayInterval.Monthly
        });
    }

    private async Task<System.Collections.Generic.List<EmployeeBasicPayDto>> GetPeriodsAsync(int employeeId)
    {
        var result = await _appService.GetAll(new GetAllEmployeeBasicPaysInput
        {
            EmployeeId = employeeId,
            Sorting = "StartDate",
            MaxResultCount = 100
        });
        return result.Items.ToList();
    }
}
