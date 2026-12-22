using System;
using System.Linq;
using System.Threading.Tasks;
using Abp.Application.Services.Dto;
using HCMv3.GeneralMasterInfo;
using HCMv3.PersonnelAdministration;
using HCMv3.PersonnelAdministration.Dto;
using Shouldly;
using Xunit;

namespace HCMv3.Tests.PersonnelAdministration;

// ReSharper disable once InconsistentNaming
public class EmployeeDocumentsAppService_Tests : AppTestBase
{
    private readonly IEmployeeDocumentsAppService _appService;

    public EmployeeDocumentsAppService_Tests()
    {
        LoginAsDefaultTenantAdmin();
        _appService = Resolve<IEmployeeDocumentsAppService>();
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

    private DocumentType CreateTestDocumentType(string code)
    {
        DocumentType documentType = null;
        UsingDbContext(context =>
        {
            documentType = context.Set<DocumentType>().Add(new DocumentType
            {
                TenantId = AbpSession.TenantId ?? 1,
                Code = code,
                NameEn = code,
                NameAr = code
            }).Entity;
        });
        return documentType;
    }

    [Fact]
    public async Task Should_Create_EmployeeDocument()
    {
        //Arrange
        var employee = CreateTestEmployee("ED100");
        var documentType = CreateTestDocumentType("DT100");

        //Act
        await _appService.CreateOrEdit(new CreateOrEditEmployeeDocumentDto
        {
            EmployeeId = employee.Id,
            DocumentTypeId = documentType.Id,
            DocumentNum = "DOC-100",
            IssueDate = new DateTime(2020, 1, 1),
            ExpiryDate = new DateTime(2030, 1, 1)
        });

        //Assert
        var result = await _appService.GetAll(new GetAllEmployeeDocumentsInput { EmployeeId = employee.Id });
        result.TotalCount.ShouldBe(1);
        result.Items[0].DocumentNum.ShouldBe("DOC-100");
    }

    [Fact]
    public async Task Should_Default_ExpiryDate_To_Infinite_When_Not_Provided()
    {
        //Arrange
        var employee = CreateTestEmployee("ED150");
        var documentType = CreateTestDocumentType("DT150");

        //Act
        await _appService.CreateOrEdit(new CreateOrEditEmployeeDocumentDto
        {
            EmployeeId = employee.Id,
            DocumentTypeId = documentType.Id,
            DocumentNum = "DOC-150",
            IssueDate = new DateTime(2020, 1, 1)
        });

        //Assert
        var result = await _appService.GetAll(new GetAllEmployeeDocumentsInput { EmployeeId = employee.Id });
        result.Items[0].ExpiryDate.ShouldBe(new DateTime(9999, 12, 31));
    }

    [Fact]
    public async Task Should_Get_EmployeeDocument_For_Edit()
    {
        //Arrange
        var employee = CreateTestEmployee("ED200");
        var documentType = CreateTestDocumentType("DT200");

        await _appService.CreateOrEdit(new CreateOrEditEmployeeDocumentDto
        {
            EmployeeId = employee.Id,
            DocumentTypeId = documentType.Id,
            DocumentNum = "DOC-200",
            IssueDate = new DateTime(2020, 1, 1),
            ExpiryDate = new DateTime(2030, 1, 1)
        });

        var created = await _appService.GetAll(new GetAllEmployeeDocumentsInput { EmployeeId = employee.Id });
        var id = created.Items[0].Id;

        //Act
        var result = await _appService.GetEmployeeDocumentForEdit(new EntityDto(id));

        //Assert
        result.EmployeeDocument.ShouldNotBeNull();
        result.EmployeeDocument.DocumentNum.ShouldBe("DOC-200");
    }

    [Fact]
    public async Task Should_Update_EmployeeDocument()
    {
        //Arrange
        var employee = CreateTestEmployee("ED300");
        var documentType = CreateTestDocumentType("DT300");

        await _appService.CreateOrEdit(new CreateOrEditEmployeeDocumentDto
        {
            EmployeeId = employee.Id,
            DocumentTypeId = documentType.Id,
            DocumentNum = "DOC-300",
            IssueDate = new DateTime(2020, 1, 1),
            ExpiryDate = new DateTime(2030, 1, 1)
        });

        var created = await _appService.GetAll(new GetAllEmployeeDocumentsInput { EmployeeId = employee.Id });
        var id = created.Items[0].Id;

        //Act
        await _appService.CreateOrEdit(new CreateOrEditEmployeeDocumentDto
        {
            Id = id,
            EmployeeId = employee.Id,
            DocumentTypeId = documentType.Id,
            DocumentNum = "DOC-300-UPDATED",
            IssueDate = new DateTime(2020, 1, 1),
            ExpiryDate = new DateTime(2031, 1, 1)
        });

        //Assert
        var result = await _appService.GetEmployeeDocumentForEdit(new EntityDto(id));
        result.EmployeeDocument.DocumentNum.ShouldBe("DOC-300-UPDATED");
        result.EmployeeDocument.ExpiryDate.ShouldBe(new DateTime(2031, 1, 1));
    }

    [Fact]
    public async Task Should_Delete_EmployeeDocument()
    {
        //Arrange
        var employee = CreateTestEmployee("ED400");
        var documentType = CreateTestDocumentType("DT400");

        await _appService.CreateOrEdit(new CreateOrEditEmployeeDocumentDto
        {
            EmployeeId = employee.Id,
            DocumentTypeId = documentType.Id,
            DocumentNum = "DOC-400",
            IssueDate = new DateTime(2020, 1, 1),
            ExpiryDate = new DateTime(2030, 1, 1)
        });

        var created = await _appService.GetAll(new GetAllEmployeeDocumentsInput { EmployeeId = employee.Id });
        var id = created.Items[0].Id;

        //Act
        await _appService.Delete(new EntityDto(id));

        //Assert
        var result = await _appService.GetAll(new GetAllEmployeeDocumentsInput { EmployeeId = employee.Id });
        result.TotalCount.ShouldBe(0);
    }

    [Fact]
    public async Task Should_Compute_IsActive_As_Active_For_Current_Document()
    {
        //Arrange
        var employee = CreateTestEmployee("ED500");
        var documentType = CreateTestDocumentType("DT500");
        var today = DateTime.Now.Date;

        //Act
        await _appService.CreateOrEdit(new CreateOrEditEmployeeDocumentDto
        {
            EmployeeId = employee.Id,
            DocumentTypeId = documentType.Id,
            DocumentNum = "DOC-500",
            IssueDate = today.AddDays(-10),
            ExpiryDate = today.AddDays(10)
        });

        //Assert
        var result = await _appService.GetAll(new GetAllEmployeeDocumentsInput { EmployeeId = employee.Id });
        result.Items[0].IsActive.ShouldBe(DocumentStatus.Active);
    }

    [Fact]
    public async Task Should_Compute_IsActive_As_Inactive_When_Newer_Document_Of_Same_Type_Exists()
    {
        //Arrange
        var employee = CreateTestEmployee("ED600");
        var documentType = CreateTestDocumentType("DT600");

        await _appService.CreateOrEdit(new CreateOrEditEmployeeDocumentDto
        {
            EmployeeId = employee.Id,
            DocumentTypeId = documentType.Id,
            DocumentNum = "DOC-600-OLD",
            IssueDate = new DateTime(2018, 1, 1),
            ExpiryDate = new DateTime(2030, 1, 1)
        });

        //Act - newer document of the same type for the same employee
        await _appService.CreateOrEdit(new CreateOrEditEmployeeDocumentDto
        {
            EmployeeId = employee.Id,
            DocumentTypeId = documentType.Id,
            DocumentNum = "DOC-600-NEW",
            IssueDate = new DateTime(2022, 1, 1),
            ExpiryDate = new DateTime(2032, 1, 1)
        });

        //Assert
        var result = await _appService.GetAll(new GetAllEmployeeDocumentsInput { EmployeeId = employee.Id });
        var oldDoc = result.Items.Single(d => d.DocumentNum == "DOC-600-OLD");
        oldDoc.IsActive.ShouldBe(DocumentStatus.Inactive);
    }

    private DocumentPlace CreateTestDocumentPlace(string code)
    {
        DocumentPlace place = null;
        UsingDbContext(context =>
        {
            place = context.Set<DocumentPlace>().Add(new DocumentPlace
            {
                TenantId = AbpSession.TenantId ?? 1,
                Code = code,
                NameEn = code + " Place",
                NameAr = code
            }).Entity;
        });
        return place;
    }

    [Fact]
    public async Task Should_Save_And_List_Document_Place()
    {
        //Arrange
        var employee = CreateTestEmployee("ED700");
        var documentType = CreateTestDocumentType("DT700");
        var place = CreateTestDocumentPlace("DP700");

        //Act
        await _appService.CreateOrEdit(new CreateOrEditEmployeeDocumentDto
        {
            EmployeeId = employee.Id,
            DocumentTypeId = documentType.Id,
            DocumentNum = "DOC-700",
            IssueDate = new DateTime(2020, 1, 1),
            ExpiryDate = new DateTime(2030, 1, 1),
            DocPlaceId = place.Id
        });

        //Assert
        var result = await _appService.GetAll(new GetAllEmployeeDocumentsInput { EmployeeId = employee.Id });
        result.Items[0].DocPlaceId.ShouldBe(place.Id);
        result.Items[0].DocPlaceName.ShouldBe("DP700 Place");
    }

    [Fact]
    public async Task Should_Return_Document_Place_For_Edit_And_Clear_It_On_Update()
    {
        //Arrange
        var employee = CreateTestEmployee("ED710");
        var documentType = CreateTestDocumentType("DT710");
        var place = CreateTestDocumentPlace("DP710");

        await _appService.CreateOrEdit(new CreateOrEditEmployeeDocumentDto
        {
            EmployeeId = employee.Id,
            DocumentTypeId = documentType.Id,
            DocumentNum = "DOC-710",
            IssueDate = new DateTime(2020, 1, 1),
            ExpiryDate = new DateTime(2030, 1, 1),
            DocPlaceId = place.Id
        });
        var id = (await _appService.GetAll(new GetAllEmployeeDocumentsInput { EmployeeId = employee.Id })).Items[0].Id;
        (await _appService.GetEmployeeDocumentForEdit(new EntityDto(id))).EmployeeDocument.DocPlaceId.ShouldBe(place.Id);

        //Act
        await _appService.CreateOrEdit(new CreateOrEditEmployeeDocumentDto
        {
            Id = id,
            EmployeeId = employee.Id,
            DocumentTypeId = documentType.Id,
            DocumentNum = "DOC-710",
            IssueDate = new DateTime(2020, 1, 1),
            ExpiryDate = new DateTime(2030, 1, 1),
            DocPlaceId = null
        });

        //Assert
        (await _appService.GetEmployeeDocumentForEdit(new EntityDto(id))).EmployeeDocument.DocPlaceId.ShouldBeNull();
    }

    private async Task CreateTestDocumentAsync(Employee employee, DocumentType type, string number)
    {
        await _appService.CreateOrEdit(new CreateOrEditEmployeeDocumentDto
        {
            EmployeeId = employee.Id,
            DocumentTypeId = type.Id,
            DocumentNum = number,
            IssueDate = new DateTime(2020, 1, 1),
            ExpiryDate = new DateTime(2030, 1, 1)
        });
    }

    [Fact]
    public async Task Should_List_Documents_Of_Every_Employee_With_Employee_Columns()
    {
        //Arrange
        var first = CreateTestEmployee("ED800");
        var second = CreateTestEmployee("ED801");
        var type = CreateTestDocumentType("DT800");
        await CreateTestDocumentAsync(first, type, "DOC-800");
        await CreateTestDocumentAsync(second, type, "DOC-801");

        //Act
        var result = await _appService.GetAll(new GetAllEmployeeDocumentsInput { Filter = "DT800", Sorting = "employee.code ASC" });

        //Assert
        result.Items.Select(d => d.EmployeeCode).ShouldBe(new[] { "ED800", "ED801" });
        result.Items[0].EmployeeFullNameEn.ShouldBe("F L");
        result.Items[0].EmployeeStatus.ShouldBe(first.Status);
    }

    [Theory]
    [InlineData("ED811")]
    [InlineData("DOC-811")]
    public async Task Should_Filter_The_List_By_Employee_Code_Or_Document_Number(string filter)
    {
        //Arrange
        var type = CreateTestDocumentType("DT810");
        await CreateTestDocumentAsync(CreateTestEmployee("ED810"), type, "DOC-810");
        await CreateTestDocumentAsync(CreateTestEmployee("ED811"), type, "DOC-811");

        //Act
        var result = await _appService.GetAll(new GetAllEmployeeDocumentsInput { Filter = filter });

        //Assert
        result.TotalCount.ShouldBe(1);
        result.Items[0].DocumentNum.ShouldBe("DOC-811");
    }

    [Fact]
    public async Task Should_Leave_News_Out_Of_The_All_Employees_List_Only()
    {
        //Arrange
        var employee = CreateTestEmployee("ED820");
        await CreateTestDocumentAsync(employee, CreateTestDocumentType("NEWS"), "DOC-820");

        //Act
        var all = await _appService.GetAll(new GetAllEmployeeDocumentsInput { Filter = "ED820" });
        var own = await _appService.GetAll(new GetAllEmployeeDocumentsInput { EmployeeId = employee.Id });

        //Assert
        all.TotalCount.ShouldBe(0);
        own.TotalCount.ShouldBe(1);
    }

    [Fact]
    public async Task Should_Name_The_Employee_When_Editing()
    {
        //Arrange
        var employee = CreateTestEmployee("ED830");
        await CreateTestDocumentAsync(employee, CreateTestDocumentType("DT830"), "DOC-830");
        var id = (await _appService.GetAll(new GetAllEmployeeDocumentsInput { EmployeeId = employee.Id })).Items[0].Id;

        //Act
        var output = await _appService.GetEmployeeDocumentForEdit(new EntityDto(id));

        //Assert
        output.EmployeeCode.ShouldBe("ED830");
        output.EmployeeFullNameEn.ShouldBe("F L");
    }

    [Fact]
    public async Task Should_Return_The_Document_Id_When_Creating_And_Updating()
    {
        //Arrange
        var employee = CreateTestEmployee("ED850");
        var input = new CreateOrEditEmployeeDocumentDto
        {
            EmployeeId = employee.Id,
            DocumentTypeId = CreateTestDocumentType("DT850").Id,
            DocumentNum = "DOC-850",
            IssueDate = new DateTime(2020, 1, 1)
        };

        //Act
        var createdId = await _appService.CreateOrEdit(input);
        input.Id = createdId;
        var updatedId = await _appService.CreateOrEdit(input);

        //Assert
        var stored = (await _appService.GetAll(new GetAllEmployeeDocumentsInput { EmployeeId = employee.Id })).Items.Single();
        createdId.ShouldBe(stored.Id);
        updatedId.ShouldBe(stored.Id);
    }

    [Fact]
    public async Task Should_Offer_Employees_For_The_Lookup()
    {
        //Arrange
        var employee = CreateTestEmployee("ED840");
        CreateTestEmployee("ED841");

        //Act
        var result = await _appService.GetEmployeesForLookup(new GetEmployeeDocumentEmployeesInput { Filter = "ED840" });

        //Assert
        result.Items.Count.ShouldBe(1);
        result.Items[0].Id.ShouldBe(employee.Id);
    }

    [Fact]
    public void Should_Register_The_Documents_Screen_With_A_Unique_Code_And_Permission()
    {
        //Act
        var screen = HCMv3.Navigation.ScreenCatalog.All.Single(s => s.Route == "/app/admin/employee-documents");

        //Assert
        HCMv3.Navigation.ScreenCatalog.All.Count(s => s.Code == screen.Code).ShouldBe(1);
        Resolve<Abp.Authorization.IPermissionManager>()
            .GetPermissionOrNull(HCMv3.Authorization.AppPermissions.Pages_PersonnelAdministration_EmployeeDocuments)
            .ShouldNotBeNull();
    }
}
