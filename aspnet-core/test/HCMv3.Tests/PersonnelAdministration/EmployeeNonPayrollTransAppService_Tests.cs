using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Abp.Organizations;
using Abp.Runtime.Validation;
using Abp.Timing;
using Abp.UI;
using HCMv3.GeneralMasterInfo;
using HCMv3.OrganizationManagement;
using HCMv3.PayrollManagement;
using HCMv3.PersonnelAdministration;
using HCMv3.PersonnelAdministration.Dto;
using HCMv3.SystemSecurity;
using Shouldly;
using Xunit;

namespace HCMv3.Tests.PersonnelAdministration;

// ReSharper disable once InconsistentNaming
public class EmployeeNonPayrollTransAppService_Tests : AppTestBase
{
    private readonly IEmployeeNonPayrollTransAppService _appService;

    public EmployeeNonPayrollTransAppService_Tests()
    {
        LoginAsDefaultTenantAdmin();
        _appService = Resolve<IEmployeeNonPayrollTransAppService>();
    }

    private Employee CreateTestEmployee(string code, string fullNameEn = "F L")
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
                FullNameEn = fullNameEn,
                FullNameAr = "ف ل",
                BirthDate = new DateTime(1990, 1, 1),
                JoiningDate = new DateTime(2020, 1, 1),
                ProbationEndDate = new DateTime(2020, 4, 1),
                NationalityId = nationality.Id
            }).Entity;
        });
        return employee;
    }

    private WageType CreateTestWageType(string code)
    {
        WageType wageType = null;
        UsingDbContext(context =>
        {
            wageType = context.Set<WageType>().Add(new WageType
            {
                TenantId = AbpSession.TenantId ?? 1,
                Code = code,
                NameEn = code,
                NameAr = code,
                PayrollOrder = 1,
                // A wage type a non-payroll transaction may use (legacy NonPayrollWageType).
                Status = true,
                BillingType = BillingType.Earning,
                IncludeInCalculatedPay = true
            }).Entity;
        });
        return wageType;
    }

    private Currency CreateTestCurrency(string code)
    {
        Currency currency = null;
        UsingDbContext(context =>
        {
            currency = context.Set<Currency>().Add(new Currency
            {
                TenantId = AbpSession.TenantId ?? 1,
                Code = code,
                NameEn = code,
                NameAr = code,
                DecimalCount = 3
            }).Entity;
        });
        return currency;
    }

    /// <summary>Gives the admin's role Row Level Security data with Show Unlocked ticked (or not).</summary>
    private void GiveAdminRoleShowUnlocked(bool showUnlocked)
    {
        var tenantId = AbpSession.TenantId ?? 1;
        var userId = AbpSession.UserId.Value;

        UsingDbContext(context =>
        {
            var roleId = context.UserRoles.First(r => r.UserId == userId).RoleId;
            var orgLevel = context.OrganizationUnitTypes.Add(new OrganizationUnitType
            {
                TenantId = tenantId,
                Code = Guid.NewGuid().ToString("N").Substring(0, 8),
                NameEn = "Level",
                NameAr = "Level"
            }).Entity;
            var orgUnit = context.OrganizationUnits.Add(new OrganizationUnit(tenantId, "Unit")
            {
                Code = Guid.NewGuid().ToString("N").Substring(0, 5)
            }).Entity;
            context.SaveChanges();

            context.Set<SysUserOrgUnitData>().Add(new SysUserOrgUnitData
            {
                TenantId = tenantId,
                RoleId = roleId,
                OrgLevelId = orgLevel.Id,
                OrganizationUnitId = orgUnit.Id,
                ShowUnlocked = showUnlocked
            });
        });
    }

    private async Task<int> CreateTransactionAsync(string employeeCode, string wageTypeCode, bool isLocked = false)
    {
        var employee = CreateTestEmployee(employeeCode);
        var wageType = CreateTestWageType(wageTypeCode);
        var currency = CreateTestCurrency("C" + wageTypeCode);

        await _appService.CreateOrEdit(new CreateOrEditEmployeeNonPayrollTransDto
        {
            EmployeeId = employee.Id,
            WageTypeId = wageType.Id,
            CurrencyId = currency.Id,
            Amount = 150,
            PaymentDate = new DateTime(2024, 3, 15, 10, 30, 0),
            IsLocked = isLocked
        });

        return UsingDbContext(context => context.Set<EmployeeNonPayrollTrans>().Single(t => t.EmployeeId == employee.Id).Id);
    }

    private EmployeeNonPayrollTrans GetTransaction(int id) =>
        UsingDbContext(context => context.Set<EmployeeNonPayrollTrans>().Single(t => t.Id == id));

    [Fact]
    public async Task Should_Create_EmployeeNonPayrollTrans()
    {
        //Arrange
        var employee = CreateTestEmployee("ENPT100");
        var wageType = CreateTestWageType("WT400");
        var currency = CreateTestCurrency("CWT400");

        //Act
        await _appService.CreateOrEdit(new CreateOrEditEmployeeNonPayrollTransDto
        {
            EmployeeId = employee.Id,
            WageTypeId = wageType.Id,
            CurrencyId = currency.Id,
            Amount = 150,
            PaymentDate = new DateTime(2024, 3, 15)
        });

        //Assert
        var result = await _appService.GetAll(new GetAllEmployeeNonPayrollTransInput { EmployeeId = employee.Id });
        result.TotalCount.ShouldBe(1);
    }

    [Fact]
    public async Task Should_Store_Payment_Date_Without_Time()
    {
        var id = await CreateTransactionAsync("ENPT101", "WT401");

        GetTransaction(id).PaymentDate.ShouldBe(new DateTime(2024, 3, 15));
    }

    [Fact]
    public async Task Should_Refuse_A_Transaction_Without_Currency()
    {
        var employee = CreateTestEmployee("ENPT102");
        var wageType = CreateTestWageType("WT402");

        await Should.ThrowAsync<AbpValidationException>(() => _appService.CreateOrEdit(new CreateOrEditEmployeeNonPayrollTransDto
        {
            EmployeeId = employee.Id,
            WageTypeId = wageType.Id,
            Amount = 10,
            PaymentDate = new DateTime(2024, 3, 15)
        }));
    }

    [Fact]
    public async Task Should_Create_Unlocked_Even_When_Asked_Locked()
    {
        var id = await CreateTransactionAsync("ENPT103", "WT403", isLocked: true);

        GetTransaction(id).IsLocked.ShouldBeFalse();
    }

    [Fact]
    public async Task Should_Not_Change_Is_Locked_On_Edit()
    {
        var id = await CreateTransactionAsync("ENPT104", "WT404");
        UsingDbContext(context => context.Set<EmployeeNonPayrollTrans>().Single(t => t.Id == id).IsLocked = true);

        var edit = (await _appService.GetEmployeeNonPayrollTransForEdit(new Abp.Application.Services.Dto.EntityDto(id))).EmployeeNonPayrollTrans;
        edit.IsLocked = false;
        edit.Amount = 275.5;
        await _appService.CreateOrEdit(edit);

        var saved = GetTransaction(id);
        saved.Amount.ShouldBe(275.5);
        saved.IsLocked.ShouldBeTrue();
    }

    [Fact]
    public async Task Should_Return_Employee_On_Get_For_Edit()
    {
        var id = await CreateTransactionAsync("ENPT105", "WT405");

        var result = await _appService.GetEmployeeNonPayrollTransForEdit(new Abp.Application.Services.Dto.EntityDto(id));

        result.EmployeeCode.ShouldBe("ENPT105");
        result.EmployeeFullNameEn.ShouldBe("F L");
        result.EmployeeNonPayrollTrans.Amount.ShouldBe(150);
    }

    [Fact]
    public async Task Should_Filter_List_By_Employee_Code()
    {
        await CreateTransactionAsync("ENPT106", "WT406");
        await CreateTransactionAsync("ENPT107", "WT407");

        var result = await _appService.GetAll(new GetAllEmployeeNonPayrollTransInput { Filter = "ENPT107", MaxResultCount = 10 });

        result.TotalCount.ShouldBe(1);
        result.Items[0].EmployeeCode.ShouldBe("ENPT107");
        result.Items[0].WageTypeNameEn.ShouldBe("WT407");
    }

    [Fact]
    public async Task Should_Default_To_Kwd_And_Today()
    {
        var kwd = CreateTestCurrency("KWD");

        var defaults = await _appService.GetDefaults();

        defaults.CurrencyId.ShouldBe(kwd.Id);
        defaults.PaymentDate.ShouldBe(Clock.Now.Date);
    }

    [Fact]
    public async Task Should_Not_Offer_Lock_Without_Show_Unlocked()
    {
        GiveAdminRoleShowUnlocked(false);

        (await _appService.GetDefaults()).CanLockUnlock.ShouldBeFalse();
    }

    [Fact]
    public async Task Should_Offer_Lock_With_Show_Unlocked()
    {
        GiveAdminRoleShowUnlocked(true);

        (await _appService.GetDefaults()).CanLockUnlock.ShouldBeTrue();
    }

    [Fact]
    public async Task Should_Refuse_Lock_Without_Show_Unlocked()
    {
        var id = await CreateTransactionAsync("ENPT108", "WT408");

        await Should.ThrowAsync<UserFriendlyException>(() =>
            _appService.SetLocked(new SetEmployeeNonPayrollTransLockedInput { Ids = new List<int> { id }, IsLocked = true }));

        GetTransaction(id).IsLocked.ShouldBeFalse();
    }

    [Fact]
    public async Task Should_Refuse_Lock_With_No_Transaction_Selected()
    {
        GiveAdminRoleShowUnlocked(true);

        await Should.ThrowAsync<UserFriendlyException>(() =>
            _appService.SetLocked(new SetEmployeeNonPayrollTransLockedInput { Ids = new List<int>(), IsLocked = true }));
    }

    [Fact]
    public async Task Should_Lock_And_Unlock_Selected_Transactions()
    {
        GiveAdminRoleShowUnlocked(true);
        var first = await CreateTransactionAsync("ENPT109", "WT409");
        var second = await CreateTransactionAsync("ENPT110", "WT410");
        var untouched = await CreateTransactionAsync("ENPT111", "WT411");

        await _appService.SetLocked(new SetEmployeeNonPayrollTransLockedInput { Ids = new List<int> { first, second }, IsLocked = true });

        GetTransaction(first).IsLocked.ShouldBeTrue();
        GetTransaction(second).IsLocked.ShouldBeTrue();
        GetTransaction(untouched).IsLocked.ShouldBeFalse();

        await _appService.SetLocked(new SetEmployeeNonPayrollTransLockedInput { Ids = new List<int> { second }, IsLocked = false });

        GetTransaction(first).IsLocked.ShouldBeTrue();
        GetTransaction(second).IsLocked.ShouldBeFalse();
    }

    [Fact]
    public async Task Should_Filter_Employees_For_Lookup()
    {
        CreateTestEmployee("ENPT112", "Zayed Lookup");
        CreateTestEmployee("ENPT113", "Other Person");

        var result = await _appService.GetEmployeesForLookup(new GetEmployeeNonPayrollTransEmployeesInput { Filter = "Zayed" });

        result.Items.Select(e => e.Code).ShouldBe(new[] { "ENPT112" });
    }
}
