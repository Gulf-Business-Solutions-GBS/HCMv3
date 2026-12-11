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

/// <summary>
/// The Benefits Management "Health Reimburse" screen's calculation, which must match legacy
/// <c>EmployeeHealthReimburse.CheckQuotaBalance</c>: the per-dependant eligible amount when the salary profile
/// carries tiers, otherwise the benefit exceptions alone.
/// </summary>
// ReSharper disable once InconsistentNaming
public class EmployeeHealthReimbursesAppService_HrCalculation_Tests : AppTestBase
{
    private static readonly DateTime PaymentDate = new(2024, 3, 15);

    private readonly IEmployeeHealthReimbursesAppService _appService;

    public EmployeeHealthReimbursesAppService_HrCalculation_Tests()
    {
        LoginAsDefaultTenantAdmin();
        _appService = Resolve<IEmployeeHealthReimbursesAppService>();
    }

    private int Tenant => AbpSession.TenantId ?? 1;

    private static string Unique() => Guid.NewGuid().ToString("N").Substring(0, 8);

    private Employee CreateEmployee(string code)
    {
        Employee employee = null;
        UsingDbContext(context =>
        {
            var nationality = context.Nationalities.Add(new Nationality
            {
                TenantId = Tenant, Code = Unique(), NameEn = "N", NameAr = "N"
            }).Entity;
            context.SaveChanges();

            employee = context.Set<Employee>().Add(new Employee
            {
                TenantId = Tenant,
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

    private int CreateDependantType(bool isEmployee)
    {
        var id = 0;
        UsingDbContext(context =>
        {
            var type = context.Set<DependantType>().Add(new DependantType
            {
                TenantId = Tenant, Code = Unique(), NameEn = "T", NameAr = "T", IsEmployee = isEmployee
            }).Entity;
            context.SaveChanges();
            id = type.Id;
        });
        return id;
    }

    /// <summary>Assigns the employee to a new sub-group carrying the given tiers. Returns the sub-group id.</summary>
    private int AssignSubGroup(int employeeId, double maxAmount, params (int DependantTypeId, double Amount, double AgeLimit)[] tiers)
    {
        var subGroupId = 0;
        UsingDbContext(context =>
        {
            var group = context.Set<EmployeeGroup>().Add(new EmployeeGroup
            {
                TenantId = Tenant, Code = Unique(), NameEn = "G", NameAr = "G"
            }).Entity;
            context.SaveChanges();

            var subGroup = context.Set<EmployeeSubGroup>().Add(new EmployeeSubGroup
            {
                TenantId = Tenant,
                EmployeeGroupId = group.Id,
                Code = Unique(),
                NameEn = "SG",
                NameAr = "SG",
                HealthInsurancePeriod = CustomStartMonth.None,
                MaxHealthReimburseAmount = maxAmount
            }).Entity;
            context.SaveChanges();
            subGroupId = subGroup.Id;

            foreach (var tier in tiers)
            {
                context.Set<EmployeeSubGroupHealthReimburse>().Add(new EmployeeSubGroupHealthReimburse
                {
                    TenantId = Tenant,
                    EmployeeSubGroupId = subGroup.Id,
                    DependantTypeId = tier.DependantTypeId,
                    StartDate = new DateTime(2000, 1, 1),
                    EndDate = new DateTime(2100, 12, 31),
                    Amount = tier.Amount,
                    AgeLimit = tier.AgeLimit
                });
            }

            context.Set<EmployeeOrgAssignment>().Add(new EmployeeOrgAssignment
            {
                TenantId = Tenant,
                EmployeeId = employeeId,
                StartDate = new DateTime(2020, 1, 1),
                EndDate = new DateTime(2100, 12, 31),
                EmployeeGroupId = group.Id,
                EmployeeSubGroupId = subGroup.Id
            });
        });
        return subGroupId;
    }

    private int AddDependant(int employeeId, int dependantTypeId)
    {
        var id = 0;
        UsingDbContext(context =>
        {
            var ticketType = context.Set<TicketType>().Add(new TicketType
            {
                TenantId = Tenant, Code = Unique(), NameEn = "T", NameAr = "T"
            }).Entity;
            context.SaveChanges();

            var dependant = context.Set<EmployeeDependant>().Add(new EmployeeDependant
            {
                TenantId = Tenant,
                EmployeeId = employeeId,
                NameEn = "D",
                NameAr = "D",
                DependantTypeId = dependantTypeId,
                TicketTypeId = ticketType.Id,
                BirthDate = new DateTime(2015, 1, 1),
                StartDate = new DateTime(2020, 1, 1),
                EndDate = new DateTime(2100, 12, 31)
            }).Entity;
            context.SaveChanges();
            id = dependant.Id;
        });
        return id;
    }

    private void AddEmployeeException(int employeeId, double amount, DateTime start, DateTime end)
    {
        UsingDbContext(context => context.Set<EmployeeBenefitException>().Add(new EmployeeBenefitException
        {
            TenantId = Tenant,
            EmployeeId = employeeId,
            ExceptionBenefitType = ExceptionBenefitType.HealthReimbursment,
            StartDate = start,
            EndDate = end,
            Amount = amount
        }));
    }

    private void AddDependantException(int dependantId, double amount)
    {
        UsingDbContext(context => context.Set<EmployeeDependantException>().Add(new EmployeeDependantException
        {
            TenantId = Tenant,
            EmployeeDependantId = dependantId,
            ExceptionBenefitType = ExceptionBenefitType.HealthReimbursment,
            StartDate = new DateTime(2024, 1, 1),
            EndDate = new DateTime(2024, 12, 31),
            Amount = amount
        }));
    }

    private Task Claim(int employeeId, double amount, DateTime? date = null, int? id = null) =>
        _appService.CreateOrEdit(new CreateOrEditEmployeeHealthReimburseDto
        {
            Id = id,
            EmployeeId = employeeId,
            PaymentDate = date ?? PaymentDate,
            Amount = amount
        });

    private Task<EmployeeHealthReimburseBalanceDto> Balance(int employeeId, int? excludeClaimId = null) =>
        _appService.GetBalance(new GetEmployeeHealthReimburseBalanceInput
        {
            EmployeeId = employeeId,
            PaymentDate = PaymentDate,
            ExcludeClaimId = excludeClaimId
        });

    [Fact]
    public async Task Should_Add_Eligible_Dependant_Tiers_To_Employee_Tier()
    {
        // Arrange
        var employee = CreateEmployee("HRC100");
        var self = CreateDependantType(isEmployee: true);
        var child = CreateDependantType(isEmployee: false);
        AssignSubGroup(employee.Id, 0, (self, 300, 0), (child, 200, 18));
        AddDependant(employee.Id, child);

        // Act
        var balance = await Balance(employee.Id);

        // Assert
        balance.HasEntitlement.ShouldBeTrue();
        balance.FromSalaryProfile.ShouldBeTrue();
        balance.HealthReimburseAmount.ShouldBe(500);
        balance.Allowance.ShouldBe(500);
        balance.Claimable.ShouldBe(500);
        balance.PeriodFrom.ShouldNotBeNull();
    }

    [Fact]
    public async Task Should_Not_Count_A_Tier_The_Employee_Has_No_Dependant_For()
    {
        // Legacy HR screen used the eligible amount, not the plain sum of tiers: 300, not 500.
        var employee = CreateEmployee("HRC200");
        var self = CreateDependantType(isEmployee: true);
        var child = CreateDependantType(isEmployee: false);
        AssignSubGroup(employee.Id, 0, (self, 300, 0), (child, 200, 18));

        var balance = await Balance(employee.Id);
        balance.HealthReimburseAmount.ShouldBe(300);

        await Should.ThrowAsync<UserFriendlyException>(() => Claim(employee.Id, 400));
    }

    [Fact]
    public async Task Should_Cap_At_Max_Health_Reimburse_Amount()
    {
        var employee = CreateEmployee("HRC300");
        var self = CreateDependantType(isEmployee: true);
        AssignSubGroup(employee.Id, 250, (self, 300, 0));

        var balance = await Balance(employee.Id);

        balance.HealthReimburseAmount.ShouldBe(300);
        balance.MaxHealthReimburseAmount.ShouldBe(250);
        balance.Allowance.ShouldBe(250);
    }

    [Fact]
    public async Task Should_Deduct_Used_Claims_And_Refuse_Over_Balance()
    {
        var employee = CreateEmployee("HRC400");
        var self = CreateDependantType(isEmployee: true);
        AssignSubGroup(employee.Id, 0, (self, 500, 0));

        await Claim(employee.Id, 300, new DateTime(2024, 2, 1));

        var balance = await Balance(employee.Id);
        balance.Used.ShouldBe(300);
        balance.Remaining.ShouldBe(200);
        balance.Claimable.ShouldBe(200);

        await Should.ThrowAsync<UserFriendlyException>(() => Claim(employee.Id, 250));
    }

    [Fact]
    public async Task Should_Refuse_When_Salary_Profile_Gives_Zero()
    {
        // Tiers exist, but only for a dependant type the employee does not have: legacy's "can't be zero".
        var employee = CreateEmployee("HRC500");
        var child = CreateDependantType(isEmployee: false);
        AssignSubGroup(employee.Id, 0, (child, 200, 18));

        var balance = await Balance(employee.Id);
        balance.HasEntitlement.ShouldBeFalse();
        balance.FromSalaryProfile.ShouldBeTrue();

        await Should.ThrowAsync<UserFriendlyException>(() => Claim(employee.Id, 10));
    }

    [Fact]
    public async Task Should_Use_Exceptions_When_No_Salary_Profile()
    {
        // Arrange: no sub-group tiers, an employee exception (with its window) and a dependant exception.
        var employee = CreateEmployee("HRC600");
        var child = CreateDependantType(isEmployee: false);
        var dependantId = AddDependant(employee.Id, child);
        AddEmployeeException(employee.Id, 250, new DateTime(2024, 1, 1), new DateTime(2024, 12, 31));
        AddDependantException(dependantId, 100);

        // Act
        await Claim(employee.Id, 200, new DateTime(2024, 2, 1));
        var balance = await Balance(employee.Id);

        // Assert
        balance.HasEntitlement.ShouldBeTrue();
        balance.FromSalaryProfile.ShouldBeFalse();
        balance.EmployeeExceptionAmount.ShouldBe(250);
        balance.DependantExceptionAmount.ShouldBe(100);
        balance.HealthReimburseAmount.ShouldBe(350);
        balance.CarriedForward.ShouldBe(0);
        balance.PeriodFrom.ShouldBe(new DateTime(2024, 1, 1));
        balance.Used.ShouldBe(200);
        balance.Claimable.ShouldBe(150);

        await Should.ThrowAsync<UserFriendlyException>(() => Claim(employee.Id, 200));
    }

    [Fact]
    public async Task Should_Not_Deduct_Used_When_Only_Dependant_Exceptions_Exist()
    {
        // Legacy verbatim: no employee exception means no window, so nothing is deducted.
        var employee = CreateEmployee("HRC700");
        var child = CreateDependantType(isEmployee: false);
        var dependantId = AddDependant(employee.Id, child);
        AddDependantException(dependantId, 100);

        await Claim(employee.Id, 80, new DateTime(2024, 2, 1));
        var balance = await Balance(employee.Id);

        balance.PeriodFrom.ShouldBeNull();
        balance.Used.ShouldBe(0);
        balance.Claimable.ShouldBe(100);
    }

    [Fact]
    public async Task Should_Refuse_When_No_Salary_Profile_And_No_Exception()
    {
        var employee = CreateEmployee("HRC800");

        var balance = await Balance(employee.Id);
        balance.HasEntitlement.ShouldBeFalse();
        balance.FromSalaryProfile.ShouldBeFalse();

        await Should.ThrowAsync<UserFriendlyException>(() => Claim(employee.Id, 10));
    }

    [Fact]
    public async Task Should_Allow_Two_Claims_On_The_Same_Date()
    {
        // Legacy HR screen had no same-date rule: two receipts paid on one day are two records.
        var employee = CreateEmployee("HRC900");
        var self = CreateDependantType(isEmployee: true);
        AssignSubGroup(employee.Id, 0, (self, 500, 0));

        await Claim(employee.Id, 100);
        await Claim(employee.Id, 100);

        var result = await _appService.GetAll(new GetAllEmployeeHealthReimbursesInput { EmployeeId = employee.Id });
        result.TotalCount.ShouldBe(2);
    }

    [Fact]
    public async Task Should_Exclude_The_Claim_Being_Edited_From_Its_Own_Balance()
    {
        var employee = CreateEmployee("HRC1000");
        var self = CreateDependantType(isEmployee: true);
        AssignSubGroup(employee.Id, 0, (self, 500, 0));
        await Claim(employee.Id, 400);
        var claimId = (await _appService.GetAll(new GetAllEmployeeHealthReimbursesInput { EmployeeId = employee.Id })).Items.Single().Id;

        var balance = await Balance(employee.Id, claimId);
        balance.Claimable.ShouldBe(500);

        await Claim(employee.Id, 500, id: claimId);

        var edited = await _appService.GetEmployeeHealthReimburseForEdit(new Abp.Application.Services.Dto.EntityDto(claimId));
        edited.EmployeeHealthReimburse.Amount.ShouldBe(500);
        edited.EmployeeCode.ShouldBe("HRC1000");
        edited.EmployeeFullNameEn.ShouldBe("Name HRC1000");
    }

    [Fact]
    public async Task Should_Filter_List_By_Employee_Text()
    {
        var employee = CreateEmployee("HRCF01");
        var self = CreateDependantType(isEmployee: true);
        AssignSubGroup(employee.Id, 0, (self, 500, 0));
        await Claim(employee.Id, 50);

        var found = await _appService.GetAll(new GetAllEmployeeHealthReimbursesInput { Filter = "HRCF01" });
        var missed = await _appService.GetAll(new GetAllEmployeeHealthReimbursesInput { Filter = "NoSuchEmp" });

        found.Items.ShouldContain(i => i.EmployeeId == employee.Id && i.EmployeeCode == "HRCF01");
        missed.Items.ShouldNotContain(i => i.EmployeeId == employee.Id);
    }

    [Fact]
    public void Should_Register_The_Health_Reimburse_Screen_With_A_Unique_Code_And_Permission()
    {
        var screen = HCMv3.Navigation.ScreenCatalog.All.Single(s => s.Route == "/app/admin/employee-health-reimburses");

        HCMv3.Navigation.ScreenCatalog.All.Count(s => s.Code == screen.Code).ShouldBe(1);
        screen.PermissionName.ShouldBe(HCMv3.Authorization.AppPermissions.Pages_PersonnelAdministration_EmployeeHealthReimburses);
        Resolve<Abp.Authorization.IPermissionManager>()
            .GetPermissionOrNull(HCMv3.Authorization.AppPermissions.Pages_PersonnelAdministration_EmployeeHealthReimburses)
            .ShouldNotBeNull();
    }

    [Fact]
    public async Task Should_Return_Employees_For_Lookup_Matching_Filter()
    {
        var employee = CreateEmployee("HRCL01");

        var result = await _appService.GetEmployeesForLookup(new GetEmployeeHealthReimburseEmployeesInput { Filter = "HRCL01" });

        result.Items.ShouldContain(e => e.Id == employee.Id && e.Code == "HRCL01");
        result.Items.ShouldAllBe(e => e.Code.Contains("HRCL01") || e.NameEn.Contains("HRCL01"));
    }
}
