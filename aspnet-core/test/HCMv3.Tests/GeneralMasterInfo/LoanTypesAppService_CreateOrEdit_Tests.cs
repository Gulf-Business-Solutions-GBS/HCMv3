using System.Linq;
using System.Threading.Tasks;
using HCMv3.GeneralMasterInfo;
using HCMv3.GeneralMasterInfo.Dto;
using Shouldly;
using Xunit;

namespace HCMv3.Tests.GeneralMasterInfo;

/// <summary>
/// Saving a loan type returns its id, so the Loan Type dialog can go on to record its details (the Loan Type
/// Detail tab) under a loan type it has only just added.
/// </summary>
// ReSharper disable once InconsistentNaming
public class LoanTypesAppService_CreateOrEdit_Tests : AppTestBase
{
    private readonly ILoanTypesAppService _appService;

    public LoanTypesAppService_CreateOrEdit_Tests()
    {
        LoginAsDefaultTenantAdmin();
        _appService = Resolve<ILoanTypesAppService>();
    }

    [Fact]
    public async Task Should_Return_The_New_LoanType_Id_On_Create()
    {
        // Act
        var id = await _appService.CreateOrEdit(new CreateOrEditLoanTypeDto { NameEn = "Car Loan", NameAr = "قرض سيارة" });

        // Assert
        UsingDbContext(context => context.LoanTypes.Single(t => t.Id == id).NameEn.ShouldBe("Car Loan"));
    }

    [Fact]
    public async Task Should_Return_The_Same_Id_On_Edit()
    {
        // Arrange
        var id = await _appService.CreateOrEdit(new CreateOrEditLoanTypeDto { NameEn = "Home Loan", NameAr = "قرض سكن" });
        var edit = (await _appService.GetLoanTypeForEdit(new Abp.Application.Services.Dto.EntityDto(id))).LoanType;
        edit.NameEn = "Housing Loan";

        // Act
        var returnedId = await _appService.CreateOrEdit(edit);

        // Assert
        returnedId.ShouldBe(id);
    }
}
