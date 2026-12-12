using System;
using System.Linq;
using System.Threading.Tasks;
using Abp.Application.Services.Dto;
using Abp.Authorization;
using Abp.Authorization.Users;
using Abp.Organizations;
using Abp.UI;
using HCMv3.Authorization;
using HCMv3.Authorization.Users;
using HCMv3.Ess;
using HCMv3.GeneralMasterInfo;
using HCMv3.OrganizationManagement;
using HCMv3.PersonnelAdministration;
using HCMv3.PersonnelAdministration.Dto;
using HCMv3.Storage;
using HCMv3.Storage.Dto;
using Shouldly;
using Xunit;

namespace HCMv3.Tests.PersonnelAdministration;

/// <summary>
/// The Announcements form rules of legacy <c>News</c>, and who an announcement reaches on the dashboard (legacy
/// <c>DashboardRepository.GetEmployeeDocumentsDeptWise</c>).
/// </summary>
// ReSharper disable once InconsistentNaming
public class NewsAppService_Tests : AppTestBase
{
    private readonly INewsAppService _service;

    private readonly int _newsTypeId;
    private readonly int _companyTypeId;
    private readonly int _departmentTypeId;

    // Company -> Finance -> Payroll, and Sales next to Finance.
    private readonly long _companyId;
    private readonly long _financeId;
    private readonly long _payrollId;
    private readonly long _salesId;

    public NewsAppService_Tests()
    {
        LoginAsDefaultTenantAdmin();
        _service = Resolve<INewsAppService>();

        _newsTypeId = UsingDbContext(context =>
        {
            var type = context.Set<NewsType>().Add(new NewsType { TenantId = TenantId, Code = "NWS1", NameEn = "General", NameAr = "عام" }).Entity;
            context.SaveChanges();
            return type.Id;
        });
        _companyTypeId = CreateUnitType(OrganizationUnitType.Level0Code);
        _departmentTypeId = CreateUnitType(OrganizationUnitType.Level1Code);
        _companyId = CreateUnit("90001", null, _companyTypeId);
        _financeId = CreateUnit("90001.00001", _companyId, _departmentTypeId);
        _payrollId = CreateUnit("90001.00001.00001", _financeId, _departmentTypeId);
        _salesId = CreateUnit("90001.00002", _companyId, _departmentTypeId);
    }

    private int TenantId => AbpSession.TenantId ?? 1;

    // ---------------------------------------------------------------- saving

    [Fact]
    public async Task Should_Save_Every_Field()
    {
        var id = await _service.CreateOrEdit(ValidInput());

        var row = (await _service.GetAll(new GetAllNewsInput())).Items.Single(n => n.Id == id);
        row.NewsTypeNameEn.ShouldBe("General");
        row.Title.ShouldBe("Holiday");
        row.TitleAr.ShouldBe("عطلة");
        row.OrganizationUnitTypeId.ShouldBe(_departmentTypeId);
        row.OrganizationUnitDisplayName.ShouldBe("Unit 90001.00001");
        row.SendNotification.ShouldBeTrue();
        row.SendEmail.ShouldBeTrue();
        row.Comments.ShouldBe("Closed on Sunday");
        row.CommentAr.ShouldBe("مغلق يوم الأحد");
        row.DocumentHtml.ShouldBe("<p>Closed</p>");
        row.NotificationSent.ShouldBeFalse();
    }

    [Fact]
    public async Task Should_Require_An_Announcement_Type()
    {
        var input = ValidInput();
        input.NewsTypeId = null;

        await Should.ThrowAsync<UserFriendlyException>(() => _service.CreateOrEdit(input));
    }

    [Fact]
    public async Task Should_Require_An_Organization_Unit_Type()
    {
        var input = ValidInput();
        input.OrganizationUnitTypeId = null;

        await Should.ThrowAsync<UserFriendlyException>(() => _service.CreateOrEdit(input));
    }

    [Fact]
    public async Task Should_Require_An_Organization_Unit()
    {
        var input = ValidInput();
        input.OrganizationUnitId = null;

        await Should.ThrowAsync<UserFriendlyException>(() => _service.CreateOrEdit(input));
    }

    [Fact]
    public async Task Should_Refuse_A_Unit_Of_Another_Type()
    {
        var input = ValidInput();
        input.OrganizationUnitTypeId = _companyTypeId;

        await Should.ThrowAsync<UserFriendlyException>(() => _service.CreateOrEdit(input));
    }

    [Fact]
    public async Task Should_Refuse_An_Issue_Date_After_The_Expiry_Date()
    {
        var input = ValidInput();
        input.ExpiryDate = input.IssueDate.AddDays(-1);

        await Should.ThrowAsync<UserFriendlyException>(() => _service.CreateOrEdit(input));
    }

    [Fact]
    public async Task Should_Keep_Notification_Sent_When_Edited()
    {
        var id = await _service.CreateOrEdit(ValidInput());
        UsingDbContext(context => { context.Set<News>().Single(n => n.Id == id).NotificationSent = true; });

        var edit = await _service.GetNewsForEdit(new EntityDto(id));
        edit.NotificationSent.ShouldBeTrue();
        edit.News.Title = "Holiday (updated)";
        await _service.CreateOrEdit(edit.News);

        var row = UsingDbContext(context => context.Set<News>().Single(n => n.Id == id));
        row.Title.ShouldBe("Holiday (updated)");
        row.NotificationSent.ShouldBeTrue();
    }

    [Fact]
    public async Task Should_Delete()
    {
        var id = await _service.CreateOrEdit(ValidInput());

        await _service.Delete(new EntityDto(id));

        (await _service.GetAll(new GetAllNewsInput())).Items.ShouldNotContain(n => n.Id == id);
    }

    [Fact]
    public async Task Should_Offer_Units_With_Their_Type()
    {
        var lookups = await _service.GetNewsLookups();

        lookups.NewsTypes.ShouldContain(t => t.Id == _newsTypeId);
        lookups.OrganizationUnitTypes.ShouldContain(t => t.Id == _companyTypeId);
        lookups.OrganizationUnits.Single(u => u.Id == _companyId).OrganizationUnitTypeId.ShouldBe(_companyTypeId);
        lookups.OrganizationUnits.Single(u => u.Id == _salesId).OrganizationUnitTypeId.ShouldBe(_departmentTypeId);
    }

    // ---------------------------------------------------------------- dashboard

    [Fact]
    public async Task Should_Show_Company_And_Parent_Unit_Announcements_But_Not_Another_Units()
    {
        CreateNews("Company", _companyTypeId, _companyId);
        CreateNews("Finance", _departmentTypeId, _financeId);
        CreateNews("Sales", _departmentTypeId, _salesId);
        LoginAsTenant("Default", CreateEmployeeUser(_payrollId));

        var titles = (await Resolve<IMyDashboardAppService>().GetSummary()).Announcements.Select(a => a.Title).ToList();

        titles.ShouldContain("Company");
        titles.ShouldContain("Finance");
        titles.ShouldNotContain("Sales");
    }

    [Fact]
    public async Task Should_Not_Show_A_Units_Announcement_To_The_Level_Above()
    {
        CreateNews("Payroll", _departmentTypeId, _payrollId);
        LoginAsTenant("Default", CreateEmployeeUser(_financeId));

        (await Resolve<IMyDashboardAppService>().GetSummary()).Announcements.ShouldBeEmpty();
    }

    [Fact]
    public async Task Should_Show_The_Document_Text_When_There_Is_No_Comment()
    {
        CreateNews("Company", _companyTypeId, _companyId, comments: null, html: "<p>Doors &amp; gates</p>");
        LoginAsTenant("Default", CreateEmployeeUser(_payrollId));

        var summary = await Resolve<IMyDashboardAppService>().GetSummary();

        summary.Announcements.Single().Body.ShouldBe("Doors & gates");
    }

    // ---------------------------------------------------------------- attachment

    [Fact]
    public async Task Should_Let_A_Recipient_Open_The_Files_But_Not_Change_Them()
    {
        var id = CreateNews("Company", _companyTypeId, _companyId);
        LoginAsTenant("Default", CreateEmployeeUser(_payrollId));

        (await Files(id)).CanEdit.ShouldBeFalse();
    }

    [Fact]
    public async Task Should_Refuse_The_Files_To_An_Employee_It_Does_Not_Reach()
    {
        var id = CreateNews("Sales", _departmentTypeId, _salesId);
        LoginAsTenant("Default", CreateEmployeeUser(_payrollId));

        await Should.ThrowAsync<AbpAuthorizationException>(() => Files(id));
    }

    [Fact]
    public async Task Should_Let_An_Announcement_Editor_Change_The_Files()
    {
        var id = CreateNews("Sales", _departmentTypeId, _salesId);
        LoginAsTenant("Default", CreateEmployeeUser(
            _payrollId,
            AppPermissions.Pages_PersonnelAdministration_News,
            AppPermissions.Pages_PersonnelAdministration_News_Edit));

        (await Files(id)).CanEdit.ShouldBeTrue();
    }

    // ---------------------------------------------------------------- helpers

    private Task<GetAttachmentsOutput> Files(int id) => Resolve<IAttachmentAppService>()
        .GetAttachments(new AttachmentOwnerInput { EntityType = NewsAttachmentOwnerPolicy.Type, EntityId = id.ToString() });

    private CreateOrEditNewsDto ValidInput() => new()
    {
        NewsTypeId = _newsTypeId,
        Title = "Holiday",
        TitleAr = "عطلة",
        IssueDate = DateTime.Today,
        ExpiryDate = new DateTime(9999, 12, 31),
        OrganizationUnitTypeId = _departmentTypeId,
        OrganizationUnitId = _financeId,
        SendNotification = true,
        SendEmail = true,
        Comments = "Closed on Sunday",
        CommentAr = "مغلق يوم الأحد",
        DocumentHtml = "<p>Closed</p>"
    };

    private int CreateNews(string title, int unitTypeId, long unitId, string comments = "Text", string html = null) =>
        UsingDbContext(context =>
        {
            var news = context.Set<News>().Add(new News
            {
                TenantId = TenantId,
                NewsTypeId = _newsTypeId,
                Title = title,
                Comments = comments,
                DocumentHtml = html,
                IssueDate = DateTime.Today.AddDays(-1),
                ExpiryDate = DateTime.Today.AddDays(10),
                OrganizationUnitTypeId = unitTypeId,
                OrganizationUnitId = unitId
            }).Entity;
            context.SaveChanges();
            return news.Id;
        });

    private int CreateUnitType(string code) => UsingDbContext(context =>
    {
        var type = context.Set<OrganizationUnitType>().Add(new OrganizationUnitType { TenantId = TenantId, Code = code, NameEn = code, NameAr = code }).Entity;
        context.SaveChanges();
        return type.Id;
    });

    private long CreateUnit(string code, long? parentId, int typeId) => UsingDbContext(context =>
    {
        var unit = context.Set<OrganizationUnit>().Add(new OrganizationUnit(TenantId, "Unit " + code, parentId) { Code = code }).Entity;
        context.SaveChanges();
        context.Set<OrgUnitProfile>().Add(new OrgUnitProfile { TenantId = TenantId, OrganizationUnitId = unit.Id, OrganizationUnitTypeId = typeId, Code = "P" + unit.Id, NameAr = "وحدة" });
        context.SaveChanges();
        return unit.Id;
    });

    /// <summary>A user who is an employee of the unit, holding only the permissions given.</summary>
    private string CreateEmployeeUser(long unitId, params string[] permissions) => UsingDbContext(context =>
    {
        var userName = "nws" + Guid.NewGuid().ToString("N")[..8];
        var user = new User
        {
            TenantId = TenantId,
            UserName = userName,
            Name = "News",
            Surname = "Reader",
            EmailAddress = userName + "@example.com",
            IsEmailConfirmed = true,
            Password = "unused"
        };
        user.SetNormalizedNames();
        context.Users.Add(user);
        var nationality = context.Nationalities.Add(new Nationality { TenantId = TenantId, Code = userName, NameEn = userName, NameAr = userName }).Entity;
        context.SaveChanges();

        foreach (var permission in permissions)
        {
            context.UserPermissions.Add(new UserPermissionSetting { TenantId = TenantId, UserId = user.Id, Name = permission, IsGranted = true });
        }

        var employee = context.Set<Employee>().Add(new Employee
        {
            TenantId = TenantId,
            UserId = user.Id,
            Code = userName,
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
        context.SaveChanges();

        context.Set<EmployeeOrgAssignment>().Add(new EmployeeOrgAssignment
        {
            TenantId = TenantId,
            EmployeeId = employee.Id,
            OrganizationUnitId = unitId,
            StartDate = new DateTime(2020, 1, 1),
            EndDate = new DateTime(9999, 12, 31)
        });
        context.SaveChanges();
        return userName;
    });
}
