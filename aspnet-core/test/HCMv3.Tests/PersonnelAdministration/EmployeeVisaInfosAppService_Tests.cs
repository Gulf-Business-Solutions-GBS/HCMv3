using System;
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
public class EmployeeVisaInfosAppService_Tests : AppTestBase
{
    private readonly IEmployeeVisaInfosAppService _appService;

    public EmployeeVisaInfosAppService_Tests()
    {
        LoginAsDefaultTenantAdmin();
        _appService = Resolve<IEmployeeVisaInfosAppService>();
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

    private PassportType CreateTestPassportType(string code)
    {
        PassportType passportType = null;
        UsingDbContext(context =>
        {
            passportType = context.Set<PassportType>().Add(new PassportType
            {
                TenantId = AbpSession.TenantId ?? 1,
                Code = code,
                NameEn = code,
                NameAr = code
            }).Entity;
        });
        return passportType;
    }

    [Fact]
    public async Task Should_Create_EmployeeVisaInfo()
    {
        //Arrange
        var employee = CreateTestEmployee("V100");
        var passportType = CreateTestPassportType("PT100");

        //Act
        await _appService.CreateOrEdit(new CreateOrEditEmployeeVisaInfoDto
        {
            EmployeeId = employee.Id,
            StartDate = new DateTime(2020, 1, 1),
            EndDate = new DateTime(2022, 1, 1),
            VisaNum = 12345,
            ResidencyNum = 67890,
            PassportTypeId = passportType.Id
        });

        //Assert
        var result = await _appService.GetAll(new GetAllEmployeeVisaInfosInput { EmployeeId = employee.Id });
        result.TotalCount.ShouldBe(1);
        result.Items[0].VisaNum.ShouldBe(12345);
    }

    [Fact]
    public async Task Should_Get_EmployeeVisaInfo_For_Edit()
    {
        //Arrange
        var employee = CreateTestEmployee("V200");
        var passportType = CreateTestPassportType("PT200");

        await _appService.CreateOrEdit(new CreateOrEditEmployeeVisaInfoDto
        {
            EmployeeId = employee.Id,
            StartDate = new DateTime(2020, 1, 1),
            EndDate = new DateTime(2022, 1, 1),
            VisaNum = 22222,
            ResidencyNum = 33333,
            PassportTypeId = passportType.Id
        });

        var created = await _appService.GetAll(new GetAllEmployeeVisaInfosInput { EmployeeId = employee.Id });
        var id = created.Items[0].Id;

        //Act
        var result = await _appService.GetEmployeeVisaInfoForEdit(new EntityDto(id));

        //Assert
        result.EmployeeVisaInfo.ShouldNotBeNull();
        result.EmployeeVisaInfo.VisaNum.ShouldBe(22222);
    }

    [Fact]
    public async Task Should_Update_EmployeeVisaInfo()
    {
        //Arrange
        var employee = CreateTestEmployee("V300");
        var passportType = CreateTestPassportType("PT300");

        await _appService.CreateOrEdit(new CreateOrEditEmployeeVisaInfoDto
        {
            EmployeeId = employee.Id,
            StartDate = new DateTime(2020, 1, 1),
            EndDate = new DateTime(2022, 1, 1),
            VisaNum = 11111,
            ResidencyNum = 22222,
            PassportTypeId = passportType.Id
        });

        var created = await _appService.GetAll(new GetAllEmployeeVisaInfosInput { EmployeeId = employee.Id });
        var id = created.Items[0].Id;

        //Act
        await _appService.CreateOrEdit(new CreateOrEditEmployeeVisaInfoDto
        {
            Id = id,
            EmployeeId = employee.Id,
            StartDate = new DateTime(2020, 1, 1),
            EndDate = new DateTime(2022, 1, 1),
            VisaNum = 99999,
            ResidencyNum = 22222,
            PassportTypeId = passportType.Id
        });

        //Assert
        var result = await _appService.GetEmployeeVisaInfoForEdit(new EntityDto(id));
        result.EmployeeVisaInfo.VisaNum.ShouldBe(99999);
    }

    [Fact]
    public async Task Should_Delete_EmployeeVisaInfo()
    {
        //Arrange
        var employee = CreateTestEmployee("V400");
        var passportType = CreateTestPassportType("PT400");

        await _appService.CreateOrEdit(new CreateOrEditEmployeeVisaInfoDto
        {
            EmployeeId = employee.Id,
            StartDate = new DateTime(2020, 1, 1),
            EndDate = new DateTime(2022, 1, 1),
            VisaNum = 44444,
            ResidencyNum = 55555,
            PassportTypeId = passportType.Id
        });

        var created = await _appService.GetAll(new GetAllEmployeeVisaInfosInput { EmployeeId = employee.Id });
        var id = created.Items[0].Id;

        //Act
        await _appService.Delete(new EntityDto(id));

        //Assert
        var result = await _appService.GetAll(new GetAllEmployeeVisaInfosInput { EmployeeId = employee.Id });
        result.TotalCount.ShouldBe(0);
    }

    [Fact]
    public async Task Should_Throw_On_EndDate_Earlier_Than_StartDate()
    {
        //Arrange
        var employee = CreateTestEmployee("V500");
        var passportType = CreateTestPassportType("PT500");

        //Act & Assert
        await Assert.ThrowsAsync<UserFriendlyException>(async () =>
            await _appService.CreateOrEdit(new CreateOrEditEmployeeVisaInfoDto
            {
                EmployeeId = employee.Id,
                StartDate = new DateTime(2022, 1, 1),
                EndDate = new DateTime(2020, 1, 1),
                VisaNum = 1,
                ResidencyNum = 1,
                PassportTypeId = passportType.Id
            }));
    }

    [Fact]
    public async Task Should_Get_EmployeeVisaInfos_Filtered_By_Employee()
    {
        //Arrange
        var employee1 = CreateTestEmployee("V600");
        var employee2 = CreateTestEmployee("V601");
        var passportType = CreateTestPassportType("PT600");

        await _appService.CreateOrEdit(new CreateOrEditEmployeeVisaInfoDto
        {
            EmployeeId = employee1.Id,
            StartDate = new DateTime(2020, 1, 1),
            EndDate = new DateTime(2022, 1, 1),
            VisaNum = 1,
            ResidencyNum = 1,
            PassportTypeId = passportType.Id
        });
        await _appService.CreateOrEdit(new CreateOrEditEmployeeVisaInfoDto
        {
            EmployeeId = employee2.Id,
            StartDate = new DateTime(2020, 1, 1),
            EndDate = new DateTime(2022, 1, 1),
            VisaNum = 2,
            ResidencyNum = 2,
            PassportTypeId = passportType.Id
        });

        //Act
        var result = await _appService.GetAll(new GetAllEmployeeVisaInfosInput { EmployeeId = employee1.Id });

        //Assert
        result.TotalCount.ShouldBe(1);
        result.Items[0].EmployeeId.ShouldBe(employee1.Id);
    }

    private async Task CreateVisaInfo(int employeeId, long visaNum, string authorizedSign = null)
    {
        await _appService.CreateOrEdit(new CreateOrEditEmployeeVisaInfoDto
        {
            EmployeeId = employeeId,
            StartDate = new DateTime(2020, 1, 1),
            EndDate = new DateTime(2022, 1, 1),
            VisaNum = visaNum,
            ResidencyNum = visaNum + 1,
            AuthorizedSign = authorizedSign
        });
    }

    [Fact]
    public async Task Should_Return_Employee_Code_And_Name_For_Edit()
    {
        //Arrange
        var employee = CreateTestEmployee("V700");
        await CreateVisaInfo(employee.Id, 70001);
        var id = (await _appService.GetAll(new GetAllEmployeeVisaInfosInput { EmployeeId = employee.Id })).Items[0].Id;

        //Act
        var result = await _appService.GetEmployeeVisaInfoForEdit(new EntityDto(id));

        //Assert
        result.EmployeeCode.ShouldBe("V700");
        result.EmployeeFullNameEn.ShouldBe("F L");
    }

    [Fact]
    public async Task Should_Filter_EmployeeVisaInfos_By_Employee_Code()
    {
        //Arrange
        var employee1 = CreateTestEmployee("VF801");
        var employee2 = CreateTestEmployee("VF802");
        await CreateVisaInfo(employee1.Id, 80001);
        await CreateVisaInfo(employee2.Id, 80002);

        //Act
        var result = await _appService.GetAll(new GetAllEmployeeVisaInfosInput { Filter = "VF801" });

        //Assert
        result.TotalCount.ShouldBe(1);
        result.Items[0].EmployeeId.ShouldBe(employee1.Id);
    }

    [Fact]
    public async Task Should_Filter_EmployeeVisaInfos_By_Visa_Or_Residency_Number()
    {
        //Arrange
        var employee = CreateTestEmployee("V810");
        await CreateVisaInfo(employee.Id, 81000111);
        await CreateVisaInfo(employee.Id, 81000222);

        //Act
        var byVisa = await _appService.GetAll(new GetAllEmployeeVisaInfosInput { Filter = "81000111" });
        var byResidency = await _appService.GetAll(new GetAllEmployeeVisaInfosInput { Filter = "81000223" });

        //Assert
        byVisa.TotalCount.ShouldBe(1);
        byVisa.Items[0].VisaNum.ShouldBe(81000111);
        byResidency.TotalCount.ShouldBe(1);
        byResidency.Items[0].VisaNum.ShouldBe(81000222);
    }

    [Fact]
    public async Task Should_Filter_EmployeeVisaInfos_By_Authorized_Sign()
    {
        //Arrange
        var employee = CreateTestEmployee("V820");
        await CreateVisaInfo(employee.Id, 82001, "Signatory Zebra");
        await CreateVisaInfo(employee.Id, 82002, "Someone Else");

        //Act
        var result = await _appService.GetAll(new GetAllEmployeeVisaInfosInput { Filter = "Zebra" });

        //Assert
        result.TotalCount.ShouldBe(1);
        result.Items[0].AuthorizedSign.ShouldBe("Signatory Zebra");
    }

    [Fact]
    public async Task Should_Throw_When_Employee_Is_Blank()
    {
        //Act & Assert
        var ex = await Assert.ThrowsAsync<UserFriendlyException>(async () =>
            await _appService.CreateOrEdit(new CreateOrEditEmployeeVisaInfoDto
            {
                EmployeeId = 0,
                StartDate = new DateTime(2020, 1, 1),
                EndDate = new DateTime(2022, 1, 1)
            }));
        ex.Message.ShouldBe("Employee cannot be blank.");
    }

    [Fact]
    public async Task Should_Throw_When_StartDate_Is_Blank()
    {
        //Arrange
        var employee = CreateTestEmployee("V830");

        //Act & Assert
        var ex = await Assert.ThrowsAsync<UserFriendlyException>(async () =>
            await _appService.CreateOrEdit(new CreateOrEditEmployeeVisaInfoDto
            {
                EmployeeId = employee.Id,
                EndDate = new DateTime(2022, 1, 1)
            }));
        ex.Message.ShouldBe("Start Date cannot be null.");
    }

    [Fact]
    public async Task Should_Throw_When_EndDate_Is_Blank()
    {
        //Arrange
        var employee = CreateTestEmployee("V840");

        //Act & Assert
        var ex = await Assert.ThrowsAsync<UserFriendlyException>(async () =>
            await _appService.CreateOrEdit(new CreateOrEditEmployeeVisaInfoDto
            {
                EmployeeId = employee.Id,
                StartDate = new DateTime(2020, 1, 1)
            }));
        ex.Message.ShouldBe("End Date cannot be null.");
    }

    [Fact]
    public async Task Should_Return_Employees_For_Lookup_Filtered()
    {
        //Arrange
        var employee = CreateTestEmployee("VLK850");
        CreateTestEmployee("VLK851");

        //Act
        var all = await _appService.GetEmployeesForLookup(new GetEmployeeVisaInfoEmployeesInput());
        var filtered = await _appService.GetEmployeesForLookup(new GetEmployeeVisaInfoEmployeesInput { Filter = "VLK850" });

        //Assert
        all.Items.ShouldContain(e => e.Code == "VLK850");
        all.Items.ShouldContain(e => e.Code == "VLK851");
        filtered.Items.Count.ShouldBe(1);
        filtered.Items[0].Id.ShouldBe(employee.Id);
        filtered.Items[0].NameEn.ShouldBe("F L");
    }

    [Fact]
    public void Should_Register_The_Visa_Info_Screen_With_A_Unique_Code_And_Permission()
    {
        //Act
        var screen = System.Linq.Enumerable.Single(HCMv3.Navigation.ScreenCatalog.All,
            s => s.Route == "/app/admin/employee-visa-infos");

        //Assert
        screen.Code.ShouldBe("SPA045");
        System.Linq.Enumerable.Count(HCMv3.Navigation.ScreenCatalog.All, s => s.Code == screen.Code).ShouldBe(1);
        Resolve<Abp.Authorization.IPermissionManager>()
            .GetPermissionOrNull(HCMv3.Authorization.AppPermissions.Pages_PersonnelAdministration_EmployeeVisaInfos)
            .ShouldNotBeNull();
    }
}
