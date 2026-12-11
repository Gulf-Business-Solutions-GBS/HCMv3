using System;
using System.Linq;
using System.Threading.Tasks;
using Abp.UI;
using HCMv3.GeneralMasterInfo;
using HCMv3.PersonnelAdministration;
using HCMv3.PersonnelAdministration.Dto;
using Shouldly;
using Xunit;

namespace HCMv3.Tests.PersonnelAdministration;

// ReSharper disable once InconsistentNaming
public class EmployeeAttendanceQuotasAppService_Tests : AppTestBase
{
    private readonly IEmployeeAttendanceQuotasAppService _appService;

    public EmployeeAttendanceQuotasAppService_Tests()
    {
        LoginAsDefaultTenantAdmin();
        _appService = Resolve<IEmployeeAttendanceQuotasAppService>();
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
    public async Task Should_Create_Quota_And_Compute_Balance()
    {
        //Arrange
        var employee = CreateTestEmployee("EATQ100");

        //Act
        await _appService.CreateOrEdit(new CreateOrEditEmployeeAttendanceQuotaDto
        {
            EmployeeId = employee.Id,
            EntitlementFrom = new DateTime(2024, 1, 1),
            EntitlementTo = new DateTime(9999, 12, 31),
            DeductionFrom = new DateTime(2024, 1, 1),
            DeductionTo = new DateTime(9999, 12, 31),
            QuotaAccrued = 10,
            QuotaUsed = 3
        });

        //Assert
        var result = await _appService.GetAll(new GetAllEmployeeAttendanceQuotasInput { EmployeeId = employee.Id });
        result.TotalCount.ShouldBe(1);
        result.Items[0].QuotaBalance.ShouldBe(7);
    }

    [Fact]
    public async Task Should_Throw_When_EntitlementTo_Earlier_Than_EntitlementFrom()
    {
        //Arrange
        var employee = CreateTestEmployee("EATQ200");

        //Act & Assert
        await Assert.ThrowsAsync<UserFriendlyException>(async () =>
            await _appService.CreateOrEdit(new CreateOrEditEmployeeAttendanceQuotaDto
            {
                EmployeeId = employee.Id,
                EntitlementFrom = new DateTime(2024, 6, 1),
                EntitlementTo = new DateTime(2024, 1, 1),
                DeductionFrom = new DateTime(2024, 6, 1),
                DeductionTo = new DateTime(2024, 1, 1)
            }));
    }

    private CreateOrEditEmployeeAttendanceQuotaDto QuotaFor(int employeeId) => new()
    {
        EmployeeId = employeeId,
        EntitlementFrom = new DateTime(2024, 1, 1),
        EntitlementTo = new DateTime(9999, 12, 31),
        DeductionFrom = new DateTime(2024, 1, 1),
        DeductionTo = new DateTime(9999, 12, 31),
        QuotaAccrued = 5
    };

    /// <summary>The Personnel Administration "Attendance Quota" list searches across employees.</summary>
    [Fact]
    public async Task Should_Filter_List_By_Employee_Code()
    {
        var first = CreateTestEmployee("EATQF01");
        var second = CreateTestEmployee("EATQF02");
        await _appService.CreateOrEdit(QuotaFor(first.Id));
        await _appService.CreateOrEdit(QuotaFor(second.Id));

        var result = await _appService.GetAll(new GetAllEmployeeAttendanceQuotasInput { Filter = "EATQF02" });

        result.TotalCount.ShouldBe(1);
        result.Items[0].EmployeeCode.ShouldBe("EATQF02");
    }

    [Fact]
    public async Task Should_Offer_Employees_For_Lookup()
    {
        CreateTestEmployee("EATQL01");
        CreateTestEmployee("EATQL02");

        var result = await _appService.GetEmployeesForLookup(new GetEmployeeAttendanceQuotaEmployeesInput { Filter = "EATQL0" });

        result.Items.Select(e => e.Code).ShouldBe(new[] { "EATQL01", "EATQL02" });
    }

    /// <summary>The dialog opened from the list shows whose quota it is without a second call.</summary>
    [Fact]
    public async Task Should_Return_Employee_With_Quota_For_Edit()
    {
        var employee = CreateTestEmployee("EATQE01");
        await _appService.CreateOrEdit(QuotaFor(employee.Id));
        var id = (await _appService.GetAll(new GetAllEmployeeAttendanceQuotasInput { EmployeeId = employee.Id })).Items[0].Id;

        var result = await _appService.GetEmployeeAttendanceQuotaForEdit(new Abp.Application.Services.Dto.EntityDto(id));

        result.EmployeeCode.ShouldBe("EATQE01");
        result.EmployeeFullNameEn.ShouldBe("F L");
        result.EmployeeAttendanceQuota.QuotaAccrued.ShouldBe(5);
    }
}
