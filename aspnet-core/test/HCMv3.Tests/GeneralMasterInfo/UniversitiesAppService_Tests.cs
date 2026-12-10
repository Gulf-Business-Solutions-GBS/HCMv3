using System.Threading.Tasks;
using Abp.Application.Services.Dto;
using Abp.UI;
using HCMv3.GeneralMasterInfo;
using Shouldly;
using Xunit;

namespace HCMv3.Tests.GeneralMasterInfo;

// ReSharper disable once InconsistentNaming
public class UniversitiesAppService_Tests : SimpleLookupAppServiceTestBase<IUniversitiesAppService>
{
    [Fact]
    public async Task Should_Not_Delete_University_Used_By_An_Employee()
    {
        //Arrange
        var id = await CreateAsync("Test Used University");
        InsertEmployeeEducation(universityId: id);

        //Act + Assert
        await Should.ThrowAsync<UserFriendlyException>(() => _appService.Delete(new EntityDto(id)));
    }

    [Fact]
    public async Task Should_Not_Delete_University_Used_By_An_Institution()
    {
        //Arrange
        var id = await CreateAsync("Test Institution University");
        Insert(new Institution { TenantId = AbpSession.TenantId ?? 1, Code = "INSUNI1", NameEn = "INSUNI1", NameAr = "INSUNI1", UniversityId = id });

        //Act + Assert
        await Should.ThrowAsync<UserFriendlyException>(() => _appService.Delete(new EntityDto(id)));
    }
}
