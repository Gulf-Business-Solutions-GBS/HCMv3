using System.Threading.Tasks;
using Abp.Application.Services.Dto;
using Abp.UI;
using HCMv3.GeneralMasterInfo;
using HCMv3.PayrollManagement;
using Shouldly;
using Xunit;

namespace HCMv3.Tests.GeneralMasterInfo;

// ReSharper disable once InconsistentNaming
public class EducationsAppService_Tests : SimpleLookupAppServiceTestBase<IEducationsAppService>
{
    [Fact]
    public async Task Should_Not_Delete_Education_Used_By_An_Employee()
    {
        //Arrange
        var id = await CreateAsync("Test Used Education");
        InsertEmployeeEducation(educationId: id);

        //Act + Assert
        await Should.ThrowAsync<UserFriendlyException>(() => _appService.Delete(new EntityDto(id)));
    }

    [Fact]
    public async Task Should_Not_Delete_Education_Used_By_A_Social_Security_Education_Allowance()
    {
        //Arrange
        var id = await CreateAsync("Test Allowance Education");
        var nationality = Insert(new Nationality { TenantId = AbpSession.TenantId ?? 1, Code = "NATALW1", NameEn = "NATALW1", NameAr = "NATALW1" });
        var socialSecurity = Insert(new SocialSecurity
        {
            TenantId = AbpSession.TenantId ?? 1,
            NationalityId = nationality.Id,
            StartDate = new System.DateTime(2020, 1, 1),
            EndDate = new System.DateTime(9999, 12, 31)
        });
        Insert(new SocialSecurityEducationAllowance
        {
            TenantId = AbpSession.TenantId ?? 1,
            SocialSecurityId = socialSecurity.Id,
            EducationId = id,
            EducationBranchId = InsertLookup<EducationBranch>("EBALW1").Id,
            Amount = 10
        });

        //Act + Assert
        await Should.ThrowAsync<UserFriendlyException>(() => _appService.Delete(new EntityDto(id)));
    }
}
