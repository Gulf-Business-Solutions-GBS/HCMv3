using System;
using System.Threading.Tasks;
using HCMv3.GeneralMasterInfo;
using HCMv3.GovtRelationsManagement;
using HCMv3.PersonnelAdministration;
using HCMv3.PersonnelAdministration.Dto;
using Shouldly;
using Xunit;

namespace HCMv3.Tests.PersonnelAdministration;

// ReSharper disable once InconsistentNaming
public class EmployeeSponsorsAppService_Tests : AppTestBase
{
    private readonly IEmployeeSponsorsAppService _appService;

    public EmployeeSponsorsAppService_Tests()
    {
        LoginAsDefaultTenantAdmin();
        _appService = Resolve<IEmployeeSponsorsAppService>();
    }

    private NationalityGroup CreateNationalityGroup(string code, string nameEn)
    {
        NationalityGroup group = null;
        UsingDbContext(context =>
        {
            group = context.Set<NationalityGroup>().Add(new NationalityGroup
            {
                TenantId = AbpSession.TenantId ?? 1,
                Code = code,
                NameEn = nameEn,
                NameAr = nameEn
            }).Entity;
        });
        return group;
    }

    private Nationality CreateNationality(string code, int? nationalityGroupId)
    {
        Nationality nationality = null;
        UsingDbContext(context =>
        {
            nationality = context.Set<Nationality>().Add(new Nationality
            {
                TenantId = AbpSession.TenantId ?? 1,
                Code = code,
                NameEn = code,
                NameAr = code,
                NationalityGroupId = nationalityGroupId
            }).Entity;
        });
        return nationality;
    }

    private Employee CreateTestEmployee(string code, int nationalityId)
    {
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
                FullNameEn = "F L",
                FullNameAr = "ف ل",
                BirthDate = new DateTime(1990, 1, 1),
                JoiningDate = new DateTime(2020, 1, 1),
                ProbationEndDate = new DateTime(2020, 4, 1),
                NationalityId = nationalityId
            }).Entity;
        });
        return employee;
    }

    private Sponsor CreateTestSponsor(string code)
    {
        var nationality = CreateNationality(code + "-N", null);

        BusinessType businessType = null;
        Governorate governorate = null;
        Abp.Organizations.OrganizationUnit orgUnit = null;
        UsingDbContext(context =>
        {
            businessType = context.Set<BusinessType>().Add(new BusinessType
            {
                TenantId = AbpSession.TenantId ?? 1,
                Code = code,
                NameEn = code,
                NameAr = code
            }).Entity;

            governorate = context.Set<Governorate>().Add(new Governorate
            {
                TenantId = AbpSession.TenantId ?? 1,
                Code = code,
                NameEn = code,
                NameAr = code
            }).Entity;

            orgUnit = context.Set<Abp.Organizations.OrganizationUnit>().Add(
                new Abp.Organizations.OrganizationUnit(AbpSession.TenantId, code, null) { Code = code }).Entity;
        });

        Sponsor sponsor = null;
        UsingDbContext(context =>
        {
            sponsor = context.Set<Sponsor>().Add(new Sponsor
            {
                TenantId = AbpSession.TenantId ?? 1,
                Code = code,
                NameEn = code,
                NameAr = code,
                NationalityId = nationality.Id,
                BusinessTypeId = businessType.Id,
                GovernorateId = governorate.Id,
                OrganizationUnitId = orgUnit.Id
            }).Entity;
        });
        return sponsor;
    }

    private GovtJobTitle CreateTestGovtJobTitle(string code)
    {
        GovtJobCategory category = null;
        UsingDbContext(context =>
        {
            category = context.Set<GovtJobCategory>().Add(new GovtJobCategory
            {
                TenantId = AbpSession.TenantId ?? 1,
                Code = code,
                NameEn = code,
                NameAr = code
            }).Entity;
        });

        GovtJobTitle jobTitle = null;
        UsingDbContext(context =>
        {
            jobTitle = context.Set<GovtJobTitle>().Add(new GovtJobTitle
            {
                TenantId = AbpSession.TenantId ?? 1,
                GovtJobCategoryId = category.Id,
                Code = code,
                NameEn = code,
                NameAr = code
            }).Entity;
        });
        return jobTitle;
    }

    private SponsorJobTitle CreateTestSponsorJobTitle(int sponsorId, int govtJobTitleId, int noOfPosition, int citizenPercent, int nonCitizenPercent)
    {
        SponsorJobTitle sponsorJobTitle = null;
        UsingDbContext(context =>
        {
            sponsorJobTitle = context.Set<SponsorJobTitle>().Add(new SponsorJobTitle
            {
                TenantId = AbpSession.TenantId ?? 1,
                SponsorId = sponsorId,
                GovtJobTitleId = govtJobTitleId,
                StartDate = new DateTime(2024, 1, 1),
                EndDate = new DateTime(2024, 12, 31),
                NoofPosition = noOfPosition,
                CitizenPercent = citizenPercent,
                CitizenQuotaAccrued = (int)Math.Floor(noOfPosition * citizenPercent / 100.0),
                NonCitizenPercent = nonCitizenPercent,
                NonCitizenQuotaAccrued = (int)Math.Ceiling(noOfPosition * nonCitizenPercent / 100.0)
            }).Entity;
        });
        return sponsorJobTitle;
    }

    private WorkVisaType CreateTestWorkVisaType(string code)
    {
        WorkVisaType workVisaType = null;
        UsingDbContext(context =>
        {
            workVisaType = context.Set<WorkVisaType>().Add(new WorkVisaType
            {
                TenantId = AbpSession.TenantId ?? 1,
                Code = code,
                NameEn = code,
                NameAr = code
            }).Entity;
        });
        return workVisaType;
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

    private void EnableSponsorQuota(bool enabled)
    {
        UsingDbContext(context =>
        {
            context.Set<HCMv3.SystemSettings.ManagePersonnelSettings>().Add(new HCMv3.SystemSettings.ManagePersonnelSettings
            {
                TenantId = AbpSession.TenantId ?? 1,
                EnableSponsorGovtJobTitleQuota = enabled
            });
        });
    }

    private (int CitizenUsed, int NonCitizenUsed) UsedOf(int sponsorJobTitleId) =>
        UsingDbContext(context =>
        {
            var row = context.Set<SponsorJobTitle>().Find(sponsorJobTitleId);
            return (row.CitizenQuotaUsed, row.NonCitizenQuotaUsed);
        });

    private static readonly DateTime InForceFrom = DateTime.Today.AddDays(-30);
    private static readonly DateTime InForceTo = DateTime.Today.AddDays(30);

    private CreateOrEditEmployeeSponsorDto Assignment(int employeeId, int sponsorId, int jobTitleId, string suffix,
        DateTime? start = null, DateTime? end = null)
    {
        return new CreateOrEditEmployeeSponsorDto
        {
            EmployeeId = employeeId,
            SponsorId = sponsorId,
            GovtJobTitleId = jobTitleId,
            StartDate = start ?? InForceFrom,
            EndDate = end ?? InForceTo,
            SalaryCurrencyId = CreateTestCurrency("CUR" + suffix).Id,
            WorkVisaTypeId = CreateTestWorkVisaType("WV" + suffix).Id
        };
    }

    private async Task<int> IdOfAssignmentAsync(int employeeId) =>
        (await _appService.GetAll(new GetAllEmployeeSponsorsInput { EmployeeId = employeeId })).Items[0].Id;

    [Fact]
    public async Task Should_Take_A_Citizen_Place_On_Create_And_Give_It_Back_On_Delete()
    {
        EnableSponsorQuota(true);
        var nationality = CreateNationality("NZ100", CreateNationalityGroup("CGZ100", "Citizen").Id);
        var employee = CreateTestEmployee("ESP100", nationality.Id);
        var sponsor = CreateTestSponsor("SPZ100");
        var jobTitle = CreateTestGovtJobTitle("JTZ100");
        var quota = CreateTestSponsorJobTitle(sponsor.Id, jobTitle.Id, 10, 50, 50);

        await _appService.CreateOrEdit(Assignment(employee.Id, sponsor.Id, jobTitle.Id, "Z100"));

        UsedOf(quota.Id).ShouldBe((1, 0));

        await _appService.Delete(new Abp.Application.Services.Dto.EntityDto(await IdOfAssignmentAsync(employee.Id)));

        UsedOf(quota.Id).ShouldBe((0, 0));
    }

    [Fact]
    public async Task Should_Count_A_Non_Citizen_Against_The_Non_Citizen_Quota()
    {
        EnableSponsorQuota(true);
        var nationality = CreateNationality("NZ110", CreateNationalityGroup("EXZ110", "Expatriate").Id);
        var employee = CreateTestEmployee("ESP110", nationality.Id);
        var sponsor = CreateTestSponsor("SPZ110");
        var jobTitle = CreateTestGovtJobTitle("JTZ110");
        var quota = CreateTestSponsorJobTitle(sponsor.Id, jobTitle.Id, 10, 50, 50);

        await _appService.CreateOrEdit(Assignment(employee.Id, sponsor.Id, jobTitle.Id, "Z110"));

        UsedOf(quota.Id).ShouldBe((0, 1));
    }

    /// <summary>Legacy: a nationality with no group is in neither list, so nothing is counted.</summary>
    [Fact]
    public async Task Should_Count_Nothing_For_A_Nationality_Without_A_Group()
    {
        EnableSponsorQuota(true);
        var employee = CreateTestEmployee("ESP120", CreateNationality("NZ120", null).Id);
        var sponsor = CreateTestSponsor("SPZ120");
        var jobTitle = CreateTestGovtJobTitle("JTZ120");
        var quota = CreateTestSponsorJobTitle(sponsor.Id, jobTitle.Id, 10, 50, 50);

        await _appService.CreateOrEdit(Assignment(employee.Id, sponsor.Id, jobTitle.Id, "Z120"));

        UsedOf(quota.Id).ShouldBe((0, 0));
    }

    [Fact]
    public async Task Should_Leave_The_Quota_Alone_When_The_Setting_Is_Off()
    {
        EnableSponsorQuota(false);
        var nationality = CreateNationality("NZ130", CreateNationalityGroup("CGZ130", "Citizen").Id);
        var employee = CreateTestEmployee("ESP130", nationality.Id);
        var sponsor = CreateTestSponsor("SPZ130");
        var jobTitle = CreateTestGovtJobTitle("JTZ130");
        var quota = CreateTestSponsorJobTitle(sponsor.Id, jobTitle.Id, 10, 50, 50);

        await _appService.CreateOrEdit(Assignment(employee.Id, sponsor.Id, jobTitle.Id, "Z130"));
        UsedOf(quota.Id).ShouldBe((0, 0));

        await _appService.Delete(new Abp.Application.Services.Dto.EntityDto(await IdOfAssignmentAsync(employee.Id)));
        UsedOf(quota.Id).ShouldBe((0, 0));
    }

    /// <summary>With the setting off, a Sponsor + Govt. Job Title pair needs no quota row at all.</summary>
    [Fact]
    public async Task Should_Save_Without_A_Quota_Row_When_The_Setting_Is_Off()
    {
        EnableSponsorQuota(false);
        var employee = CreateTestEmployee("ESP140", CreateNationality("NZ140", null).Id);
        var sponsor = CreateTestSponsor("SPZ140");
        var jobTitle = CreateTestGovtJobTitle("JTZ140");

        await _appService.CreateOrEdit(Assignment(employee.Id, sponsor.Id, jobTitle.Id, "Z140"));

        (await _appService.GetAll(new GetAllEmployeeSponsorsInput { EmployeeId = employee.Id })).TotalCount.ShouldBe(1);
    }

    [Fact]
    public async Task Should_Refuse_An_Assignment_In_Force_When_The_Pair_Has_No_Quota_Row()
    {
        EnableSponsorQuota(true);
        var nationality = CreateNationality("NZ150", CreateNationalityGroup("CGZ150", "Citizen").Id);
        var employee = CreateTestEmployee("ESP150", nationality.Id);
        var sponsor = CreateTestSponsor("SPZ150");
        var jobTitle = CreateTestGovtJobTitle("JTZ150");

        await Should.ThrowAsync<Abp.UI.UserFriendlyException>(() =>
            _appService.CreateOrEdit(Assignment(employee.Id, sponsor.Id, jobTitle.Id, "Z150")));
    }

    /// <summary>Legacy counts an assignment only while its dates cover today.</summary>
    [Fact]
    public async Task Should_Not_Count_An_Assignment_That_Is_Not_In_Force_Today()
    {
        EnableSponsorQuota(true);
        var nationality = CreateNationality("NZ160", CreateNationalityGroup("CGZ160", "Citizen").Id);
        var employee = CreateTestEmployee("ESP160", nationality.Id);
        var sponsor = CreateTestSponsor("SPZ160");
        var jobTitle = CreateTestGovtJobTitle("JTZ160");
        var quota = CreateTestSponsorJobTitle(sponsor.Id, jobTitle.Id, 10, 50, 50);

        await _appService.CreateOrEdit(Assignment(employee.Id, sponsor.Id, jobTitle.Id, "Z160",
            DateTime.Today.AddDays(10), DateTime.Today.AddDays(40)));

        UsedOf(quota.Id).ShouldBe((0, 0));
    }

    [Fact]
    public async Task Should_Refuse_When_No_Citizen_Quota_Is_Left()
    {
        EnableSponsorQuota(true);
        var nationality = CreateNationality("NZ170", CreateNationalityGroup("CGZ170", "Citizen").Id);
        var first = CreateTestEmployee("ESP170", nationality.Id);
        var second = CreateTestEmployee("ESP171", nationality.Id);
        var sponsor = CreateTestSponsor("SPZ170");
        var jobTitle = CreateTestGovtJobTitle("JTZ170");
        // 2 positions at 50% citizen: one citizen place.
        var quota = CreateTestSponsorJobTitle(sponsor.Id, jobTitle.Id, 2, 50, 50);

        await _appService.CreateOrEdit(Assignment(first.Id, sponsor.Id, jobTitle.Id, "Z170"));

        await Should.ThrowAsync<Abp.UI.UserFriendlyException>(() =>
            _appService.CreateOrEdit(Assignment(second.Id, sponsor.Id, jobTitle.Id, "Z171")));

        UsedOf(quota.Id).ShouldBe((1, 0));
    }

    /// <summary>Legacy "If Same Sponsor, Same GovtJobTitle": re-saving the holder of the last place is allowed.</summary>
    [Fact]
    public async Task Should_Allow_Editing_The_Assignment_That_Holds_The_Last_Place()
    {
        EnableSponsorQuota(true);
        var nationality = CreateNationality("NZ180", CreateNationalityGroup("CGZ180", "Citizen").Id);
        var employee = CreateTestEmployee("ESP180", nationality.Id);
        var sponsor = CreateTestSponsor("SPZ180");
        var jobTitle = CreateTestGovtJobTitle("JTZ180");
        var quota = CreateTestSponsorJobTitle(sponsor.Id, jobTitle.Id, 2, 50, 50);

        await _appService.CreateOrEdit(Assignment(employee.Id, sponsor.Id, jobTitle.Id, "Z180"));

        var forEdit = await _appService.GetEmployeeSponsorForEdit(
            new Abp.Application.Services.Dto.EntityDto(await IdOfAssignmentAsync(employee.Id)));
        forEdit.EmployeeSponsor.ContractSalary = 500;
        await _appService.CreateOrEdit(forEdit.EmployeeSponsor);

        UsedOf(quota.Id).ShouldBe((1, 0));
    }

    [Fact]
    public async Task Should_Move_The_Place_When_The_Govt_Job_Title_Changes()
    {
        EnableSponsorQuota(true);
        var nationality = CreateNationality("NZ190", CreateNationalityGroup("CGZ190", "Citizen").Id);
        var employee = CreateTestEmployee("ESP190", nationality.Id);
        var sponsor = CreateTestSponsor("SPZ190");
        var oldTitle = CreateTestGovtJobTitle("JTZ190");
        var newTitle = CreateTestGovtJobTitle("JTZ191");
        var oldQuota = CreateTestSponsorJobTitle(sponsor.Id, oldTitle.Id, 10, 50, 50);
        var newQuota = CreateTestSponsorJobTitle(sponsor.Id, newTitle.Id, 10, 50, 50);

        await _appService.CreateOrEdit(Assignment(employee.Id, sponsor.Id, oldTitle.Id, "Z190"));

        var forEdit = await _appService.GetEmployeeSponsorForEdit(
            new Abp.Application.Services.Dto.EntityDto(await IdOfAssignmentAsync(employee.Id)));
        forEdit.EmployeeSponsor.GovtJobTitleId = newTitle.Id;
        await _appService.CreateOrEdit(forEdit.EmployeeSponsor);

        UsedOf(oldQuota.Id).ShouldBe((0, 0));
        UsedOf(newQuota.Id).ShouldBe((1, 0));
    }

    /// <summary>Ending an assignment before today takes it out of the count.</summary>
    [Fact]
    public async Task Should_Give_The_Place_Back_When_The_Assignment_Is_Ended_In_The_Past()
    {
        EnableSponsorQuota(true);
        var nationality = CreateNationality("NZ200", CreateNationalityGroup("CGZ200", "Citizen").Id);
        var employee = CreateTestEmployee("ESP200", nationality.Id);
        var sponsor = CreateTestSponsor("SPZ200");
        var jobTitle = CreateTestGovtJobTitle("JTZ200");
        var quota = CreateTestSponsorJobTitle(sponsor.Id, jobTitle.Id, 10, 50, 50);

        await _appService.CreateOrEdit(Assignment(employee.Id, sponsor.Id, jobTitle.Id, "Z200"));

        var forEdit = await _appService.GetEmployeeSponsorForEdit(
            new Abp.Application.Services.Dto.EntityDto(await IdOfAssignmentAsync(employee.Id)));
        forEdit.EmployeeSponsor.EndDate = DateTime.Today.AddDays(-1);
        await _appService.CreateOrEdit(forEdit.EmployeeSponsor);

        UsedOf(quota.Id).ShouldBe((0, 0));
    }
}
