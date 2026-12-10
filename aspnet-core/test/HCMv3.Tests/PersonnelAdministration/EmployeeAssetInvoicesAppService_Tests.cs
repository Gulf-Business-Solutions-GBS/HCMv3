using System;
using System.Linq;
using System.Threading.Tasks;
using Abp.Application.Services.Dto;
using Abp.UI;
using HCMv3.GeneralMasterInfo;
using HCMv3.PayrollManagement;
using HCMv3.PersonnelAdministration;
using HCMv3.PersonnelAdministration.Dto;
using Shouldly;
using Xunit;

namespace HCMv3.Tests.PersonnelAdministration;

/// <summary>
/// The legacy (LHRMS) Asset Invoice rules: the plan and deduction amounts are calculated, the asset must have
/// a type and be assigned to the employee on the invoice date, and a ticked Deduct From Employee is carried
/// onto the employee's payment.
/// </summary>
// ReSharper disable once InconsistentNaming
public class EmployeeAssetInvoicesAppService_Tests : AppTestBase
{
    private static readonly DateTime InvoiceDate = new DateTime(2024, 3, 15);

    private readonly IEmployeeAssetInvoicesAppService _appService;

    public EmployeeAssetInvoicesAppService_Tests()
    {
        LoginAsDefaultTenantAdmin();
        _appService = Resolve<IEmployeeAssetInvoicesAppService>();
    }

    private int TenantId => AbpSession.TenantId ?? 1;

    private static string Unique() => Guid.NewGuid().ToString("N").Substring(0, 8);

    private int CreateEmployee(string code)
    {
        var id = 0;
        UsingDbContext(context =>
        {
            var nationality = context.Nationalities.Add(new Nationality
            {
                TenantId = TenantId,
                Code = Unique(),
                NameEn = "N",
                NameAr = "N"
            }).Entity;
            context.SaveChanges();

            var employee = context.Set<Employee>().Add(new Employee
            {
                TenantId = TenantId,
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
            context.SaveChanges();
            id = employee.Id;
        });
        return id;
    }

    private int CreateWageType()
    {
        var id = 0;
        UsingDbContext(context =>
        {
            var code = Unique();
            var entity = context.WageTypes.Add(new WageType
            {
                TenantId = TenantId,
                Code = code,
                NameEn = "WT " + code,
                NameAr = "WT " + code,
                BillingType = BillingType.Deduction,
                Status = true
            }).Entity;
            context.SaveChanges();
            id = entity.Id;
        });
        return id;
    }

    /// <summary>An asset; with <paramref name="withType"/>, of a new asset type on <paramref name="wageTypeId"/>.</summary>
    private int CreateAsset(int? wageTypeId, bool withType = true)
    {
        var id = 0;
        UsingDbContext(context =>
        {
            int? assetTypeId = null;
            if (withType)
            {
                var typeCode = Unique();
                var assetType = context.Set<AssetType>().Add(new AssetType
                {
                    TenantId = TenantId,
                    Code = typeCode,
                    NameEn = "Type " + typeCode,
                    NameAr = "Type " + typeCode,
                    WageTypeId = wageTypeId
                }).Entity;
                context.SaveChanges();
                assetTypeId = assetType.Id;
            }

            var code = Unique();
            var asset = context.Set<Asset>().Add(new Asset
            {
                TenantId = TenantId,
                Code = code,
                NameEn = "Asset " + code,
                NameAr = "Asset " + code,
                AssetTypeId = assetTypeId
            }).Entity;
            context.SaveChanges();
            id = asset.Id;
        });
        return id;
    }

    private void AssignAsset(int employeeId, int assetId, AssetDeductionMode mode)
    {
        UsingDbContext(context =>
        {
            context.EmployeeAssets.Add(new EmployeeAsset
            {
                TenantId = TenantId,
                EmployeeId = employeeId,
                AssetId = assetId,
                StartDate = new DateTime(2024, 1, 1),
                EndDate = new DateTime(2024, 12, 31),
                AssetDeductionMode = mode
            });
            context.SaveChanges();
        });
    }

    /// <summary>
    /// Puts the employee in a sub group, for all of 2024, whose asset allowance for
    /// <paramref name="wageTypeId"/> is <paramref name="allowance"/>.
    /// </summary>
    private void GivePlanAmount(int employeeId, int wageTypeId, double allowance)
    {
        UsingDbContext(context =>
        {
            var groupCode = Unique();
            var group = context.EmployeeGroups.Add(new EmployeeGroup
            {
                TenantId = TenantId,
                Code = groupCode,
                NameEn = "G " + groupCode,
                NameAr = "G " + groupCode
            }).Entity;
            context.SaveChanges();

            var subGroupCode = Unique();
            var subGroup = context.EmployeeSubGroups.Add(new EmployeeSubGroup
            {
                TenantId = TenantId,
                EmployeeGroupId = group.Id,
                Code = subGroupCode,
                NameEn = "SG " + subGroupCode,
                NameAr = "SG " + subGroupCode
            }).Entity;
            context.SaveChanges();

            context.EmployeeSubGroupAssetAllowances.Add(new EmployeeSubGroupAssetAllowance
            {
                TenantId = TenantId,
                EmployeeSubGroupId = subGroup.Id,
                WageTypeId = wageTypeId,
                Amount = allowance
            });
            context.EmployeeOrgAssignments.Add(new EmployeeOrgAssignment
            {
                TenantId = TenantId,
                EmployeeId = employeeId,
                StartDate = new DateTime(2024, 1, 1),
                EndDate = new DateTime(2024, 12, 31),
                EmployeeSubGroupId = subGroup.Id
            });
            context.SaveChanges();
        });
    }

    /// <summary>An employee holding an asset through 2024, with an allowance of 30 for the asset type's wage type.</summary>
    private (int EmployeeId, int AssetId, int WageTypeId) Arrange(string employeeCode, AssetDeductionMode mode)
    {
        var employeeId = CreateEmployee(employeeCode);
        var wageTypeId = CreateWageType();
        var assetId = CreateAsset(wageTypeId);
        AssignAsset(employeeId, assetId, mode);
        GivePlanAmount(employeeId, wageTypeId, 30);
        return (employeeId, assetId, wageTypeId);
    }

    private static CreateOrEditEmployeeAssetInvoiceDto NewInvoice(
        int employeeId, int assetId, double amount, bool deductFromEmployee = false)
    {
        return new CreateOrEditEmployeeAssetInvoiceDto
        {
            EmployeeId = employeeId,
            AssetId = assetId,
            InvoiceDate = InvoiceDate,
            InvoiceAmount = amount,
            DeductFromEmployee = deductFromEmployee
        };
    }

    private async Task<EmployeeAssetInvoiceDto> GetSingleAsync(int employeeId)
    {
        var result = await _appService.GetAll(new GetAllEmployeeAssetInvoicesInput { EmployeeId = employeeId });
        return result.Items.ShouldHaveSingleItem();
    }

    private double? GetPaymentAmount(int employeeId, int wageTypeId)
    {
        double? amount = null;
        UsingDbContext(context =>
        {
            var payments = context.EmployeePayments
                .Where(p => p.EmployeeId == employeeId && p.WageTypeId == wageTypeId && p.PaymentDate == InvoiceDate)
                .ToList();
            if (payments.Count > 0)
            {
                payments.Count.ShouldBe(1);
                amount = payments[0].Amount;
            }
        });
        return amount;
    }

    [Fact]
    public async Task Should_Create_EmployeeAssetInvoice()
    {
        //Arrange
        var s = Arrange("EAI100", AssetDeductionMode.Full);

        //Act
        await _appService.CreateOrEdit(NewInvoice(s.EmployeeId, s.AssetId, 50));

        //Assert
        (await GetSingleAsync(s.EmployeeId)).InvoiceAmount.ShouldBe(50);
    }

    [Fact]
    public async Task Should_Throw_When_Duplicate_Invoice_For_Same_Month()
    {
        //Arrange
        var s = Arrange("EAI200", AssetDeductionMode.Full);
        await _appService.CreateOrEdit(NewInvoice(s.EmployeeId, s.AssetId, 50));

        var second = NewInvoice(s.EmployeeId, s.AssetId, 60);
        second.InvoiceDate = new DateTime(2024, 3, 20);

        //Act & Assert
        var exception = await Assert.ThrowsAsync<UserFriendlyException>(
            async () => await _appService.CreateOrEdit(second));
        exception.Message.ShouldContain("EAI200");
    }

    [Fact]
    public async Task Should_Throw_When_Asset_Has_No_Asset_Type()
    {
        //Arrange
        var employeeId = CreateEmployee("EAI300");
        var assetId = CreateAsset(null, withType: false);
        AssignAsset(employeeId, assetId, AssetDeductionMode.Full);

        //Act & Assert
        await Assert.ThrowsAsync<UserFriendlyException>(
            async () => await _appService.CreateOrEdit(NewInvoice(employeeId, assetId, 50)));
    }

    [Fact]
    public async Task Should_Throw_When_Asset_Not_Assigned_To_Employee_On_Invoice_Date()
    {
        //Arrange
        var s = Arrange("EAI400", AssetDeductionMode.Full);
        var invoice = NewInvoice(s.EmployeeId, s.AssetId, 50);
        invoice.InvoiceDate = new DateTime(2025, 3, 15);

        //Act & Assert
        var exception = await Assert.ThrowsAsync<UserFriendlyException>(
            async () => await _appService.CreateOrEdit(invoice));
        exception.Message.ShouldContain("EAI400");
    }

    [Fact]
    public async Task Should_Take_Plan_Amount_From_Sub_Group_Asset_Allowance()
    {
        //Arrange
        var s = Arrange("EAI500", AssetDeductionMode.None);

        //Act
        await _appService.CreateOrEdit(NewInvoice(s.EmployeeId, s.AssetId, 50));

        //Assert
        (await GetSingleAsync(s.EmployeeId)).EmployeePlanAmount.ShouldBe(30);
    }

    [Fact]
    public async Task Should_Leave_Plan_Amount_Zero_When_Employee_Has_No_Sub_Group()
    {
        //Arrange
        var employeeId = CreateEmployee("EAI550");
        var assetId = CreateAsset(CreateWageType());
        AssignAsset(employeeId, assetId, AssetDeductionMode.AboveAllowance);

        //Act
        await _appService.CreateOrEdit(NewInvoice(employeeId, assetId, 50));

        //Assert
        var invoice = await GetSingleAsync(employeeId);
        invoice.EmployeePlanAmount.ShouldBe(0);
        invoice.DeductionAmount.ShouldBe(50);
    }

    [Fact]
    public async Task Should_Deduct_Nothing_When_Deduction_Mode_Is_None()
    {
        //Arrange
        var s = Arrange("EAI600", AssetDeductionMode.None);

        //Act
        await _appService.CreateOrEdit(NewInvoice(s.EmployeeId, s.AssetId, 50));

        //Assert
        (await GetSingleAsync(s.EmployeeId)).DeductionAmount.ShouldBe(0);
    }

    [Fact]
    public async Task Should_Deduct_Whole_Invoice_When_Deduction_Mode_Is_Full()
    {
        //Arrange
        var s = Arrange("EAI700", AssetDeductionMode.Full);

        //Act
        await _appService.CreateOrEdit(NewInvoice(s.EmployeeId, s.AssetId, 50.12345));

        //Assert
        (await GetSingleAsync(s.EmployeeId)).DeductionAmount.ShouldBe(50.123);
    }

    [Fact]
    public async Task Should_Deduct_Only_The_Excess_When_Deduction_Mode_Is_AboveAllowance()
    {
        //Arrange
        var s = Arrange("EAI800", AssetDeductionMode.AboveAllowance);

        //Act
        await _appService.CreateOrEdit(NewInvoice(s.EmployeeId, s.AssetId, 50));

        //Assert
        (await GetSingleAsync(s.EmployeeId)).DeductionAmount.ShouldBe(20);
    }

    [Fact]
    public async Task Should_Deduct_Nothing_When_Invoice_Is_Within_Allowance()
    {
        //Arrange
        var s = Arrange("EAI900", AssetDeductionMode.AboveAllowance);

        //Act
        await _appService.CreateOrEdit(NewInvoice(s.EmployeeId, s.AssetId, 25));

        //Assert
        (await GetSingleAsync(s.EmployeeId)).DeductionAmount.ShouldBe(0);
    }

    [Fact]
    public async Task Should_Ignore_Amounts_Sent_By_The_Client()
    {
        //Arrange
        var s = Arrange("EAI1000", AssetDeductionMode.AboveAllowance);
        var invoice = NewInvoice(s.EmployeeId, s.AssetId, 50);
        invoice.EmployeePlanAmount = 999;
        invoice.DeductionAmount = 888;

        //Act
        await _appService.CreateOrEdit(invoice);

        //Assert
        var saved = await GetSingleAsync(s.EmployeeId);
        saved.EmployeePlanAmount.ShouldBe(30);
        saved.DeductionAmount.ShouldBe(20);
    }

    [Fact]
    public async Task Should_Add_Deduction_To_Employee_Payment_When_Deduct_From_Employee()
    {
        //Arrange
        var s = Arrange("EAI1100", AssetDeductionMode.Full);

        //Act
        await _appService.CreateOrEdit(NewInvoice(s.EmployeeId, s.AssetId, 50, deductFromEmployee: true));

        //Assert
        GetPaymentAmount(s.EmployeeId, s.WageTypeId).ShouldBe(50);
    }

    [Fact]
    public async Task Should_Add_To_An_Existing_Payment_Of_The_Same_Date_And_Wage_Type()
    {
        //Arrange
        var s = Arrange("EAI1150", AssetDeductionMode.Full);
        UsingDbContext(context =>
        {
            context.EmployeePayments.Add(new EmployeePayment
            {
                TenantId = TenantId,
                EmployeeId = s.EmployeeId,
                WageTypeId = s.WageTypeId,
                PaymentDate = InvoiceDate,
                Amount = 10
            });
            context.SaveChanges();
        });

        //Act
        await _appService.CreateOrEdit(NewInvoice(s.EmployeeId, s.AssetId, 50, deductFromEmployee: true));

        //Assert
        GetPaymentAmount(s.EmployeeId, s.WageTypeId).ShouldBe(60);
    }

    [Fact]
    public async Task Should_Not_Create_Payment_When_Deduct_From_Employee_Is_Not_Ticked()
    {
        //Arrange
        var s = Arrange("EAI1200", AssetDeductionMode.Full);

        //Act
        await _appService.CreateOrEdit(NewInvoice(s.EmployeeId, s.AssetId, 50));

        //Assert
        GetPaymentAmount(s.EmployeeId, s.WageTypeId).ShouldBeNull();
    }

    [Fact]
    public async Task Should_Replace_Previous_Deduction_On_Payment_When_Invoice_Is_Edited()
    {
        //Arrange
        var s = Arrange("EAI1300", AssetDeductionMode.Full);
        await _appService.CreateOrEdit(NewInvoice(s.EmployeeId, s.AssetId, 50, deductFromEmployee: true));
        var saved = await GetSingleAsync(s.EmployeeId);

        var edit = NewInvoice(s.EmployeeId, s.AssetId, 70, deductFromEmployee: true);
        edit.Id = saved.Id;

        //Act
        await _appService.CreateOrEdit(edit);

        //Assert
        GetPaymentAmount(s.EmployeeId, s.WageTypeId).ShouldBe(70);
    }

    [Fact]
    public async Task Should_Take_Deduction_Off_Payment_When_Deduct_From_Employee_Is_Unticked()
    {
        //Arrange
        var s = Arrange("EAI1400", AssetDeductionMode.Full);
        await _appService.CreateOrEdit(NewInvoice(s.EmployeeId, s.AssetId, 50, deductFromEmployee: true));
        var saved = await GetSingleAsync(s.EmployeeId);

        var edit = NewInvoice(s.EmployeeId, s.AssetId, 50);
        edit.Id = saved.Id;

        //Act
        await _appService.CreateOrEdit(edit);

        //Assert
        GetPaymentAmount(s.EmployeeId, s.WageTypeId).ShouldBe(0);
    }

    [Fact]
    public async Task Should_Take_Deduction_Off_Payment_When_Invoice_Is_Deleted()
    {
        //Arrange
        var s = Arrange("EAI1500", AssetDeductionMode.Full);
        await _appService.CreateOrEdit(NewInvoice(s.EmployeeId, s.AssetId, 50, deductFromEmployee: true));
        var saved = await GetSingleAsync(s.EmployeeId);

        //Act
        await _appService.Delete(new EntityDto(saved.Id));

        //Assert
        GetPaymentAmount(s.EmployeeId, s.WageTypeId).ShouldBe(0);
        (await _appService.GetAll(new GetAllEmployeeAssetInvoicesInput { EmployeeId = s.EmployeeId }))
            .TotalCount.ShouldBe(0);
    }

    [Fact]
    public async Task Should_Leave_Payment_Alone_When_Deleted_Invoice_Was_Never_Deducted()
    {
        //Arrange
        var s = Arrange("EAI1600", AssetDeductionMode.Full);
        UsingDbContext(context =>
        {
            context.EmployeePayments.Add(new EmployeePayment
            {
                TenantId = TenantId,
                EmployeeId = s.EmployeeId,
                WageTypeId = s.WageTypeId,
                PaymentDate = InvoiceDate,
                Amount = 10
            });
            context.SaveChanges();
        });
        await _appService.CreateOrEdit(NewInvoice(s.EmployeeId, s.AssetId, 50));
        var saved = await GetSingleAsync(s.EmployeeId);

        //Act
        await _appService.Delete(new EntityDto(saved.Id));

        //Assert
        GetPaymentAmount(s.EmployeeId, s.WageTypeId).ShouldBe(10);
    }

    [Fact]
    public async Task Should_Return_Stored_Amounts_For_Edit()
    {
        //Arrange
        var s = Arrange("EAI1700", AssetDeductionMode.AboveAllowance);
        await _appService.CreateOrEdit(NewInvoice(s.EmployeeId, s.AssetId, 50));
        var saved = await GetSingleAsync(s.EmployeeId);

        //Act
        var forEdit = await _appService.GetEmployeeAssetInvoiceForEdit(new EntityDto(saved.Id));

        //Assert
        forEdit.EmployeeAssetInvoice.EmployeePlanAmount.ShouldBe(30);
        forEdit.EmployeeAssetInvoice.DeductionAmount.ShouldBe(20);
    }

    [Fact]
    public async Task Should_Calculate_Amounts_For_The_Form_Without_Saving()
    {
        //Arrange
        var s = Arrange("EAI1800", AssetDeductionMode.AboveAllowance);

        //Act
        var amounts = await _appService.CalculateAmounts(new CalculateEmployeeAssetInvoiceAmountsInput
        {
            EmployeeId = s.EmployeeId,
            AssetId = s.AssetId,
            InvoiceDate = InvoiceDate,
            InvoiceAmount = 45.5
        });

        //Assert
        amounts.EmployeePlanAmount.ShouldBe(30);
        amounts.DeductionAmount.ShouldBe(15.5);
        (await _appService.GetAll(new GetAllEmployeeAssetInvoicesInput { EmployeeId = s.EmployeeId }))
            .TotalCount.ShouldBe(0);
    }

    [Fact]
    public async Task Should_Calculate_Zero_Deduction_For_The_Form_When_Asset_Is_Not_Assigned()
    {
        //Arrange
        var s = Arrange("EAI1900", AssetDeductionMode.Full);

        //Act
        var amounts = await _appService.CalculateAmounts(new CalculateEmployeeAssetInvoiceAmountsInput
        {
            EmployeeId = s.EmployeeId,
            AssetId = s.AssetId,
            InvoiceDate = new DateTime(2025, 3, 15),
            InvoiceAmount = 45
        });

        //Assert
        amounts.DeductionAmount.ShouldBe(0);
    }

    [Fact]
    public async Task Should_Filter_All_Employees_List_By_Employee_Code()
    {
        //Arrange
        var first = Arrange("EAI2000", AssetDeductionMode.Full);
        var second = Arrange("EAI2100", AssetDeductionMode.Full);
        await _appService.CreateOrEdit(NewInvoice(first.EmployeeId, first.AssetId, 45));
        await _appService.CreateOrEdit(NewInvoice(second.EmployeeId, second.AssetId, 60));

        //Act
        var result = await _appService.GetAll(new GetAllEmployeeAssetInvoicesInput { Filter = "EAI2100" });

        //Assert
        var invoice = result.Items.ShouldHaveSingleItem();
        invoice.EmployeeId.ShouldBe(second.EmployeeId);
        invoice.EmployeeCode.ShouldBe("EAI2100");
    }

    [Fact]
    public async Task Should_Filter_All_Employees_List_By_Asset_Name()
    {
        //Arrange
        var first = Arrange("EAI2200", AssetDeductionMode.Full);
        var second = Arrange("EAI2300", AssetDeductionMode.Full);
        await _appService.CreateOrEdit(NewInvoice(first.EmployeeId, first.AssetId, 45));
        await _appService.CreateOrEdit(NewInvoice(second.EmployeeId, second.AssetId, 60));
        var assetName = UsingDbContext(context => context.Assets.Single(a => a.Id == first.AssetId).NameEn);

        //Act
        var result = await _appService.GetAll(new GetAllEmployeeAssetInvoicesInput { Filter = assetName });

        //Assert
        result.Items.ShouldContain(i => i.EmployeeId == first.EmployeeId);
        result.Items.ShouldNotContain(i => i.EmployeeId == second.EmployeeId);
    }
}
