using System;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Abp.Application.Services.Dto;
using Abp.Domain.Uow;
using HCMv3.GeneralMasterInfo;
using HCMv3.PersonnelAdministration;
using HCMv3.PersonnelAdministration.Dto;
using HCMv3.Storage;
using Shouldly;
using Xunit;

namespace HCMv3.Tests.PersonnelAdministration;

// ReSharper disable once InconsistentNaming
public class EmployeeEducationsAppService_Tests : AppTestBase
{
    private readonly IEmployeeEducationsAppService _appService;

    public EmployeeEducationsAppService_Tests()
    {
        LoginAsDefaultTenantAdmin();
        _appService = Resolve<IEmployeeEducationsAppService>();
    }

    private static readonly DateTime OpenEnded = new(9999, 12, 31);

    private Task AddAsync(Employee employee, Education education, EducationBranch branch, DateTime startDate, string grade = null)
    {
        return _appService.CreateOrEdit(new CreateOrEditEmployeeEducationDto
        {
            EmployeeId = employee.Id,
            StartDate = startDate,
            EducationId = education.Id,
            EducationBranchId = branch.Id,
            Grade = grade
        });
    }

    /// <summary>The employee's records, oldest Effective Date first.</summary>
    private async Task<EmployeeEducationDto[]> ListAsync(Employee employee)
    {
        var result = await _appService.GetAll(new GetAllEmployeeEducationsInput { EmployeeId = employee.Id, Sorting = "StartDate ASC" });
        return result.Items.ToArray();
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

    private Education CreateTestEducation(string code)
    {
        Education education = null;
        UsingDbContext(context =>
        {
            education = context.Set<Education>().Add(new Education
            {
                TenantId = AbpSession.TenantId ?? 1,
                Code = code,
                NameEn = code,
                NameAr = code
            }).Entity;
        });
        return education;
    }

    private EducationBranch CreateTestEducationBranch(string code)
    {
        EducationBranch branch = null;
        UsingDbContext(context =>
        {
            branch = context.Set<EducationBranch>().Add(new EducationBranch
            {
                TenantId = AbpSession.TenantId ?? 1,
                Code = code,
                NameEn = code,
                NameAr = code
            }).Entity;
        });
        return branch;
    }

    [Fact]
    public async Task Should_Create_EmployeeEducation()
    {
        //Arrange
        var employee = CreateTestEmployee("EDU100");
        var education = CreateTestEducation("E100");
        var branch = CreateTestEducationBranch("EB100");

        //Act
        await AddAsync(employee, education, branch, new DateTime(2015, 9, 1), "A");

        //Assert
        var item = (await ListAsync(employee)).ShouldHaveSingleItem();
        item.EducationId.ShouldBe(education.Id);
        item.EducationBranchId.ShouldBe(branch.Id);
        item.EmployeeCode.ShouldBe("EDU100");
        item.Grade.ShouldBe("A");
    }

    [Fact]
    public async Task Should_Leave_Only_Record_Open_Ended()
    {
        //Arrange
        var employee = CreateTestEmployee("EDU150");

        //Act
        await AddAsync(employee, CreateTestEducation("E150"), CreateTestEducationBranch("EB150"), new DateTime(2015, 9, 1));

        //Assert
        (await ListAsync(employee)).ShouldHaveSingleItem().EndDate.ShouldBe(OpenEnded);
    }

    [Fact]
    public async Task Should_End_Earlier_Record_The_Day_Before_The_Next_Effective_Date()
    {
        //Arrange
        var employee = CreateTestEmployee("EDU160");
        var education = CreateTestEducation("E160");
        var branch = CreateTestEducationBranch("EB160");
        await AddAsync(employee, education, branch, new DateTime(2015, 9, 1));

        //Act
        await AddAsync(employee, education, branch, new DateTime(2019, 6, 15));

        //Assert
        var items = await ListAsync(employee);
        items.Length.ShouldBe(2);
        items[0].EndDate.ShouldBe(new DateTime(2019, 6, 14));
        items[1].EndDate.ShouldBe(OpenEnded);
    }

    [Fact]
    public async Task Should_Rechain_When_A_Record_Is_Inserted_Between_Two_Others()
    {
        //Arrange
        var employee = CreateTestEmployee("EDU170");
        var education = CreateTestEducation("E170");
        var branch = CreateTestEducationBranch("EB170");
        await AddAsync(employee, education, branch, new DateTime(2010, 1, 1));
        await AddAsync(employee, education, branch, new DateTime(2020, 1, 1));

        //Act
        await AddAsync(employee, education, branch, new DateTime(2015, 1, 1));

        //Assert
        var items = await ListAsync(employee);
        items[0].EndDate.ShouldBe(new DateTime(2014, 12, 31));
        items[1].EndDate.ShouldBe(new DateTime(2019, 12, 31));
        items[2].EndDate.ShouldBe(OpenEnded);
    }

    [Fact]
    public async Task Should_Rechain_When_Effective_Date_Is_Changed()
    {
        //Arrange
        var employee = CreateTestEmployee("EDU180");
        var education = CreateTestEducation("E180");
        var branch = CreateTestEducationBranch("EB180");
        await AddAsync(employee, education, branch, new DateTime(2010, 1, 1));
        await AddAsync(employee, education, branch, new DateTime(2020, 1, 1));
        var later = (await ListAsync(employee))[1];

        //Act
        await _appService.CreateOrEdit(new CreateOrEditEmployeeEducationDto
        {
            Id = later.Id,
            EmployeeId = employee.Id,
            StartDate = new DateTime(2018, 3, 10),
            EducationId = education.Id,
            EducationBranchId = branch.Id
        });

        //Assert
        var items = await ListAsync(employee);
        items[0].EndDate.ShouldBe(new DateTime(2018, 3, 9));
        items[1].EndDate.ShouldBe(OpenEnded);
    }

    [Fact]
    public async Task Should_Reopen_Previous_Record_When_Latest_Is_Deleted()
    {
        //Arrange
        var employee = CreateTestEmployee("EDU190");
        var education = CreateTestEducation("E190");
        var branch = CreateTestEducationBranch("EB190");
        await AddAsync(employee, education, branch, new DateTime(2010, 1, 1));
        await AddAsync(employee, education, branch, new DateTime(2020, 1, 1));
        var latest = (await ListAsync(employee))[1];

        //Act
        await _appService.Delete(new EntityDto(latest.Id));

        //Assert
        (await ListAsync(employee)).ShouldHaveSingleItem().EndDate.ShouldBe(OpenEnded);
    }

    [Fact]
    public async Task Should_Give_Records_Sharing_An_Effective_Date_The_Same_End_Date()
    {
        //Arrange - legacy has no duplicate-date rule for education
        var employee = CreateTestEmployee("EDU195");
        var education = CreateTestEducation("E195");
        var branch = CreateTestEducationBranch("EB195");
        await AddAsync(employee, education, branch, new DateTime(2010, 1, 1));
        await AddAsync(employee, education, branch, new DateTime(2010, 1, 1));

        //Act
        await AddAsync(employee, education, branch, new DateTime(2012, 1, 1));

        //Assert
        var items = await ListAsync(employee);
        items.Length.ShouldBe(3);
        items[0].EndDate.ShouldBe(new DateTime(2011, 12, 31));
        items[1].EndDate.ShouldBe(new DateTime(2011, 12, 31));
        items[2].EndDate.ShouldBe(OpenEnded);
    }

    [Fact]
    public async Task Should_Chain_Each_Employee_Separately()
    {
        //Arrange
        var first = CreateTestEmployee("EDU196");
        var second = CreateTestEmployee("EDU197");
        var education = CreateTestEducation("E196");
        var branch = CreateTestEducationBranch("EB196");
        await AddAsync(first, education, branch, new DateTime(2010, 1, 1));

        //Act
        await AddAsync(second, education, branch, new DateTime(2020, 1, 1));

        //Assert
        (await ListAsync(first)).ShouldHaveSingleItem().EndDate.ShouldBe(OpenEnded);
        (await ListAsync(second)).ShouldHaveSingleItem().EndDate.ShouldBe(OpenEnded);
    }

    [Fact]
    public async Task Should_Get_EmployeeEducation_For_Edit()
    {
        //Arrange
        var employee = CreateTestEmployee("EDU200");
        var education = CreateTestEducation("E200");
        await AddAsync(employee, education, CreateTestEducationBranch("EB200"), new DateTime(2015, 9, 1));
        var id = (await ListAsync(employee))[0].Id;

        //Act
        var result = await _appService.GetEmployeeEducationForEdit(new EntityDto(id));

        //Assert
        result.EmployeeEducation.ShouldNotBeNull();
        result.EmployeeEducation.EducationId.ShouldBe(education.Id);
        result.EmployeeEducation.StartDate.ShouldBe(new DateTime(2015, 9, 1));
        result.EmployeeCode.ShouldBe("EDU200");
        result.EmployeeFullNameEn.ShouldBe("F L");
    }

    [Fact]
    public async Task Should_Update_EmployeeEducation()
    {
        //Arrange
        var employee = CreateTestEmployee("EDU300");
        var education = CreateTestEducation("E300");
        var branch = CreateTestEducationBranch("EB300");
        await AddAsync(employee, education, branch, new DateTime(2015, 9, 1), "B");
        var id = (await ListAsync(employee))[0].Id;

        //Act
        await _appService.CreateOrEdit(new CreateOrEditEmployeeEducationDto
        {
            Id = id,
            EmployeeId = employee.Id,
            StartDate = new DateTime(2015, 9, 1),
            EducationId = education.Id,
            EducationBranchId = branch.Id,
            Grade = "A+",
            Location = "Kuwait City",
            DurationOfCourse = 4,
            YearOfPassing = "2019"
        });

        //Assert
        var result = (await _appService.GetEmployeeEducationForEdit(new EntityDto(id))).EmployeeEducation;
        result.Grade.ShouldBe("A+");
        result.Location.ShouldBe("Kuwait City");
        result.DurationOfCourse.ShouldBe(4);
        result.YearOfPassing.ShouldBe("2019");
    }

    [Fact]
    public async Task Should_Delete_EmployeeEducation()
    {
        //Arrange
        var employee = CreateTestEmployee("EDU400");
        await AddAsync(employee, CreateTestEducation("E400"), CreateTestEducationBranch("EB400"), new DateTime(2015, 9, 1));
        var id = (await ListAsync(employee))[0].Id;

        //Act
        await _appService.Delete(new EntityDto(id));

        //Assert
        (await ListAsync(employee)).ShouldBeEmpty();
    }

    [Fact]
    public async Task Should_Delete_Attachments_With_The_Record()
    {
        //Arrange
        var employee = CreateTestEmployee("EDU450");
        await AddAsync(employee, CreateTestEducation("E450"), CreateTestEducationBranch("EB450"), new DateTime(2015, 9, 1));
        var id = (await ListAsync(employee))[0].Id;

        var attachments = Resolve<IAttachmentManager>();
        var unitOfWorkManager = Resolve<IUnitOfWorkManager>();
        using (var uow = unitOfWorkManager.Begin())
        {
            await attachments.AddAsync(EmployeeEducationAttachmentOwnerPolicy.Type, id.ToString(), "degree.pdf", Encoding.ASCII.GetBytes("certificate"));
            await uow.CompleteAsync();
        }

        //Act
        await _appService.Delete(new EntityDto(id));

        //Assert
        using (unitOfWorkManager.Begin())
        {
            (await attachments.GetListAsync(EmployeeEducationAttachmentOwnerPolicy.Type, id.ToString())).ShouldBeEmpty();
        }
    }

    [Fact]
    public async Task Should_Filter_List_By_Employee_Code()
    {
        //Arrange
        var wanted = CreateTestEmployee("EDUFLT1");
        var other = CreateTestEmployee("EDUOTH2");
        var education = CreateTestEducation("E500");
        var branch = CreateTestEducationBranch("EB500");
        await AddAsync(wanted, education, branch, new DateTime(2015, 9, 1));
        await AddAsync(other, education, branch, new DateTime(2015, 9, 1));

        //Act
        var result = await _appService.GetAll(new GetAllEmployeeEducationsInput { Filter = "EDUFLT1" });

        //Assert
        result.Items.ShouldHaveSingleItem().EmployeeId.ShouldBe(wanted.Id);
    }

    [Fact]
    public async Task Should_Return_Employees_For_Lookup()
    {
        //Arrange
        var employee = CreateTestEmployee("EDULKP1");

        //Act
        var result = await _appService.GetEmployeesForLookup(new GetEmployeeEducationEmployeesInput { Filter = "EDULKP1" });

        //Assert
        var item = result.Items.ShouldHaveSingleItem();
        item.Id.ShouldBe(employee.Id);
        item.Code.ShouldBe("EDULKP1");
        item.NameEn.ShouldBe("F L");
    }
}
