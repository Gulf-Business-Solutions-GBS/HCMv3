using System;
using System.Linq;
using System.Threading.Tasks;
using Abp.Application.Services.Dto;
using Abp.UI;
using HCMv3.GeneralMasterInfo;
using HCMv3.GeneralMasterInfo.Dto;
using HCMv3.PersonnelAdministration;
using Shouldly;
using Xunit;

namespace HCMv3.Tests.GeneralMasterInfo;

/// <summary>
/// The rules every Code / Name En / Name Ar master shares (legacy <c>PerformValidation</c> and <c>GetMaxCode</c>):
/// a blank Code becomes the highest numeric code + 1, Code is unique, and neither name may repeat. One subclass per
/// master runs them against that master's own service.
/// </summary>
public abstract class SimpleLookupAppServiceTestBase<TService> : AppTestBase
    where TService : class, ISimpleLookupAppService
{
    protected readonly TService _appService;

    protected SimpleLookupAppServiceTestBase()
    {
        LoginAsDefaultTenantAdmin();
        _appService = Resolve<TService>();
    }

    /// <summary>Creates the master through its own service and returns its id.</summary>
    protected async Task<int> CreateAsync(string nameEn)
    {
        await _appService.CreateOrEdit(new CreateOrEditSimpleLookupDto { NameEn = nameEn, NameAr = nameEn });
        return (await GetByNameAsync(nameEn)).Id;
    }

    protected TEntity Insert<TEntity>(TEntity entity) where TEntity : class
    {
        UsingDbContext(context => { context.Set<TEntity>().Add(entity); });
        return entity;
    }

    protected T InsertLookup<T>(string code) where T : SimpleLookupEntity, new()
    {
        return Insert(new T { TenantId = AbpSession.TenantId ?? 1, Code = code, NameEn = code, NameAr = code });
    }

    /// <summary>An education record that points at the given masters; any left null gets a fresh one.</summary>
    protected EmployeeEducation InsertEmployeeEducation(int? educationId = null, int? educationBranchId = null, int? universityId = null)
    {
        var suffix = Guid.NewGuid().ToString("N").Substring(0, 8);
        var nationality = Insert(new Nationality { TenantId = AbpSession.TenantId ?? 1, Code = suffix, NameEn = "N" + suffix, NameAr = "N" + suffix });
        var employee = Insert(new Employee
        {
            TenantId = AbpSession.TenantId ?? 1,
            Code = "E" + suffix,
            FirstNameEn = "F",
            LastNameEn = "L",
            FirstNameAr = "F",
            LastNameAr = "L",
            FullNameEn = "F L",
            FullNameAr = "F L",
            BirthDate = new DateTime(1990, 1, 1),
            JoiningDate = new DateTime(2020, 1, 1),
            ProbationEndDate = new DateTime(2020, 4, 1),
            NationalityId = nationality.Id
        });

        return Insert(new EmployeeEducation
        {
            TenantId = AbpSession.TenantId ?? 1,
            EmployeeId = employee.Id,
            StartDate = new DateTime(2015, 9, 1),
            EndDate = new DateTime(9999, 12, 31),
            EducationId = educationId ?? InsertLookup<Education>("ED" + suffix).Id,
            EducationBranchId = educationBranchId ?? InsertLookup<EducationBranch>("EB" + suffix).Id,
            UniversityId = universityId
        });
    }

    private async Task<SimpleLookupDto> GetByNameAsync(string nameEn)
    {
        var result = await _appService.GetAll(new GetAllSimpleLookupsInput { Filter = nameEn, MaxResultCount = 10 });
        return result.Items.Single(i => i.NameEn == nameEn);
    }

    [Fact]
    public async Task Should_Create_And_List_Record()
    {
        //Act
        await _appService.CreateOrEdit(new CreateOrEditSimpleLookupDto { Code = "T-A1", NameEn = "Test Alpha", NameAr = "اختبار ألفا" });

        //Assert
        var item = await GetByNameAsync("Test Alpha");
        item.Code.ShouldBe("T-A1");
        item.NameAr.ShouldBe("اختبار ألفا");
    }

    [Fact]
    public async Task Should_Assign_Next_Numeric_Code_When_Code_Is_Blank()
    {
        //Arrange
        await _appService.CreateOrEdit(new CreateOrEditSimpleLookupDto { Code = "900100", NameEn = "Test Coded", NameAr = "Test Coded" });

        //Act
        await _appService.CreateOrEdit(new CreateOrEditSimpleLookupDto { NameEn = "Test Uncoded", NameAr = "Test Uncoded" });

        //Assert
        (await GetByNameAsync("Test Uncoded")).Code.ShouldBe("900101");
    }

    [Fact]
    public async Task Should_Throw_When_Code_Is_Duplicate()
    {
        //Arrange
        await _appService.CreateOrEdit(new CreateOrEditSimpleLookupDto { Code = "T-DUP", NameEn = "Test Dup One", NameAr = "Test Dup One" });

        //Act + Assert
        await Should.ThrowAsync<UserFriendlyException>(() =>
            _appService.CreateOrEdit(new CreateOrEditSimpleLookupDto { Code = "T-DUP", NameEn = "Test Dup Two", NameAr = "Test Dup Two" }));
    }

    [Fact]
    public async Task Should_Throw_When_NameEn_Is_Duplicate()
    {
        //Arrange
        await _appService.CreateOrEdit(new CreateOrEditSimpleLookupDto { NameEn = "Test Same En", NameAr = "Test Ar One" });

        //Act + Assert
        await Should.ThrowAsync<UserFriendlyException>(() =>
            _appService.CreateOrEdit(new CreateOrEditSimpleLookupDto { NameEn = "Test Same En", NameAr = "Test Ar Two" }));
    }

    [Fact]
    public async Task Should_Throw_When_NameAr_Is_Duplicate()
    {
        //Arrange
        await _appService.CreateOrEdit(new CreateOrEditSimpleLookupDto { NameEn = "Test En One", NameAr = "Test Same Ar" });

        //Act + Assert
        await Should.ThrowAsync<UserFriendlyException>(() =>
            _appService.CreateOrEdit(new CreateOrEditSimpleLookupDto { NameEn = "Test En Two", NameAr = "Test Same Ar" }));
    }

    [Fact]
    public async Task Should_Get_Record_For_Edit()
    {
        //Arrange
        await _appService.CreateOrEdit(new CreateOrEditSimpleLookupDto { Code = "T-GE", NameEn = "Test For Edit", NameAr = "Test For Edit" });
        var id = (await GetByNameAsync("Test For Edit")).Id;

        //Act
        var result = await _appService.GetForEdit(new EntityDto(id));

        //Assert
        result.Id.ShouldBe(id);
        result.Code.ShouldBe("T-GE");
        result.NameEn.ShouldBe("Test For Edit");
    }

    [Fact]
    public async Task Should_Update_Record()
    {
        //Arrange
        await _appService.CreateOrEdit(new CreateOrEditSimpleLookupDto { Code = "T-UP", NameEn = "Test Before", NameAr = "Test Before" });
        var id = (await GetByNameAsync("Test Before")).Id;

        //Act
        await _appService.CreateOrEdit(new CreateOrEditSimpleLookupDto { Id = id, Code = "T-UP", NameEn = "Test After", NameAr = "Test After" });

        //Assert
        (await _appService.GetForEdit(new EntityDto(id))).NameEn.ShouldBe("Test After");
    }

    [Fact]
    public async Task Should_Delete_Record()
    {
        //Arrange
        await _appService.CreateOrEdit(new CreateOrEditSimpleLookupDto { Code = "T-DEL", NameEn = "Test Delete", NameAr = "Test Delete" });
        var id = (await GetByNameAsync("Test Delete")).Id;

        //Act
        await _appService.Delete(new EntityDto(id));

        //Assert
        var result = await _appService.GetAll(new GetAllSimpleLookupsInput { Filter = "Test Delete", MaxResultCount = 10 });
        result.Items.ShouldNotContain(i => i.Id == id);
    }
}
