using System.Threading.Tasks;
using Abp.Application.Services.Dto;
using Abp.UI;
using HCMv3.GeneralMasterInfo;
using Shouldly;
using Xunit;

namespace HCMv3.Tests.GeneralMasterInfo;

// ReSharper disable once InconsistentNaming
public class EducationBranchesAppService_Tests : SimpleLookupAppServiceTestBase<IEducationBranchesAppService>
{
    [Fact]
    public async Task Should_Not_Delete_EducationBranch_Used_By_An_Employee()
    {
        //Arrange
        var id = await CreateAsync("Test Used Branch");
        InsertEmployeeEducation(educationBranchId: id);

        //Act + Assert
        await Should.ThrowAsync<UserFriendlyException>(() => _appService.Delete(new EntityDto(id)));
    }
}
