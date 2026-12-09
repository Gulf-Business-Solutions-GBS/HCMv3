using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Abp.Application.Services.Dto;
using Abp.UI;
using HCMv3.GeneralMasterInfo;
using HCMv3.PersonnelAdministration;
using HCMv3.PersonnelAdministration.Dto;
using Shouldly;
using Xunit;

namespace HCMv3.Tests.PersonnelAdministration;

// ReSharper disable once InconsistentNaming
public class EmployeeSocialSecuritiesAppService_Tests : AppTestBase
{
    private readonly IEmployeeSocialSecuritiesAppService _appService;

    public EmployeeSocialSecuritiesAppService_Tests()
    {
        LoginAsDefaultTenantAdmin();
        _appService = Resolve<IEmployeeSocialSecuritiesAppService>();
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
    public async Task Should_Create_SocialSecurity()
    {
        //Arrange
        var employee = CreateTestEmployee("ESS100");

        //Act
        await _appService.CreateOrEdit(new CreateOrEditEmployeeSocialSecurityDto
        {
            EmployeeId = employee.Id,
            SocialSecurityNum = 123456789012,
            StartDate = new DateTime(2024, 1, 1),
            EndDate = new DateTime(9999, 12, 31),
            SocialSecurityContrib = true
        });

        //Assert
        var result = await _appService.GetAll(new GetAllEmployeeSocialSecuritiesInput { EmployeeId = employee.Id });
        result.TotalCount.ShouldBe(1);
        result.Items[0].SocialSecurityNum.ShouldBe(123456789012);
    }

    private static readonly DateTime OpenEnded = new DateTime(9999, 12, 31);

    private async Task CreateAsync(int employeeId, DateTime startDate, DateTime? endDate = null)
    {
        await _appService.CreateOrEdit(new CreateOrEditEmployeeSocialSecurityDto
        {
            EmployeeId = employeeId,
            SocialSecurityNum = 123456789012,
            StartDate = startDate,
            EndDate = endDate ?? default,
            SocialSecurityContrib = true
        });
    }

    /// <summary>The employee's records, oldest first.</summary>
    private async Task<List<EmployeeSocialSecurityDto>> GetRecordsAsync(int employeeId)
    {
        var result = await _appService.GetAll(new GetAllEmployeeSocialSecuritiesInput
        {
            EmployeeId = employeeId,
            Sorting = "StartDate ASC"
        });
        return result.Items.ToList();
    }

    [Fact]
    public async Task Should_Leave_Only_Record_Open_Ended_Whatever_End_Date_Is_Sent()
    {
        //Arrange
        var employee = CreateTestEmployee("ESS101");

        //Act
        await CreateAsync(employee.Id, new DateTime(2024, 1, 1), new DateTime(2024, 6, 30));

        //Assert
        var records = await GetRecordsAsync(employee.Id);
        records.Single().EndDate.ShouldBe(OpenEnded);
    }

    [Fact]
    public async Task Should_End_Earlier_Record_The_Day_Before_Next_Start_Date()
    {
        //Arrange
        var employee = CreateTestEmployee("ESS102");
        await CreateAsync(employee.Id, new DateTime(2024, 1, 1));

        //Act
        await CreateAsync(employee.Id, new DateTime(2025, 3, 1));

        //Assert
        var records = await GetRecordsAsync(employee.Id);
        records[0].EndDate.ShouldBe(new DateTime(2025, 2, 28));
        records[1].EndDate.ShouldBe(OpenEnded);
    }

    [Fact]
    public async Task Should_Fit_A_Record_Added_Between_Two_Others()
    {
        //Arrange
        var employee = CreateTestEmployee("ESS103");
        await CreateAsync(employee.Id, new DateTime(2024, 1, 1));
        await CreateAsync(employee.Id, new DateTime(2026, 1, 1));

        //Act
        await CreateAsync(employee.Id, new DateTime(2025, 1, 1));

        //Assert
        var records = await GetRecordsAsync(employee.Id);
        records.Select(r => r.EndDate).ToList().ShouldBe(new[]
        {
            new DateTime(2024, 12, 31),
            new DateTime(2025, 12, 31),
            OpenEnded
        });
    }

    [Fact]
    public async Task Should_Recalculate_End_Dates_When_Start_Date_Is_Edited()
    {
        //Arrange
        var employee = CreateTestEmployee("ESS104");
        await CreateAsync(employee.Id, new DateTime(2024, 1, 1));
        await CreateAsync(employee.Id, new DateTime(2025, 1, 1));
        var latest = (await GetRecordsAsync(employee.Id))[1];

        //Act
        await _appService.CreateOrEdit(new CreateOrEditEmployeeSocialSecurityDto
        {
            Id = latest.Id,
            EmployeeId = employee.Id,
            SocialSecurityNum = latest.SocialSecurityNum,
            StartDate = new DateTime(2025, 7, 1),
            SocialSecurityContrib = true
        });

        //Assert
        var records = await GetRecordsAsync(employee.Id);
        records[0].EndDate.ShouldBe(new DateTime(2025, 6, 30));
        records[1].EndDate.ShouldBe(OpenEnded);
    }

    [Fact]
    public async Task Should_Reopen_Previous_Record_When_Latest_Is_Deleted()
    {
        //Arrange
        var employee = CreateTestEmployee("ESS105");
        await CreateAsync(employee.Id, new DateTime(2024, 1, 1));
        await CreateAsync(employee.Id, new DateTime(2025, 1, 1));
        var latest = (await GetRecordsAsync(employee.Id))[1];

        //Act
        await _appService.Delete(new EntityDto(latest.Id));

        //Assert
        var records = await GetRecordsAsync(employee.Id);
        records.Single().EndDate.ShouldBe(OpenEnded);
    }

    [Fact]
    public async Task Should_Throw_When_Start_Date_Already_Exists_For_Employee()
    {
        //Arrange
        var employee = CreateTestEmployee("ESS106");
        await CreateAsync(employee.Id, new DateTime(2024, 1, 1));

        //Act + Assert
        await Should.ThrowAsync<UserFriendlyException>(async () =>
            await CreateAsync(employee.Id, new DateTime(2024, 1, 1)));
    }

    [Fact]
    public async Task Should_List_Every_Employees_Records_With_Employee_Code_When_No_Employee_Is_Given()
    {
        //Arrange
        var first = CreateTestEmployee("ESS109");
        var second = CreateTestEmployee("ESS110");
        await CreateAsync(first.Id, new DateTime(2024, 1, 1));
        await CreateAsync(second.Id, new DateTime(2024, 1, 1));

        //Act
        var result = await _appService.GetAll(new GetAllEmployeeSocialSecuritiesInput { MaxResultCount = 1000 });

        //Assert
        var codes = result.Items.Select(r => r.EmployeeCode).ToList();
        codes.ShouldContain("ESS109");
        codes.ShouldContain("ESS110");
    }

    [Fact]
    public async Task Should_Not_Touch_Another_Employees_Records()
    {
        //Arrange
        var first = CreateTestEmployee("ESS107");
        var second = CreateTestEmployee("ESS108");
        await CreateAsync(first.Id, new DateTime(2024, 1, 1));

        //Act
        await CreateAsync(second.Id, new DateTime(2025, 1, 1));

        //Assert
        (await GetRecordsAsync(first.Id)).Single().EndDate.ShouldBe(OpenEnded);
    }
}
