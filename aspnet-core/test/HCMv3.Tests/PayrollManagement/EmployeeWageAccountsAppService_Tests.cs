using System;
using System.Linq;
using System.Threading.Tasks;
using Abp.Localization;
using Abp.UI;
using HCMv3.OrganizationManagement;
using HCMv3.PayrollManagement;
using HCMv3.PayrollManagement.Dto;
using HCMv3.PersonnelAdministration;
using Shouldly;
using Xunit;

namespace HCMv3.Tests.PayrollManagement;

// ReSharper disable once InconsistentNaming
public class EmployeeWageAccountsAppService_Tests : PayrollManagementAppServiceTestBase
{
    private static readonly DateTime InfiniteEndDate = new DateTime(9999, 12, 31);

    private EmployeeWageAccountsAppService CreateAppService()
    {
        var manager = new EmployeeWageAccountManager(
            FakeRepository.For<EmployeeWageAccount>(Context),
            FakeRepository.For<CostElement>(Context),
            FakeRepository.For<CostElementType>(Context),
            FakeRepository.For<Employee>(Context),
            FakeRepository.For<WageType>(Context))
        {
            LocalizationManager = LocalIocManager.Resolve<ILocalizationManager>()
        };

        return CreateService(() => new EmployeeWageAccountsAppService(
            FakeRepository.For<EmployeeWageAccount>(Context),
            FakeRepository.For<Employee>(Context),
            FakeRepository.For<WageType>(Context),
            manager));
    }

    private int CreateWageType(
        string code,
        int payrollOrder = 1,
        bool includeInArrearPay = false,
        bool includeInFIPosting = false,
        BillingType billingType = BillingType.Earning,
        int? arrearSourceWageTypeId = null)
    {
        var entity = new WageType
        {
            TenantId = AbpSession.TenantId ?? 1,
            Code = code,
            NameEn = code,
            NameAr = code,
            PayrollOrder = payrollOrder,
            IncludeInArrearPay = includeInArrearPay,
            IncludeInFIPosting = includeInFIPosting,
            BillingType = billingType,
            ArrearSourceWageTypeId = arrearSourceWageTypeId
        };
        Context.WageTypes.Add(entity);
        Context.SaveChanges();
        return entity.Id;
    }

    private int CreateCostElementType(string slotCode, string nameEn)
    {
        var entity = new CostElementType { TenantId = AbpSession.TenantId ?? 1, Code = slotCode, NameEn = nameEn, NameAr = nameEn };
        Context.Set<CostElementType>().Add(entity);
        Context.SaveChanges();
        return entity.Id;
    }

    private int CreateCostElement(string code, int? costElementTypeId)
    {
        var entity = new CostElement
        {
            TenantId = AbpSession.TenantId ?? 1,
            Code = code,
            NameEn = "CE " + code,
            NameAr = "CE " + code,
            CostElementTypeId = costElementTypeId
        };
        Context.Set<CostElement>().Add(entity);
        Context.SaveChanges();
        return entity.Id;
    }

    private async Task AddRowAsync(
        EmployeeWageAccountsAppService service,
        int employeeId,
        int wageTypeId,
        int accountInfoId,
        DateTime startDate,
        double costPercentage = 100,
        int? costElement1Id = null)
    {
        await service.CreateOrEdit(new CreateOrEditEmployeeWageAccountDto
        {
            EmployeeId = employeeId,
            WageTypeId = wageTypeId,
            StartDate = startDate,
            AccountInfoId = accountInfoId,
            CostPercentage = costPercentage,
            CostElement1Id = costElement1Id
        });

        // The request's unit of work ends here: the re-closed neighbours are written too.
        await Context.SaveChangesAsync();
    }

    private System.Collections.Generic.List<EmployeeWageAccount> RowsOf(int employeeId, int wageTypeId)
    {
        return Context.EmployeeWageAccounts
            .Where(a => a.EmployeeId == employeeId && a.WageTypeId == wageTypeId)
            .OrderBy(a => a.StartDate)
            .ThenBy(a => a.Id)
            .ToList();
    }

    private int CreateAccountInfo(string code)
    {
        var accountType = new AccountType { TenantId = AbpSession.TenantId ?? 1, Code = code, NameEn = code, NameAr = code };
        Context.AccountTypes.Add(accountType);
        Context.SaveChanges();

        var accountInfo = new AccountInfo
        {
            TenantId = AbpSession.TenantId ?? 1,
            Code = code,
            NameEn = code,
            NameAr = code,
            AccountTypeId = accountType.Id
        };
        Context.AccountInfos.Add(accountInfo);
        Context.SaveChanges();
        return accountInfo.Id;
    }

    private int CreateEmployee(string code = null, string fullNameEn = null)
    {
        var nationality = new HCMv3.GeneralMasterInfo.Nationality
        {
            TenantId = AbpSession.TenantId ?? 1,
            NameEn = "N",
            NameAr = "N"
        };
        Context.Nationalities.Add(nationality);
        Context.SaveChanges();

        var entity = new Employee
        {
            TenantId = AbpSession.TenantId ?? 1,
            FirstNameEn = "F",
            LastNameEn = "L",
            FirstNameAr = "ف",
            LastNameAr = "ل",
            NationalityId = nationality.Id,
            JoiningDate = new DateTime(2020, 1, 1),
            Code = code,
            FullNameEn = fullNameEn
        };
        Context.Employees.Add(entity);
        Context.SaveChanges();
        return entity.Id;
    }

    [Fact]
    public async Task Should_Create_EmployeeWageAccount_With_Infinite_EndDate()
    {
        var employeeId = CreateEmployee();
        var wageTypeId = CreateWageType("EWA_WT1");
        var accountInfoId = CreateAccountInfo("EWA_AI1");
        var service = CreateAppService();

        await service.CreateOrEdit(new CreateOrEditEmployeeWageAccountDto
        {
            EmployeeId = employeeId,
            WageTypeId = wageTypeId,
            StartDate = new DateTime(2025, 1, 1),
            AccountInfoId = accountInfoId,
            CostPercentage = 100
        });

        var result = await service.GetAll(new GetAllEmployeeWageAccountsInput { EmployeeId = employeeId });
        result.TotalCount.ShouldBe(1);
        result.Items[0].EndDate.ShouldBe(InfiniteEndDate);
    }

    [Fact]
    public async Task Should_Auto_Chain_EndDate_When_New_Record_Added()
    {
        var employeeId = CreateEmployee();
        var wageTypeId = CreateWageType("EWA_WT2");
        var accountInfoId1 = CreateAccountInfo("EWA_AI2");
        var accountInfoId2 = CreateAccountInfo("EWA_AI3");
        var service = CreateAppService();

        await service.CreateOrEdit(new CreateOrEditEmployeeWageAccountDto
        {
            EmployeeId = employeeId,
            WageTypeId = wageTypeId,
            StartDate = new DateTime(2025, 1, 1),
            AccountInfoId = accountInfoId1,
            CostPercentage = 100
        });

        await service.CreateOrEdit(new CreateOrEditEmployeeWageAccountDto
        {
            EmployeeId = employeeId,
            WageTypeId = wageTypeId,
            StartDate = new DateTime(2025, 6, 1),
            AccountInfoId = accountInfoId2,
            CostPercentage = 100
        });

        var records = Context.EmployeeWageAccounts
            .Where(a => a.EmployeeId == employeeId && a.WageTypeId == wageTypeId)
            .OrderBy(a => a.StartDate)
            .ToList();

        records.Count.ShouldBe(2);
        records[0].EndDate.ShouldBe(new DateTime(2025, 5, 31));
        records[1].EndDate.ShouldBe(InfiniteEndDate);
    }

    [Fact]
    public async Task Should_Throw_On_Duplicate_Combination()
    {
        var employeeId = CreateEmployee();
        var wageTypeId = CreateWageType("EWA_WT3");
        var accountInfoId = CreateAccountInfo("EWA_AI4");
        var service = CreateAppService();

        await service.CreateOrEdit(new CreateOrEditEmployeeWageAccountDto
        {
            EmployeeId = employeeId,
            WageTypeId = wageTypeId,
            StartDate = new DateTime(2025, 1, 1),
            AccountInfoId = accountInfoId,
            CostPercentage = 50
        });

        await Should.ThrowAsync<UserFriendlyException>(async () =>
            await service.CreateOrEdit(new CreateOrEditEmployeeWageAccountDto
            {
                EmployeeId = employeeId,
                WageTypeId = wageTypeId,
                StartDate = new DateTime(2025, 1, 1),
                AccountInfoId = accountInfoId,
                CostPercentage = 50
            }));
    }

    [Fact]
    public async Task Should_Allow_Two_Rows_Summing_To_Exactly_100()
    {
        var employeeId = CreateEmployee();
        var wageTypeId = CreateWageType("EWA_WT4");
        var accountInfoId1 = CreateAccountInfo("EWA_AI5");
        var accountInfoId2 = CreateAccountInfo("EWA_AI6");
        var service = CreateAppService();

        await service.CreateOrEdit(new CreateOrEditEmployeeWageAccountDto
        {
            EmployeeId = employeeId,
            WageTypeId = wageTypeId,
            StartDate = new DateTime(2025, 1, 1),
            AccountInfoId = accountInfoId1,
            CostPercentage = 60
        });

        await service.CreateOrEdit(new CreateOrEditEmployeeWageAccountDto
        {
            EmployeeId = employeeId,
            WageTypeId = wageTypeId,
            StartDate = new DateTime(2025, 1, 1),
            AccountInfoId = accountInfoId2,
            CostPercentage = 40
        });

        var result = await service.GetAll(new GetAllEmployeeWageAccountsInput { EmployeeId = employeeId });
        result.TotalCount.ShouldBe(2);
    }

    [Fact]
    public async Task Should_Throw_When_Sum_Of_CostPercentage_Exceeds_100()
    {
        var employeeId = CreateEmployee();
        var wageTypeId = CreateWageType("EWA_WT5");
        var accountInfoId1 = CreateAccountInfo("EWA_AI7");
        var accountInfoId2 = CreateAccountInfo("EWA_AI8");
        var accountInfoId3 = CreateAccountInfo("EWA_AI9");
        var service = CreateAppService();

        await service.CreateOrEdit(new CreateOrEditEmployeeWageAccountDto
        {
            EmployeeId = employeeId,
            WageTypeId = wageTypeId,
            StartDate = new DateTime(2025, 1, 1),
            AccountInfoId = accountInfoId1,
            CostPercentage = 60
        });

        await service.CreateOrEdit(new CreateOrEditEmployeeWageAccountDto
        {
            EmployeeId = employeeId,
            WageTypeId = wageTypeId,
            StartDate = new DateTime(2025, 1, 1),
            AccountInfoId = accountInfoId2,
            CostPercentage = 40
        });

        await Should.ThrowAsync<UserFriendlyException>(async () =>
            await service.CreateOrEdit(new CreateOrEditEmployeeWageAccountDto
            {
                EmployeeId = employeeId,
                WageTypeId = wageTypeId,
                StartDate = new DateTime(2025, 1, 1),
                AccountInfoId = accountInfoId3,
                CostPercentage = 1
            }));
    }

    // ---- EndDate chaining (legacy SetEndDate) ----

    [Fact]
    public async Task Should_Keep_Split_Rows_Of_The_Same_Effective_Date_Open()
    {
        var employeeId = CreateEmployee();
        var wageTypeId = CreateWageType("EWA_SPLIT1");
        var service = CreateAppService();

        await AddRowAsync(service, employeeId, wageTypeId, CreateAccountInfo("EWA_SP_A"), new DateTime(2025, 1, 1), 60);
        await AddRowAsync(service, employeeId, wageTypeId, CreateAccountInfo("EWA_SP_B"), new DateTime(2025, 1, 1), 40);

        // Both halves of a 60/40 cost split are in force together; neither may end before it starts.
        RowsOf(employeeId, wageTypeId).ShouldAllBe(r => r.EndDate == InfiniteEndDate);
    }

    [Fact]
    public async Task Should_Close_Every_Split_Row_The_Day_Before_A_Later_Effective_Date()
    {
        var employeeId = CreateEmployee();
        var wageTypeId = CreateWageType("EWA_SPLIT2");
        var service = CreateAppService();

        await AddRowAsync(service, employeeId, wageTypeId, CreateAccountInfo("EWA_SP_C"), new DateTime(2025, 1, 1), 60);
        await AddRowAsync(service, employeeId, wageTypeId, CreateAccountInfo("EWA_SP_D"), new DateTime(2025, 1, 1), 40);
        await AddRowAsync(service, employeeId, wageTypeId, CreateAccountInfo("EWA_SP_E"), new DateTime(2025, 7, 1));

        var rows = RowsOf(employeeId, wageTypeId);
        rows.Count.ShouldBe(3);
        rows[0].EndDate.ShouldBe(new DateTime(2025, 6, 30));
        rows[1].EndDate.ShouldBe(new DateTime(2025, 6, 30));
        rows[2].EndDate.ShouldBe(InfiniteEndDate);
    }

    [Fact]
    public async Task Should_Reopen_The_Old_Wage_Type_When_A_Row_Moves_To_Another()
    {
        var employeeId = CreateEmployee();
        var wageTypeId = CreateWageType("EWA_MOVE1");
        var otherWageTypeId = CreateWageType("EWA_MOVE2");
        var accountInfoId = CreateAccountInfo("EWA_MV_A");
        var service = CreateAppService();

        await AddRowAsync(service, employeeId, wageTypeId, accountInfoId, new DateTime(2025, 1, 1));
        await AddRowAsync(service, employeeId, wageTypeId, accountInfoId, new DateTime(2025, 7, 1));
        var later = RowsOf(employeeId, wageTypeId)[1];

        await service.CreateOrEdit(new CreateOrEditEmployeeWageAccountDto
        {
            Id = later.Id,
            EmployeeId = employeeId,
            WageTypeId = otherWageTypeId,
            StartDate = new DateTime(2025, 7, 1),
            AccountInfoId = accountInfoId,
            CostPercentage = 100
        });

        RowsOf(employeeId, wageTypeId).Single().EndDate.ShouldBe(InfiniteEndDate);
    }

    // ---- Validation (legacy PerformValidation) ----

    [Fact]
    public async Task Should_Reject_A_Row_Without_Account_Info()
    {
        var employeeId = CreateEmployee();
        var wageTypeId = CreateWageType("EWA_REQ1");
        var service = CreateAppService();

        await Should.ThrowAsync<UserFriendlyException>(() =>
            service.CreateOrEdit(new CreateOrEditEmployeeWageAccountDto
            {
                EmployeeId = employeeId,
                WageTypeId = wageTypeId,
                StartDate = new DateTime(2025, 1, 1),
                CostPercentage = 100
            }));
    }

    [Fact]
    public async Task Should_Reject_A_Row_Without_Effective_Date()
    {
        var employeeId = CreateEmployee();
        var wageTypeId = CreateWageType("EWA_REQ2");
        var accountInfoId = CreateAccountInfo("EWA_REQ_A");
        var service = CreateAppService();

        await Should.ThrowAsync<UserFriendlyException>(() =>
            service.CreateOrEdit(new CreateOrEditEmployeeWageAccountDto
            {
                EmployeeId = employeeId,
                WageTypeId = wageTypeId,
                AccountInfoId = accountInfoId,
                CostPercentage = 100
            }));
    }

    [Fact]
    public async Task Should_Reject_A_Cost_Element_Of_Another_Slot_Type()
    {
        var employeeId = CreateEmployee();
        var wageTypeId = CreateWageType("EWA_CET1");
        var accountInfoId = CreateAccountInfo("EWA_CET_A");
        CreateCostElementType(CostElementNames.CostElement1, "Department");
        var locationTypeId = CreateCostElementType(CostElementNames.CostElement2, "Location");
        var locationElementId = CreateCostElement("LOC1", locationTypeId);
        var service = CreateAppService();

        var exception = await Should.ThrowAsync<UserFriendlyException>(() =>
            AddRowAsync(service, employeeId, wageTypeId, accountInfoId, new DateTime(2025, 1, 1), costElement1Id: locationElementId));

        exception.Message.ShouldContain("CostElement1");
        exception.Message.ShouldContain("LOC1-CE LOC1");
    }

    [Fact]
    public async Task Should_Accept_A_Cost_Element_Of_Its_Own_Slot_Type()
    {
        var employeeId = CreateEmployee();
        var wageTypeId = CreateWageType("EWA_CET2");
        var accountInfoId = CreateAccountInfo("EWA_CET_B");
        var departmentTypeId = CreateCostElementType(CostElementNames.CostElement1, "Department 2");
        var departmentElementId = CreateCostElement("DEP1", departmentTypeId);
        var service = CreateAppService();

        await AddRowAsync(service, employeeId, wageTypeId, accountInfoId, new DateTime(2025, 1, 1), costElement1Id: departmentElementId);

        RowsOf(employeeId, wageTypeId).Single().CostElement1Id.ShouldBe(departmentElementId);
    }

    [Fact]
    public async Task Should_Name_The_Employee_And_Date_In_The_Duplicate_Message()
    {
        var employeeId = CreateEmployee("E-DUP");
        var wageTypeId = CreateWageType("EWA_DUPMSG");
        var accountInfoId = CreateAccountInfo("EWA_DUP_A");
        var service = CreateAppService();

        await AddRowAsync(service, employeeId, wageTypeId, accountInfoId, new DateTime(2025, 3, 1), 50);

        var exception = await Should.ThrowAsync<UserFriendlyException>(() =>
            AddRowAsync(service, employeeId, wageTypeId, accountInfoId, new DateTime(2025, 3, 1), 50));

        exception.Message.ShouldContain("E-DUP");
        exception.Message.ShouldContain("01/03/2025");
    }

    [Fact]
    public async Task Should_Show_The_Total_In_The_Cost_Percentage_Message()
    {
        var employeeId = CreateEmployee("E-PCT", "Pct Employee");
        var wageTypeId = CreateWageType("EWA_PCTMSG");
        var service = CreateAppService();

        await AddRowAsync(service, employeeId, wageTypeId, CreateAccountInfo("EWA_PCT_A"), new DateTime(2025, 1, 1), 70);

        var exception = await Should.ThrowAsync<UserFriendlyException>(() =>
            AddRowAsync(service, employeeId, wageTypeId, CreateAccountInfo("EWA_PCT_B"), new DateTime(2025, 1, 1), 40));

        exception.Message.ShouldContain("E-PCT-Pct Employee");
        exception.Message.ShouldContain("110");
    }

    // ---- Finance Posting list ----

    [Fact]
    public async Task Should_List_Every_Employee_With_Codes_When_No_Employee_Given()
    {
        var firstId = CreateEmployee("E-L1", "First Person");
        var secondId = CreateEmployee("E-L2", "Second Person");
        var wageTypeId = CreateWageType("EWA_LIST");
        var accountInfoId = CreateAccountInfo("EWA_LIST_A");
        var service = CreateAppService();

        await AddRowAsync(service, firstId, wageTypeId, accountInfoId, new DateTime(2025, 1, 1));
        await AddRowAsync(service, secondId, wageTypeId, accountInfoId, new DateTime(2025, 1, 1));

        var all = await service.GetAll(new GetAllEmployeeWageAccountsInput { WageTypeId = wageTypeId });
        all.TotalCount.ShouldBe(2);
        all.Items.ShouldContain(i => i.EmployeeCode == "E-L1" && i.AccountInfoCode == "EWA_LIST_A");

        var filtered = await service.GetAll(new GetAllEmployeeWageAccountsInput { Filter = "Second" });
        filtered.Items.ShouldHaveSingleItem().EmployeeId.ShouldBe(secondId);
    }

    [Fact]
    public async Task Should_Return_The_Employee_With_The_Row_For_Edit()
    {
        var employeeId = CreateEmployee("E-EDIT", "Edit Person");
        var wageTypeId = CreateWageType("EWA_EDIT");
        var service = CreateAppService();
        await AddRowAsync(service, employeeId, wageTypeId, CreateAccountInfo("EWA_EDIT_A"), new DateTime(2025, 1, 1));

        var output = await service.GetEmployeeWageAccountForEdit(new Abp.Application.Services.Dto.EntityDto(RowsOf(employeeId, wageTypeId)[0].Id));

        output.EmployeeCode.ShouldBe("E-EDIT");
        output.EmployeeFullNameEn.ShouldBe("Edit Person");
    }

    [Fact]
    public async Task Should_Offer_Every_Employee_In_The_Lookup()
    {
        CreateEmployee("E-LK1", "Lookup One");
        CreateEmployee("E-LK2", "Lookup Two");
        var service = CreateAppService();

        var result = await service.GetEmployeesForLookup(new GetEmployeeWageAccountEmployeesInput { Filter = "Lookup" });

        result.Items.Select(i => i.Code).ShouldBe(new[] { "E-LK1", "E-LK2" });
    }

    // ---- Copy WageAccount Assignment ----

    [Fact]
    public async Task Copy_By_Employee_Should_Copy_Open_Rows_From_The_New_Effective_Date()
    {
        var fromId = CreateEmployee("E-CF");
        var toId = CreateEmployee("E-CT");
        var wageTypeId = CreateWageType("EWA_CE1");
        var accountInfoId = CreateAccountInfo("EWA_CE_A");
        var service = CreateAppService();
        await AddRowAsync(service, fromId, wageTypeId, accountInfoId, new DateTime(2024, 1, 1));
        await AddRowAsync(service, fromId, wageTypeId, CreateAccountInfo("EWA_CE_B"), new DateTime(2025, 1, 1));

        var output = await service.Copy(new CopyEmployeeWageAccountsInput
        {
            CopyType = EmployeeWageAccountCopyType.Employee,
            FromEmployeeId = fromId,
            ToEmployeeId = toId,
            ToEffectiveDate = new DateTime(2025, 5, 1)
        });

        // Only the row still open (from 2025) is copied, dated To Effective Date.
        output.CreatedCount.ShouldBe(1);
        var copied = RowsOf(toId, wageTypeId).Single();
        copied.StartDate.ShouldBe(new DateTime(2025, 5, 1));
        copied.EndDate.ShouldBe(InfiniteEndDate);
        copied.CostPercentage.ShouldBe(100);
    }

    [Fact]
    public async Task Copy_By_Employee_Should_Skip_A_Row_The_Target_Already_Has_Open()
    {
        var fromId = CreateEmployee("E-SF");
        var toId = CreateEmployee("E-ST");
        var wageTypeId = CreateWageType("EWA_CE2");
        var accountInfoId = CreateAccountInfo("EWA_CE_C");
        var service = CreateAppService();
        await AddRowAsync(service, fromId, wageTypeId, accountInfoId, new DateTime(2025, 1, 1));
        await AddRowAsync(service, toId, wageTypeId, accountInfoId, new DateTime(2024, 1, 1));

        var output = await service.Copy(new CopyEmployeeWageAccountsInput
        {
            CopyType = EmployeeWageAccountCopyType.Employee,
            FromEmployeeId = fromId,
            ToEmployeeId = toId,
            ToEffectiveDate = new DateTime(2025, 5, 1)
        });

        output.CreatedCount.ShouldBe(0);
        RowsOf(toId, wageTypeId).Count.ShouldBe(1);
    }

    [Fact]
    public async Task Copy_By_Employee_Should_Require_The_To_Effective_Date()
    {
        var service = CreateAppService();

        await Should.ThrowAsync<UserFriendlyException>(() => service.Copy(new CopyEmployeeWageAccountsInput
        {
            CopyType = EmployeeWageAccountCopyType.Employee,
            FromEmployeeId = CreateEmployee(),
            ToEmployeeId = CreateEmployee()
        }));
    }

    [Fact]
    public async Task Copy_By_Wage_Type_Should_Copy_To_The_New_And_Its_Arrear_Wage_Type()
    {
        var employeeId = CreateEmployee("E-WT");
        var fromWageTypeId = CreateWageType("EWA_WTF");
        var toWageTypeId = CreateWageType("EWA_WTT", includeInFIPosting: true);
        var arrearWageTypeId = CreateWageType("EWA_WTA", includeInArrearPay: true, arrearSourceWageTypeId: toWageTypeId);
        var accountInfoId = CreateAccountInfo("EWA_WT_A");
        var service = CreateAppService();
        await AddRowAsync(service, employeeId, fromWageTypeId, accountInfoId, new DateTime(2025, 2, 1));

        var output = await service.Copy(new CopyEmployeeWageAccountsInput
        {
            CopyType = EmployeeWageAccountCopyType.WageType,
            FromWageTypeId = fromWageTypeId,
            ToWageTypeId = toWageTypeId
        });

        output.CreatedCount.ShouldBe(2);
        RowsOf(employeeId, toWageTypeId).Single().StartDate.ShouldBe(new DateTime(2025, 2, 1));
        RowsOf(employeeId, arrearWageTypeId).Single().AccountInfoId.ShouldBe(accountInfoId);
    }

    [Fact]
    public async Task Copy_By_Wage_Type_Should_Require_Both_Wage_Types()
    {
        var service = CreateAppService();

        await Should.ThrowAsync<UserFriendlyException>(() => service.Copy(new CopyEmployeeWageAccountsInput
        {
            CopyType = EmployeeWageAccountCopyType.WageType,
            FromWageTypeId = CreateWageType("EWA_WTR")
        }));
    }

    [Fact]
    public async Task Copy_Lookups_Should_Filter_The_Wage_Types_As_Legacy()
    {
        var employeeId = CreateEmployee();
        var usedId = CreateWageType("EWA_LK_USED");
        var unusedId = CreateWageType("EWA_LK_UNUSED");
        var postedId = CreateWageType("EWA_LK_POST", includeInFIPosting: true);
        var timeTypeId = CreateWageType("EWA_LK_TIME", includeInFIPosting: true, billingType: BillingType.TimeType);
        var arrearId = CreateWageType("EWA_LK_ARR", includeInFIPosting: true, includeInArrearPay: true);
        var service = CreateAppService();
        await AddRowAsync(service, employeeId, usedId, CreateAccountInfo("EWA_LK_A"), new DateTime(2025, 1, 1));

        var lookups = await service.GetCopyLookups();

        lookups.FromWageTypes.Select(w => w.Id).ShouldContain(usedId);
        lookups.FromWageTypes.Select(w => w.Id).ShouldNotContain(unusedId);
        lookups.ToWageTypes.Select(w => w.Id).ShouldContain(postedId);
        lookups.ToWageTypes.Select(w => w.Id).ShouldNotContain(timeTypeId);
        lookups.ToWageTypes.Select(w => w.Id).ShouldNotContain(arrearId);
        lookups.ToWageTypes.Select(w => w.Id).ShouldNotContain(unusedId);
    }
}
