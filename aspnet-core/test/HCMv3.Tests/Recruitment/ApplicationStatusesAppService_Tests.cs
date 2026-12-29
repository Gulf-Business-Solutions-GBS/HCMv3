using System;
using System.Linq;
using System.Threading.Tasks;
using Abp.UI;
using HCMv3.PersonnelAdministration;
using HCMv3.PersonnelAdministration.Services;
using HCMv3.Recruitment;
using HCMv3.Recruitment.Dto;
using NSubstitute;
using Shouldly;
using Xunit;

namespace HCMv3.Tests.Recruitment;

// ReSharper disable once InconsistentNaming
public class ApplicationStatusesAppService_Tests : RecruitmentAppServiceTestBase
{
    private readonly IEmployeeUserProvisioner _employeeUserProvisioner = Substitute.For<IEmployeeUserProvisioner>();

    private ApplicationStatusesAppService CreateAppService()
    {
        var employeeRepository = FakeRepository.For<Employee>(Context);

        return CreateService(() => new ApplicationStatusesAppService(
            FakeRepository.For<ApplicationStatus>(Context),
            FakeRepository.For<ApplicantCV>(Context),
            employeeRepository,
            new EmployeeCodeGenerator(employeeRepository, FakeRepository.For<HCMv3.GeneralMasterInfo.NumberSeries>(Context)),
            new EmployeeValidator(employeeRepository, FakeRepository.For<HCMv3.PayrollManagement.SalaryRegister>(Context)),
            FakeRepository.For<HCMv3.GeneralMasterInfo.City>(Context),
            // The real one is covered by EmployeeUserProvisioner_Tests; here it only has to be called.
            _employeeUserProvisioner));
    }

    /// <summary>An applicant with all four name parts in both languages and the dates Joined requires.</summary>
    private int CreateJoinableApplicantCV()
    {
        var applicantId = CreateApplicant();
        var applicant = Context.Applicants.Single(a => a.Id == applicantId);
        applicant.FirstNameEn = "John";
        applicant.SecondNameEn = "Paul";
        applicant.ThirdNameEn = "George";
        applicant.LastNameEn = "Doe";
        applicant.FirstNameAr = "جون";
        applicant.SecondNameAr = "بول";
        applicant.ThirdNameAr = "جورج";
        applicant.LastNameAr = "دو";
        applicant.JoiningDate = new DateTime(2026, 1, 1);
        applicant.ProbationEndDate = new DateTime(2026, 4, 1);
        Context.SaveChanges();

        return CreateApplicantCV(applicantId);
    }

    [Fact]
    public async Task Should_Create_And_Retrieve_ApplicationStatus()
    {
        var applicantCVId = CreateApplicantCV();
        var service = CreateAppService();

        await service.CreateOrEdit(new CreateOrEditApplicationStatusDto
        {
            ApplicantCVId = applicantCVId,
            AppStatus = AppStatus.Applied
        });

        var result = await service.GetAll(new GetAllApplicationStatusesInput());
        result.TotalCount.ShouldBe(1);
        result.Items[0].AppStatus.ShouldBe(AppStatus.Applied);
    }

    [Theory]
    [InlineData(AppStatus.Interview2)]
    [InlineData(AppStatus.Interview3)]
    [InlineData(AppStatus.OfferAccepted)]
    [InlineData(AppStatus.OfferAcceptedNoShow)]
    [InlineData(AppStatus.RejectOffer)]
    [InlineData(AppStatus.OnHold)]
    [InlineData(AppStatus.InternalHire)]
    public async Task Should_Save_Each_Of_The_Later_Legacy_Statuses(AppStatus status)
    {
        var applicantCVId = CreateApplicantCV();
        var service = CreateAppService();

        await service.CreateOrEdit(new CreateOrEditApplicationStatusDto { ApplicantCVId = applicantCVId, AppStatus = status });

        (await service.GetAll(new GetAllApplicationStatusesInput())).Items.Single().AppStatus.ShouldBe(status);
        Context.Employees.Any(e => e.FirstNameEn == "John").ShouldBeFalse();
    }

    [Fact]
    public void Should_List_Every_Status_Once_In_The_Legacy_Display_Order()
    {
        AppStatusOrder.Display.Length.ShouldBe(Enum.GetValues(typeof(AppStatus)).Length);
        AppStatusOrder.Display.Distinct().Count().ShouldBe(AppStatusOrder.Display.Length);
        AppStatusOrder.Display.Take(6).ShouldBe(new[]
        {
            AppStatus.Applied, AppStatus.Shortlisted, AppStatus.Interviewed,
            AppStatus.Interview2, AppStatus.Interview3, AppStatus.JobOffer
        });
        AppStatusOrder.Display.Last().ShouldBe(AppStatus.InternalHire);
    }

    [Fact]
    public async Task Should_List_The_Job_Title_Cv_Name_And_Four_Part_Applicant_Name()
    {
        var applicantCVId = CreateJoinableApplicantCV();
        var cv = Context.ApplicantCVs.Single(c => c.Id == applicantCVId);
        cv.CVName = "Main CV";
        Context.Applicants.Single(a => a.Id == cv.ApplicantId).Email = "john@example.com";
        var jobTitle = new HCMv3.OrganizationManagement.JobTitle { TenantId = AbpSession.TenantId ?? 1, NameEn = "Accountant", NameAr = "محاسب" };
        Context.JobTitles.Add(jobTitle);
        Context.SaveChanges();
        var vacancy = new Vacancy { TenantId = AbpSession.TenantId ?? 1, VacancyTitle = "Senior Accountant", JobTitleId = jobTitle.Id };
        Context.Vacancies.Add(vacancy);
        Context.SaveChanges();
        var service = CreateAppService();

        await service.CreateOrEdit(new CreateOrEditApplicationStatusDto
        {
            VacancyId = vacancy.Id,
            ApplicantCVId = applicantCVId,
            AppStatus = AppStatus.Shortlisted
        });

        var item = (await service.GetAll(new GetAllApplicationStatusesInput())).Items.Single();

        item.VacancyJobTitleNameEn.ShouldBe("Accountant");
        item.VacancyJobTitleNameAr.ShouldBe("محاسب");
        item.CVName.ShouldBe("Main CV");
        item.EmailCVName.ShouldBe("john@example.com-Main CV");
        item.ApplicantFullNameEn.ShouldBe("John Paul George Doe");
        item.ApplicantFullNameAr.ShouldBe("جون بول جورج دو");
    }

    [Theory]
    [InlineData(null, "Main CV", "Main CV")]
    [InlineData("a@b.com", null, "a@b.com")]
    [InlineData("a@b.com", "Main CV", "a@b.com-Main CV")]
    [InlineData(null, null, "")]
    public void Should_Build_The_Email_Cv_Name_Like_Legacy(string email, string cvName, string expected)
    {
        ApplicantCV.BuildEmailCVName(email, cvName).ShouldBe(expected);
    }

    [Fact]
    public async Task Should_Set_The_Birth_Place_From_The_Matching_City_When_Joined()
    {
        var applicantCVId = CreateJoinableApplicantCV();
        var cv = Context.ApplicantCVs.Single(c => c.Id == applicantCVId);
        Context.Applicants.Single(a => a.Id == cv.ApplicantId).PlaceOfBirth = "Kuwait City";
        var city = new HCMv3.GeneralMasterInfo.City { TenantId = AbpSession.TenantId ?? 1, NameEn = "Kuwait City", NameAr = "مدينة الكويت" };
        Context.Cities.Add(city);
        Context.SaveChanges();
        var service = CreateAppService();

        await service.CreateOrEdit(new CreateOrEditApplicationStatusDto { ApplicantCVId = applicantCVId, AppStatus = AppStatus.Joined });

        Context.Employees.Single(e => e.FirstNameEn == "John").BirthPlaceId.ShouldBe(city.Id);
    }

    [Fact]
    public async Task Should_Leave_The_Birth_Place_Empty_When_No_City_Matches()
    {
        var applicantCVId = CreateJoinableApplicantCV();
        var cv = Context.ApplicantCVs.Single(c => c.Id == applicantCVId);
        Context.Applicants.Single(a => a.Id == cv.ApplicantId).PlaceOfBirth = "Nowhere";
        Context.SaveChanges();
        var service = CreateAppService();

        await service.CreateOrEdit(new CreateOrEditApplicationStatusDto { ApplicantCVId = applicantCVId, AppStatus = AppStatus.Joined });

        Context.Employees.Single(e => e.FirstNameEn == "John").BirthPlaceId.ShouldBeNull();
    }

    [Fact]
    public async Task Should_Create_Employee_When_Status_Becomes_Joined()
    {
        var applicantCVId = CreateJoinableApplicantCV();
        var service = CreateAppService();

        await service.CreateOrEdit(new CreateOrEditApplicationStatusDto
        {
            ApplicantCVId = applicantCVId,
            AppStatus = AppStatus.Joined
        });

        var employee = Context.Employees.SingleOrDefault(e => e.FirstNameEn == "John");
        employee.ShouldNotBeNull();
        employee.JoiningDate.ShouldBe(new DateTime(2026, 1, 1));
    }

    [Fact]
    public async Task Should_Ask_For_A_Login_ID_And_A_User_For_The_New_Employee_When_Joined()
    {
        var applicantCVId = CreateJoinableApplicantCV();
        var service = CreateAppService();

        await service.CreateOrEdit(new CreateOrEditApplicationStatusDto
        {
            ApplicantCVId = applicantCVId,
            AppStatus = AppStatus.Joined
        });

        _employeeUserProvisioner.Received(1).AssignLoginIdIfEmpty(Arg.Is<Employee>(e => e.FirstNameEn == "John"));
        await _employeeUserProvisioner.Received(1).EnsureUserAsync(Arg.Is<Employee>(e => e.FirstNameEn == "John"));
    }

    [Fact]
    public async Task Should_Build_Full_Names_From_All_Name_Parts_When_Joined()
    {
        var applicantCVId = CreateJoinableApplicantCV();
        var service = CreateAppService();

        await service.CreateOrEdit(new CreateOrEditApplicationStatusDto
        {
            ApplicantCVId = applicantCVId,
            AppStatus = AppStatus.Joined
        });

        var employee = Context.Employees.Single(e => e.FirstNameEn == "John");
        employee.FullNameEn.ShouldBe("John Paul George Doe");
        employee.FullNameAr.ShouldBe("جون بول جورج دو");
    }

    [Fact]
    public async Task Should_Assign_Next_Employee_Code_When_Joined()
    {
        var existingEmployeeId = CreateEmployee();
        Context.Employees.Single(e => e.Id == existingEmployeeId).Code = "41";
        Context.SaveChanges();

        var applicantCVId = CreateJoinableApplicantCV();
        var service = CreateAppService();

        await service.CreateOrEdit(new CreateOrEditApplicationStatusDto
        {
            ApplicantCVId = applicantCVId,
            AppStatus = AppStatus.Joined
        });

        var employee = Context.Employees.Single(e => e.FirstNameEn == "John");
        employee.Code.ShouldNotBeNullOrWhiteSpace();
        employee.Code.ShouldBe("42");
    }

    [Fact]
    public async Task Should_Not_Create_Second_Employee_When_Joined_Is_Saved_Again()
    {
        var applicantCVId = CreateJoinableApplicantCV();
        var service = CreateAppService();

        await service.CreateOrEdit(new CreateOrEditApplicationStatusDto
        {
            ApplicantCVId = applicantCVId,
            AppStatus = AppStatus.Joined
        });
        var statusId = Context.ApplicationStatuses.Single().Id;

        await service.CreateOrEdit(new CreateOrEditApplicationStatusDto
        {
            Id = statusId,
            ApplicantCVId = applicantCVId,
            AppStatus = AppStatus.Joined
        });

        Context.Employees.Count(e => e.FirstNameEn == "John").ShouldBe(1);
    }

    [Fact]
    public async Task Should_Reject_Joined_When_An_Active_Employee_Has_The_Same_Civil_Id()
    {
        var existingEmployeeId = CreateEmployee();
        var existing = Context.Employees.Single(e => e.Id == existingEmployeeId);
        existing.CivilID = 123456789012; // same as CreateApplicant's
        existing.Status = EmployeeStatus.Active;
        Context.SaveChanges();

        var applicantCVId = CreateJoinableApplicantCV();
        var service = CreateAppService();

        await Should.ThrowAsync<UserFriendlyException>(() => service.CreateOrEdit(new CreateOrEditApplicationStatusDto
        {
            ApplicantCVId = applicantCVId,
            AppStatus = AppStatus.Joined
        }));

        Context.Employees.Any(e => e.FirstNameEn == "John").ShouldBeFalse();
    }

    [Fact]
    public async Task Should_Reject_Joined_When_Joining_Date_Is_Not_After_Birth_Date()
    {
        var applicantCVId = CreateJoinableApplicantCV();
        var applicant = Context.ApplicantCVs.Where(c => c.Id == applicantCVId).Select(c => c.Applicant).Single();
        applicant.JoiningDate = applicant.BirthDate;
        Context.SaveChanges();

        var service = CreateAppService();

        await Should.ThrowAsync<UserFriendlyException>(() => service.CreateOrEdit(new CreateOrEditApplicationStatusDto
        {
            ApplicantCVId = applicantCVId,
            AppStatus = AppStatus.Joined
        }));

        Context.Employees.Any(e => e.FirstNameEn == "John").ShouldBeFalse();
    }

    [Fact]
    public async Task Should_Reject_Joined_When_Applicant_Has_No_Nationality()
    {
        var applicantCVId = CreateJoinableApplicantCV();
        var applicant = Context.ApplicantCVs.Where(c => c.Id == applicantCVId).Select(c => c.Applicant).Single();
        applicant.NationalityId = null;
        Context.SaveChanges();

        var service = CreateAppService();

        await Should.ThrowAsync<UserFriendlyException>(() => service.CreateOrEdit(new CreateOrEditApplicationStatusDto
        {
            ApplicantCVId = applicantCVId,
            AppStatus = AppStatus.Joined
        }));

        Context.Employees.Any(e => e.FirstNameEn == "John").ShouldBeFalse();
    }

    [Fact]
    public async Task Should_Return_The_Applicant_Summary_Of_An_Application()
    {
        var applicantId = CreateApplicant("Sara", "sara@example.com");
        var applicantCVId = CreateApplicantCV(applicantId);
        var service = CreateAppService();
        await service.CreateOrEdit(new CreateOrEditApplicationStatusDto { ApplicantCVId = applicantCVId, AppStatus = AppStatus.Shortlisted });
        var id = Context.ApplicationStatuses.Single(a => a.ApplicantCVId == applicantCVId).Id;

        var summary = await service.GetApplicationStatusSummary(new Abp.Application.Services.Dto.EntityDto(id));

        summary.Id.ShouldBe(id);
        summary.AppStatus.ShouldBe(AppStatus.Shortlisted);
        summary.ApplicantId.ShouldBe(applicantId);
        summary.ApplicantFullNameEn.ShouldBe("Sara Doe");
        summary.ApplicantFullNameAr.ShouldBe("ف دو");
        summary.Email.ShouldBe("sara@example.com");
        summary.NationalityNameEn.ShouldBe("N");
        summary.CVUploadDate.ShouldBe(new DateTime(2026, 1, 1));
    }

    [Fact]
    public async Task Should_Return_A_Summary_Without_Applicant_When_No_CV_Is_Linked()
    {
        var service = CreateAppService();
        await service.CreateOrEdit(new CreateOrEditApplicationStatusDto { AppStatus = AppStatus.Applied });
        var id = Context.ApplicationStatuses.Single().Id;

        var summary = await service.GetApplicationStatusSummary(new Abp.Application.Services.Dto.EntityDto(id));

        summary.ApplicantId.ShouldBeNull();
        summary.ApplicantFullNameEn.ShouldBeNull();
    }

    [Fact]
    public async Task Should_Throw_When_The_Application_Does_Not_Exist()
    {
        var service = CreateAppService();

        await Should.ThrowAsync<Abp.Domain.Entities.EntityNotFoundException>(
            () => service.GetApplicationStatusSummary(new Abp.Application.Services.Dto.EntityDto(999999)));
    }
}
