using System;
using System.Linq;
using System.Threading.Tasks;
using Abp.Application.Services.Dto;
using Abp.UI;
using HCMv3.GeneralMasterInfo;
using HCMv3.PayrollManagement;
using HCMv3.PersonnelAdministration;
using HCMv3.PersonnelAdministration.Dto;
using Shouldly;
using Xunit;

namespace HCMv3.Tests.PersonnelAdministration;

// ReSharper disable once InconsistentNaming
public class EmployeeBasicPayDetailsAppService_Tests : AppTestBase
{
    private readonly IEmployeeBasicPayDetailsAppService _appService;
    private readonly IEmployeeBasicPaysAppService _basicPaysAppService;

    public EmployeeBasicPayDetailsAppService_Tests()
    {
        LoginAsDefaultTenantAdmin();
        _appService = Resolve<IEmployeeBasicPayDetailsAppService>();
        _basicPaysAppService = Resolve<IEmployeeBasicPaysAppService>();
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
                NameAr = code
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
                NameAr = code
            }).Entity;
        });
        return currency;
    }

    private async Task<int> CreateTestBasicPayAsync(int employeeId, DateTime startDate)
    {
        await _basicPaysAppService.CreateOrEdit(new CreateOrEditEmployeeBasicPayDto
        {
            EmployeeId = employeeId,
            StartDate = startDate
        });

        var result = await _basicPaysAppService.GetAll(new GetAllEmployeeBasicPaysInput { EmployeeId = employeeId });
        return result.Items[0].Id;
    }

    [Fact]
    public async Task Should_Create_BasicPayDetail()
    {
        //Arrange
        var employee = CreateTestEmployee("BPD100");
        var wageType = CreateTestWageType("WT100");
        var currency = CreateTestCurrency("CUR100");
        var basicPayId = await CreateTestBasicPayAsync(employee.Id, new DateTime(2024, 1, 1));

        //Act
        await _appService.CreateOrEdit(new CreateOrEditEmployeeBasicPayDetailDto
        {
            EmployeeBasicPayId = basicPayId,
            WageTypeId = wageType.Id,
            CurrencyId = currency.Id,
            Amount = 1000
        });

        //Assert
        var result = await _appService.GetAll(new GetAllEmployeeBasicPayDetailsInput { EmployeeBasicPayId = basicPayId });
        result.TotalCount.ShouldBe(1);
        result.Items[0].Amount.ShouldBe(1000);
    }

    [Fact]
    public async Task Should_Throw_On_Duplicate_WageType()
    {
        //Arrange
        var employee = CreateTestEmployee("BPD200");
        var wageType = CreateTestWageType("WT200");
        var currency = CreateTestCurrency("CUR200");
        var basicPayId = await CreateTestBasicPayAsync(employee.Id, new DateTime(2024, 1, 1));

        await _appService.CreateOrEdit(new CreateOrEditEmployeeBasicPayDetailDto
        {
            EmployeeBasicPayId = basicPayId,
            WageTypeId = wageType.Id,
            CurrencyId = currency.Id,
            Amount = 1000
        });

        //Act & Assert
        await Assert.ThrowsAsync<UserFriendlyException>(async () =>
            await _appService.CreateOrEdit(new CreateOrEditEmployeeBasicPayDetailDto
            {
                EmployeeBasicPayId = basicPayId,
                WageTypeId = wageType.Id,
                CurrencyId = currency.Id,
                Amount = 500
            }));
    }

    [Fact]
    public async Task Should_Keep_The_Basic_Pay_Amount_At_The_Total_Of_Its_Lines()
    {
        //Arrange
        var employee = CreateTestEmployee("BPD300");
        var basic = CreateTestWageType("WT300");
        var housing = CreateTestWageType("WT301");
        var currency = CreateTestCurrency("CUR300");
        var basicPayId = await CreateTestBasicPayAsync(employee.Id, new DateTime(2024, 1, 1));

        //Act & Assert: two lines add up
        await _appService.CreateOrEdit(new CreateOrEditEmployeeBasicPayDetailDto
        {
            EmployeeBasicPayId = basicPayId, WageTypeId = basic.Id, CurrencyId = currency.Id, Amount = 400
        });
        await _appService.CreateOrEdit(new CreateOrEditEmployeeBasicPayDetailDto
        {
            EmployeeBasicPayId = basicPayId, WageTypeId = housing.Id, CurrencyId = currency.Id, Amount = 150.25
        });
        (await HeaderAmountAsync(employee.Id)).ShouldBe(550.25);

        //Act & Assert: an edited line changes the total
        var lines = await _appService.GetAll(new GetAllEmployeeBasicPayDetailsInput { EmployeeBasicPayId = basicPayId });
        var housingLine = lines.Items.Single(l => l.WageTypeId == housing.Id);
        await _appService.CreateOrEdit(new CreateOrEditEmployeeBasicPayDetailDto
        {
            Id = housingLine.Id, EmployeeBasicPayId = basicPayId, WageTypeId = housing.Id, CurrencyId = currency.Id, Amount = 100
        });
        (await HeaderAmountAsync(employee.Id)).ShouldBe(500);

        //Act & Assert: a deleted line leaves the total
        await _appService.Delete(new EntityDto(housingLine.Id));
        (await HeaderAmountAsync(employee.Id)).ShouldBe(400);
    }

    [Fact]
    public async Task Should_Not_Delete_The_Last_Line_Of_A_BasicPay()
    {
        //Arrange
        var employee = CreateTestEmployee("BPD310");
        var basic = CreateTestWageType("WT310");
        var currency = CreateTestCurrency("CUR310");
        var basicPayId = await CreateTestBasicPayAsync(employee.Id, new DateTime(2024, 1, 1));
        await _appService.CreateOrEdit(new CreateOrEditEmployeeBasicPayDetailDto
        {
            EmployeeBasicPayId = basicPayId, WageTypeId = basic.Id, CurrencyId = currency.Id, Amount = 400
        });
        var onlyLine = (await _appService.GetAll(new GetAllEmployeeBasicPayDetailsInput { EmployeeBasicPayId = basicPayId }))
            .Items.Single();

        //Act & Assert
        await Should.ThrowAsync<UserFriendlyException>(() => _appService.Delete(new EntityDto(onlyLine.Id)));
        (await _appService.GetAll(new GetAllEmployeeBasicPayDetailsInput { EmployeeBasicPayId = basicPayId }))
            .TotalCount.ShouldBe(1);
    }

    [Fact]
    public async Task Should_Filter_Lines_By_Wage_Type()
    {
        //Arrange
        var employee = CreateTestEmployee("BPD400");
        var housing = CreateTestWageType("HOUSING400");
        var transport = CreateTestWageType("TRANSPORT400");
        var currency = CreateTestCurrency("CUR400");
        var basicPayId = await CreateTestBasicPayAsync(employee.Id, new DateTime(2024, 1, 1));
        foreach (var wageType in new[] { housing, transport })
        {
            await _appService.CreateOrEdit(new CreateOrEditEmployeeBasicPayDetailDto
            {
                EmployeeBasicPayId = basicPayId, WageTypeId = wageType.Id, CurrencyId = currency.Id, Amount = 10
            });
        }

        //Act
        var result = await _appService.GetAll(new GetAllEmployeeBasicPayDetailsInput { EmployeeBasicPayId = basicPayId, Filter = "TRANS" });

        //Assert
        result.TotalCount.ShouldBe(1);
        result.Items[0].WageTypeId.ShouldBe(transport.Id);
    }

    private async Task<double> HeaderAmountAsync(int employeeId)
    {
        var result = await _basicPaysAppService.GetAll(new GetAllEmployeeBasicPaysInput { EmployeeId = employeeId });
        return result.Items.Single().Amount;
    }

    private WageType CreateLookupWageType(string code, Action<WageType> configure)
    {
        WageType wageType = null;
        UsingDbContext(context =>
        {
            var entity = new WageType
            {
                TenantId = AbpSession.TenantId ?? 1,
                Code = code,
                NameEn = code,
                NameAr = code,
                Status = true,
                IncludeInBasicPay = true,
                BillingType = BillingType.Earning
            };
            configure(entity);
            wageType = context.Set<WageType>().Add(entity).Entity;
        });
        return wageType;
    }

    [Fact]
    public async Task Should_List_Active_Earning_BasicPay_WageTypes_Only()
    {
        //Arrange
        var eligible = CreateLookupWageType("LKP-OK", _ => { });
        var inactive = CreateLookupWageType("LKP-OFF", w => w.Status = false);
        var notBasicPay = CreateLookupWageType("LKP-NBP", w => w.IncludeInBasicPay = false);
        var arrear = CreateLookupWageType("LKP-ARR", w => w.IncludeInArrearPay = true);
        var calculated = CreateLookupWageType("LKP-CALC", w => w.IncludeInCalculatedPay = true);
        var deduction = CreateLookupWageType("LKP-DED", w => w.BillingType = BillingType.Deduction);

        //Act
        var result = await _appService.GetSelectableWageTypes(new GetSelectableBasicPayWageTypesInput());

        //Assert
        var ids = result.Select(w => w.Id).ToList();
        ids.ShouldContain(eligible.Id);
        ids.ShouldNotContain(inactive.Id);
        ids.ShouldNotContain(notBasicPay.Id);
        ids.ShouldNotContain(arrear.Id);
        ids.ShouldNotContain(calculated.Id);
        ids.ShouldNotContain(deduction.Id);
        result.Single(w => w.Id == eligible.Id).NameEn.ShouldBe("LKP-OK");
    }

    [Fact]
    public async Task Should_Keep_Current_WageType_In_Lookup_When_It_No_Longer_Qualifies()
    {
        //Arrange
        var inactive = CreateLookupWageType("LKP-CUR", w => w.Status = false);

        //Act
        var result = await _appService.GetSelectableWageTypes(new GetSelectableBasicPayWageTypesInput
        {
            CurrentWageTypeId = inactive.Id
        });

        //Assert
        result.Select(w => w.Id).ShouldContain(inactive.Id);
    }

    private int CreateSubGroupFor(int employeeId, DateTime startDate, string code)
    {
        var subGroupId = 0;
        UsingDbContext(context =>
        {
            var group = context.Set<EmployeeGroup>().Add(new EmployeeGroup
            {
                TenantId = AbpSession.TenantId ?? 1, Code = code + "G", NameEn = code + "G", NameAr = code + "G"
            }).Entity;
            context.SaveChanges();

            var subGroup = context.Set<EmployeeSubGroup>().Add(new EmployeeSubGroup
            {
                TenantId = AbpSession.TenantId ?? 1, EmployeeGroupId = group.Id, Code = code, NameEn = code, NameAr = code
            }).Entity;
            context.SaveChanges();

            context.Set<EmployeeOrgAssignment>().Add(new EmployeeOrgAssignment
            {
                TenantId = AbpSession.TenantId ?? 1,
                EmployeeId = employeeId,
                StartDate = startDate,
                EndDate = new DateTime(9999, 12, 31),
                EmployeeGroupId = group.Id,
                EmployeeSubGroupId = subGroup.Id
            });
            context.SaveChanges();
            subGroupId = subGroup.Id;
        });
        return subGroupId;
    }

    [Fact]
    public async Task Should_List_Only_WageTypes_Allowed_For_The_Employees_SubGroup()
    {
        //Arrange
        var employee = CreateTestEmployee("SGW100");
        var allowed = CreateLookupWageType("SGW-OK", _ => { });
        var notAllowed = CreateLookupWageType("SGW-NO", _ => { });
        var subGroupId = CreateSubGroupFor(employee.Id, new DateTime(2020, 1, 1), "SGW1");
        UsingDbContext(context => context.Set<EmployeeSubGroupWageType>().Add(new EmployeeSubGroupWageType
        {
            TenantId = AbpSession.TenantId ?? 1, EmployeeSubGroupId = subGroupId, WageTypeId = allowed.Id
        }));

        //Act
        var result = await _appService.GetSelectableWageTypes(new GetSelectableBasicPayWageTypesInput
        {
            EmployeeId = employee.Id,
            StartDate = new DateTime(2021, 1, 1)
        });

        //Assert
        var ids = result.Select(w => w.Id).ToList();
        ids.ShouldContain(allowed.Id);
        ids.ShouldNotContain(notAllowed.Id);
    }

    [Fact]
    public async Task Should_Not_Narrow_WageTypes_When_SubGroup_Lists_None()
    {
        //Arrange
        var employee = CreateTestEmployee("SGW200");
        var wageType = CreateLookupWageType("SGW-ANY", _ => { });
        CreateSubGroupFor(employee.Id, new DateTime(2020, 1, 1), "SGW2");

        //Act
        var result = await _appService.GetSelectableWageTypes(new GetSelectableBasicPayWageTypesInput
        {
            EmployeeId = employee.Id,
            StartDate = new DateTime(2021, 1, 1)
        });

        //Assert
        result.Select(w => w.Id).ShouldContain(wageType.Id);
    }

    [Fact]
    public async Task Should_Not_Narrow_WageTypes_Before_The_Employee_Has_An_Org_Assignment()
    {
        //Arrange
        var employee = CreateTestEmployee("SGW300");
        var allowed = CreateLookupWageType("SGW3-OK", _ => { });
        var other = CreateLookupWageType("SGW3-OTH", _ => { });
        var subGroupId = CreateSubGroupFor(employee.Id, new DateTime(2022, 1, 1), "SGW3");
        UsingDbContext(context => context.Set<EmployeeSubGroupWageType>().Add(new EmployeeSubGroupWageType
        {
            TenantId = AbpSession.TenantId ?? 1, EmployeeSubGroupId = subGroupId, WageTypeId = allowed.Id
        }));

        //Act
        var result = await _appService.GetSelectableWageTypes(new GetSelectableBasicPayWageTypesInput
        {
            EmployeeId = employee.Id,
            StartDate = new DateTime(2021, 1, 1)
        });

        //Assert
        result.Select(w => w.Id).ShouldContain(other.Id);
    }
}
