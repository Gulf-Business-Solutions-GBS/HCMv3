using System;
using System.Linq;
using System.Threading.Tasks;
using Abp.Application.Services.Dto;
using Abp.Runtime.Validation;
using Abp.UI;
using HCMv3.GeneralMasterInfo;
using HCMv3.PersonnelAdministration;
using HCMv3.PersonnelAdministration.Dto;
using Shouldly;
using Xunit;

namespace HCMv3.Tests.PersonnelAdministration;

// ReSharper disable once InconsistentNaming
public class EmployeeCertificationsAppService_Tests : AppTestBase
{
    private readonly IEmployeeCertificationsAppService _appService;

    public EmployeeCertificationsAppService_Tests()
    {
        LoginAsDefaultTenantAdmin();
        _appService = Resolve<IEmployeeCertificationsAppService>();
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

    private Institution CreateTestInstitution(string code)
    {
        Institution institution = null;
        UsingDbContext(context =>
        {
            institution = context.Set<Institution>().Add(new Institution
            {
                TenantId = AbpSession.TenantId ?? 1,
                Code = code,
                NameEn = code,
                NameAr = code
            }).Entity;
        });
        return institution;
    }

    [Fact]
    public async Task Should_Create_EmployeeCertification()
    {
        //Arrange
        var employee = CreateTestEmployee("CE100");
        var institution = CreateTestInstitution("I100");

        //Act
        await _appService.CreateOrEdit(new CreateOrEditEmployeeCertificationDto
        {
            EmployeeId = employee.Id,
            StartDate = new DateTime(2020, 1, 1),
            EndDate = new DateTime(2020, 3, 1),
            Course = "PMP",
            Certificate = "PMP",
            InstitutionId = institution.Id
        });

        //Assert
        var result = await _appService.GetAll(new GetAllEmployeeCertificationsInput { EmployeeId = employee.Id });
        result.TotalCount.ShouldBe(1);
        result.Items[0].Course.ShouldBe("PMP");
    }

    [Fact]
    public async Task Should_Get_EmployeeCertification_For_Edit()
    {
        //Arrange
        var employee = CreateTestEmployee("CE200");
        var institution = CreateTestInstitution("I200");

        await _appService.CreateOrEdit(new CreateOrEditEmployeeCertificationDto
        {
            EmployeeId = employee.Id,
            StartDate = new DateTime(2020, 1, 1),
            EndDate = new DateTime(2020, 3, 1),
            Course = "Scrum Master",
            Certificate = "Scrum Master",
            InstitutionId = institution.Id
        });

        var created = await _appService.GetAll(new GetAllEmployeeCertificationsInput { EmployeeId = employee.Id });
        var id = created.Items[0].Id;

        //Act
        var result = await _appService.GetEmployeeCertificationForEdit(new EntityDto(id));

        //Assert
        result.EmployeeCertification.ShouldNotBeNull();
        result.EmployeeCertification.Course.ShouldBe("Scrum Master");
    }

    [Fact]
    public async Task Should_Update_EmployeeCertification()
    {
        //Arrange
        var employee = CreateTestEmployee("CE300");
        var institution = CreateTestInstitution("I300");

        await _appService.CreateOrEdit(new CreateOrEditEmployeeCertificationDto
        {
            EmployeeId = employee.Id,
            StartDate = new DateTime(2020, 1, 1),
            EndDate = new DateTime(2020, 3, 1),
            Course = "Course A",
            Certificate = "Course A",
            InstitutionId = institution.Id
        });

        var created = await _appService.GetAll(new GetAllEmployeeCertificationsInput { EmployeeId = employee.Id });
        var id = created.Items[0].Id;

        //Act
        await _appService.CreateOrEdit(new CreateOrEditEmployeeCertificationDto
        {
            Id = id,
            EmployeeId = employee.Id,
            StartDate = new DateTime(2020, 1, 1),
            EndDate = new DateTime(2020, 3, 1),
            Course = "Course B",
            Certificate = "Course B",
            InstitutionId = institution.Id
        });

        //Assert
        var result = await _appService.GetEmployeeCertificationForEdit(new EntityDto(id));
        result.EmployeeCertification.Course.ShouldBe("Course B");
    }

    [Fact]
    public async Task Should_Delete_EmployeeCertification()
    {
        //Arrange
        var employee = CreateTestEmployee("CE400");
        var institution = CreateTestInstitution("I400");

        await _appService.CreateOrEdit(new CreateOrEditEmployeeCertificationDto
        {
            EmployeeId = employee.Id,
            StartDate = new DateTime(2020, 1, 1),
            EndDate = new DateTime(2020, 3, 1),
            Course = "Course C",
            Certificate = "Course C",
            InstitutionId = institution.Id
        });

        var created = await _appService.GetAll(new GetAllEmployeeCertificationsInput { EmployeeId = employee.Id });
        var id = created.Items[0].Id;

        //Act
        await _appService.Delete(new EntityDto(id));

        //Assert
        var result = await _appService.GetAll(new GetAllEmployeeCertificationsInput { EmployeeId = employee.Id });
        result.TotalCount.ShouldBe(0);
    }

    [Fact]
    public async Task Should_Throw_On_EndDate_Earlier_Than_StartDate()
    {
        //Arrange
        var employee = CreateTestEmployee("CE500");
        var institution = CreateTestInstitution("I500");

        //Act & Assert
        await Assert.ThrowsAsync<UserFriendlyException>(async () =>
            await _appService.CreateOrEdit(new CreateOrEditEmployeeCertificationDto
            {
                EmployeeId = employee.Id,
                StartDate = new DateTime(2020, 3, 1),
                EndDate = new DateTime(2020, 1, 1),
                Course = "Invalid",
                Certificate = "Invalid",
                InstitutionId = institution.Id
            }));
    }

    [Fact]
    public async Task Should_Allow_Overlapping_Certification_Periods()
    {
        //Arrange - legacy has no period-overlap check for this entity
        var employee = CreateTestEmployee("CE600");
        var institution = CreateTestInstitution("I600");

        await _appService.CreateOrEdit(new CreateOrEditEmployeeCertificationDto
        {
            EmployeeId = employee.Id,
            StartDate = new DateTime(2020, 1, 1),
            EndDate = new DateTime(2020, 12, 31),
            Course = "Course D",
            Certificate = "Course D",
            InstitutionId = institution.Id
        });

        //Act
        await _appService.CreateOrEdit(new CreateOrEditEmployeeCertificationDto
        {
            EmployeeId = employee.Id,
            StartDate = new DateTime(2020, 6, 1),
            EndDate = new DateTime(2021, 6, 1),
            Course = "Course E",
            Certificate = "Course E",
            InstitutionId = institution.Id
        });

        //Assert
        var result = await _appService.GetAll(new GetAllEmployeeCertificationsInput { EmployeeId = employee.Id });
        result.TotalCount.ShouldBe(2);
    }

    [Fact]
    public async Task Should_Save_And_Return_Certification_Type()
    {
        //Arrange
        var employee = CreateTestEmployee("CE700");
        var institution = CreateTestInstitution("I700");

        //Act
        await _appService.CreateOrEdit(new CreateOrEditEmployeeCertificationDto
        {
            EmployeeId = employee.Id,
            StartDate = new DateTime(2020, 1, 1),
            EndDate = new DateTime(2020, 12, 31),
            Course = "Course T",
            Certificate = "Course T",
            InstitutionId = institution.Id,
            CertificationType = CertificationType.Training
        });

        //Assert
        var result = await _appService.GetAll(new GetAllEmployeeCertificationsInput { EmployeeId = employee.Id });
        result.Items[0].CertificationType.ShouldBe(CertificationType.Training);
        var forEdit = await _appService.GetEmployeeCertificationForEdit(new EntityDto(result.Items[0].Id));
        forEdit.EmployeeCertification.CertificationType.ShouldBe(CertificationType.Training);
    }

    [Fact]
    public async Task Should_Default_Certification_Type_To_Professional()
    {
        //Arrange
        var employee = CreateTestEmployee("CE710");
        var institution = CreateTestInstitution("I710");

        //Act
        await _appService.CreateOrEdit(new CreateOrEditEmployeeCertificationDto
        {
            EmployeeId = employee.Id,
            StartDate = new DateTime(2020, 1, 1),
            EndDate = new DateTime(2020, 12, 31),
            Course = "Course P",
            Certificate = "Course P",
            InstitutionId = institution.Id
        });

        //Assert
        var result = await _appService.GetAll(new GetAllEmployeeCertificationsInput { EmployeeId = employee.Id });
        result.Items[0].CertificationType.ShouldBe(CertificationType.Professional);
    }

    [Fact]
    public async Task Should_Filter_By_Certification_Type()
    {
        //Arrange
        var employee = CreateTestEmployee("CE720");
        var institution = CreateTestInstitution("I720");
        foreach (var type in new[] { CertificationType.Professional, CertificationType.Training })
        {
            await _appService.CreateOrEdit(new CreateOrEditEmployeeCertificationDto
            {
                EmployeeId = employee.Id,
                StartDate = new DateTime(2020, 1, 1),
                EndDate = new DateTime(2020, 12, 31),
                Course = "Course " + type,
                Certificate = "Course " + type,
                InstitutionId = institution.Id,
                CertificationType = type
            });
        }

        //Act
        var result = await _appService.GetAll(new GetAllEmployeeCertificationsInput
        {
            EmployeeId = employee.Id,
            CertificationType = CertificationType.Training
        });

        //Assert
        result.TotalCount.ShouldBe(1);
        result.Items[0].Course.ShouldBe("Course Training");
    }

    private static CreateOrEditEmployeeCertificationDto NewInput(int employeeId, int institutionId, string certificate, int? id = null)
    {
        return new CreateOrEditEmployeeCertificationDto
        {
            Id = id,
            EmployeeId = employeeId,
            StartDate = new DateTime(2026, 1, 1),
            EndDate = new DateTime(9999, 12, 31),
            Course = "Course " + certificate,
            InstitutionId = institutionId,
            Duration = "3 months",
            Certificate = certificate,
            Grade = "Pass"
        };
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public async Task Should_Reject_A_Blank_Certificate(string certificate)
    {
        //Arrange
        var employee = CreateTestEmployee("CE800");
        var institution = CreateTestInstitution("I800");

        //Act & Assert
        await Should.ThrowAsync<AbpValidationException>(() =>
            _appService.CreateOrEdit(NewInput(employee.Id, institution.Id, certificate)));
    }

    [Fact]
    public async Task Should_Reject_A_Blank_Employee()
    {
        var institution = CreateTestInstitution("I805");

        await Should.ThrowAsync<UserFriendlyException>(() =>
            _appService.CreateOrEdit(NewInput(0, institution.Id, "PMP")));
    }

    [Fact]
    public async Task Should_Reject_A_Blank_Institution()
    {
        var employee = CreateTestEmployee("CE806");

        await Should.ThrowAsync<UserFriendlyException>(() =>
            _appService.CreateOrEdit(NewInput(employee.Id, 0, "PMP")));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Should_Reject_A_Blank_Start_Or_End_Date(bool blankStart)
    {
        //Arrange
        var employee = CreateTestEmployee("CE807");
        var institution = CreateTestInstitution("I807");
        var input = NewInput(employee.Id, institution.Id, "PMP");
        if (blankStart)
        {
            input.StartDate = default;
        }
        else
        {
            input.EndDate = default;
        }

        //Act & Assert
        await Should.ThrowAsync<UserFriendlyException>(() => _appService.CreateOrEdit(input));
    }

    [Fact]
    public async Task Should_Reject_The_Same_Certificate_Twice_For_An_Employee()
    {
        //Arrange
        var employee = CreateTestEmployee("CE810");
        var institution = CreateTestInstitution("I810");
        await _appService.CreateOrEdit(NewInput(employee.Id, institution.Id, "PMP"));

        //Act
        var exception = await Should.ThrowAsync<UserFriendlyException>(() =>
            _appService.CreateOrEdit(NewInput(employee.Id, institution.Id, "PMP")));

        //Assert
        exception.Message.ShouldContain("CE810 - F L");
        exception.Message.ShouldContain("PMP");
    }

    [Fact]
    public async Task Should_Reject_Changing_A_Record_To_A_Certificate_The_Employee_Already_Has()
    {
        //Arrange
        var employee = CreateTestEmployee("CE811");
        var institution = CreateTestInstitution("I811");
        await _appService.CreateOrEdit(NewInput(employee.Id, institution.Id, "PMP"));
        await _appService.CreateOrEdit(NewInput(employee.Id, institution.Id, "CPP"));
        var list = await _appService.GetAll(new GetAllEmployeeCertificationsInput { EmployeeId = employee.Id, Filter = "CPP" });

        //Act & Assert
        await Should.ThrowAsync<UserFriendlyException>(() =>
            _appService.CreateOrEdit(NewInput(employee.Id, institution.Id, "PMP", list.Items[0].Id)));
    }

    [Fact]
    public async Task Should_Save_An_Unchanged_Record_Again()
    {
        //Arrange
        var employee = CreateTestEmployee("CE812");
        var institution = CreateTestInstitution("I812");
        await _appService.CreateOrEdit(NewInput(employee.Id, institution.Id, "PMP"));
        var list = await _appService.GetAll(new GetAllEmployeeCertificationsInput { EmployeeId = employee.Id });

        //Act & Assert
        await Should.NotThrowAsync(() =>
            _appService.CreateOrEdit(NewInput(employee.Id, institution.Id, "PMP", list.Items[0].Id)));
    }

    [Fact]
    public async Task Should_Allow_The_Same_Certificate_For_Another_Employee()
    {
        //Arrange
        var first = CreateTestEmployee("CE813");
        var second = CreateTestEmployee("CE814");
        var institution = CreateTestInstitution("I813");
        await _appService.CreateOrEdit(NewInput(first.Id, institution.Id, "PMP"));

        //Act & Assert
        await Should.NotThrowAsync(() => _appService.CreateOrEdit(NewInput(second.Id, institution.Id, "PMP")));
    }

    [Fact]
    public async Task Should_Calculate_Code_Certificate()
    {
        //Arrange
        var employee = CreateTestEmployee("CE820");
        var institution = CreateTestInstitution("I820");
        await _appService.CreateOrEdit(NewInput(employee.Id, institution.Id, "PMP"));

        //Act
        var list = await _appService.GetAll(new GetAllEmployeeCertificationsInput { EmployeeId = employee.Id });

        //Assert
        list.Items[0].CodeCertificate.ShouldBe("CE820-PMP");
    }

    [Theory]
    [InlineData("E1", "PMP", "E1-PMP")]
    [InlineData("E1", null, "E1")]
    [InlineData("E1", "", "E1")]
    [InlineData(null, "PMP", "PMP")]
    [InlineData("", null, "")]
    public void Should_Calculate_Code_Certificate_From_Whichever_Part_Is_Filled(string code, string certificate, string expected)
    {
        new EmployeeCertification { Employee = new Employee { Code = code }, Certificate = certificate }
            .GetCodeCertificate().ShouldBe(expected);
    }

    [Theory]
    [InlineData("CE830")]
    [InlineData("Course ZCERT")]
    [InlineData("ZCERT")]
    [InlineData("I830")]
    public async Task Should_Search_Across_Employees_By_The_List_Columns(string filter)
    {
        //Arrange
        var employee = CreateTestEmployee("CE830");
        var other = CreateTestEmployee("CE831");
        var institution = CreateTestInstitution("I830");
        var otherInstitution = CreateTestInstitution("I831");
        await _appService.CreateOrEdit(NewInput(employee.Id, institution.Id, "ZCERT"));
        await _appService.CreateOrEdit(NewInput(other.Id, otherInstitution.Id, "OTHER"));

        //Act
        var result = await _appService.GetAll(new GetAllEmployeeCertificationsInput { Filter = filter });

        //Assert
        result.TotalCount.ShouldBe(1);
        result.Items[0].EmployeeCode.ShouldBe("CE830");
        result.Items[0].EmployeeFullNameEn.ShouldBe("F L");
        result.Items[0].InstitutionName.ShouldBe("I830");
    }

    [Fact]
    public async Task Should_Name_The_Employee_For_Edit()
    {
        //Arrange
        var employee = CreateTestEmployee("CE840");
        var institution = CreateTestInstitution("I840");
        await _appService.CreateOrEdit(NewInput(employee.Id, institution.Id, "PMP"));
        var list = await _appService.GetAll(new GetAllEmployeeCertificationsInput { EmployeeId = employee.Id });

        //Act
        var result = await _appService.GetEmployeeCertificationForEdit(new EntityDto(list.Items[0].Id));

        //Assert
        result.EmployeeCode.ShouldBe("CE840");
        result.EmployeeFullNameEn.ShouldBe("F L");
        result.EmployeeCertification.EndDate.ShouldBe(new DateTime(9999, 12, 31));
    }

    [Fact]
    public async Task Should_Offer_Every_Employee_And_Filter_The_Lookup()
    {
        //Arrange
        var employee = CreateTestEmployee("CE850");
        CreateTestEmployee("CE851");

        //Act
        var all = await _appService.GetEmployeesForLookup(new GetEmployeeCertificationEmployeesInput());
        var filtered = await _appService.GetEmployeesForLookup(new GetEmployeeCertificationEmployeesInput { Filter = "CE850" });

        //Assert
        all.Items.ShouldContain(e => e.Code == "CE850");
        all.Items.ShouldContain(e => e.Code == "CE851");
        filtered.Items.Count.ShouldBe(1);
        filtered.Items[0].Id.ShouldBe(employee.Id);
    }

    [Fact]
    public void Should_Register_The_Certification_Screen_With_A_Unique_Code_And_Permission()
    {
        //Act
        var screen = HCMv3.Navigation.ScreenCatalog.All.Single(s => s.Route == "/app/admin/employee-certifications");

        //Assert
        screen.Code.ShouldBe("SPA046");
        HCMv3.Navigation.ScreenCatalog.All.Count(s => s.Code == screen.Code).ShouldBe(1);
        Resolve<Abp.Authorization.IPermissionManager>()
            .GetPermissionOrNull(HCMv3.Authorization.AppPermissions.Pages_PersonnelAdministration_EmployeeCertifications)
            .ShouldNotBeNull();
    }
}
