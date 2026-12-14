using System;
using System.Linq;
using System.Threading.Tasks;
using Abp.Application.Services.Dto;
using Abp.Domain.Uow;
using Abp.UI;
using HCMv3.GeneralMasterInfo;
using HCMv3.PersonnelAdministration;
using HCMv3.PersonnelAdministration.Dto;
using HCMv3.PersonnelAdministration.Services;
using HCMv3.Workflow;
using Shouldly;
using Xunit;

namespace HCMv3.Tests.PersonnelAdministration;

// ReSharper disable once InconsistentNaming
public class EmployeeBanksAppService_Tests : AppTestBase
{
    private readonly IEmployeeBanksAppService _appService;

    public EmployeeBanksAppService_Tests()
    {
        LoginAsDefaultTenantAdmin();
        _appService = Resolve<IEmployeeBanksAppService>();
    }

    private Employee CreateTestEmployee(string code)
    {
        Nationality nationality = null;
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
                NationalityId = nationality.Id
            }).Entity;
        });
        return employee;
    }

    private Bank CreateTestBank(string code)
    {
        Bank bank = null;
        UsingDbContext(context =>
        {
            bank = context.Set<Bank>().Add(new Bank
            {
                TenantId = AbpSession.TenantId ?? 1,
                Code = code,
                NameEn = code,
                NameAr = code
            }).Entity;
        });
        return bank;
    }

    [Fact]
    public async Task Should_Create_EmployeeBank()
    {
        //Arrange
        var employee = CreateTestEmployee("EB100");
        var bank = CreateTestBank("BK100");

        //Act
        await _appService.CreateOrEdit(new CreateOrEditEmployeeBankDto
        {
            EmployeeId = employee.Id,
            BankId = bank.Id,
            StartDate = new DateTime(2024, 1, 1),
            PaymentType = PaymentType.Bank
        });

        //Assert
        var result = await _appService.GetAll(new GetAllEmployeeBanksInput { EmployeeId = employee.Id });
        result.TotalCount.ShouldBe(1);
        result.Items[0].BankNameEn.ShouldBe("BK100");
    }

    [Fact]
    public async Task Should_Throw_When_Bank_Missing_For_Bank_PaymentType()
    {
        //Arrange
        var employee = CreateTestEmployee("EB200");

        //Act & Assert
        await Assert.ThrowsAsync<UserFriendlyException>(async () =>
            await _appService.CreateOrEdit(new CreateOrEditEmployeeBankDto
            {
                EmployeeId = employee.Id,
                StartDate = new DateTime(2024, 1, 1),
                PaymentType = PaymentType.Bank
            }));
    }

    private async Task WithUnitOfWorkAsync(Func<Task> action)
    {
        using var uow = Resolve<IUnitOfWorkManager>().Begin();
        await action();
        await uow.CompleteAsync();
    }

    private async Task<int> AddAsync(int employeeId, int bankId, DateTime startDate)
    {
        await _appService.CreateOrEdit(new CreateOrEditEmployeeBankDto
        {
            EmployeeId = employeeId,
            BankId = bankId,
            StartDate = startDate,
            PaymentType = PaymentType.Bank,
            AccountNum = startDate.ToString("yyyyMMdd")
        });

        var id = 0;
        UsingDbContext(context => id = context.Set<EmployeeBank>()
            .Single(b => b.EmployeeId == employeeId && b.StartDate == startDate).Id);
        return id;
    }

    private (DateTime Start, DateTime End)[] Periods(int employeeId)
    {
        (DateTime, DateTime)[] periods = null;
        UsingDbContext(context => periods = context.Set<EmployeeBank>()
            .Where(b => b.EmployeeId == employeeId && !b.IsDeleted)
            .OrderBy(b => b.StartDate)
            .Select(b => new ValueTuple<DateTime, DateTime>(b.StartDate, b.EndDate))
            .ToArray());
        return periods;
    }

    [Fact]
    public async Task Should_Leave_The_Only_Record_Open_Ended()
    {
        //Arrange
        var employee = CreateTestEmployee("EB300");
        var bank = CreateTestBank("BK300");

        //Act
        await AddAsync(employee.Id, bank.Id, new DateTime(2024, 1, 1));

        //Assert
        Periods(employee.Id).ShouldBe(new[] { (new DateTime(2024, 1, 1), EmployeeBankEndDateChain.OpenEnded) });
    }

    [Fact]
    public async Task Should_Close_The_Previous_Record_The_Day_Before_A_New_One()
    {
        //Arrange
        var employee = CreateTestEmployee("EB400");
        var bank = CreateTestBank("BK400");
        await AddAsync(employee.Id, bank.Id, new DateTime(2024, 1, 1));

        //Act
        await AddAsync(employee.Id, bank.Id, new DateTime(2025, 3, 1));

        //Assert
        Periods(employee.Id).ShouldBe(new[]
        {
            (new DateTime(2024, 1, 1), new DateTime(2025, 2, 28)),
            (new DateTime(2025, 3, 1), EmployeeBankEndDateChain.OpenEnded)
        });
    }

    [Fact]
    public async Task Should_End_A_Back_Dated_Record_Before_The_Next_One()
    {
        //Arrange
        var employee = CreateTestEmployee("EB500");
        var bank = CreateTestBank("BK500");
        await AddAsync(employee.Id, bank.Id, new DateTime(2024, 1, 1));
        await AddAsync(employee.Id, bank.Id, new DateTime(2025, 1, 1));

        //Act
        await AddAsync(employee.Id, bank.Id, new DateTime(2024, 7, 1));

        //Assert
        Periods(employee.Id).ShouldBe(new[]
        {
            (new DateTime(2024, 1, 1), new DateTime(2024, 6, 30)),
            (new DateTime(2024, 7, 1), new DateTime(2024, 12, 31)),
            (new DateTime(2025, 1, 1), EmployeeBankEndDateChain.OpenEnded)
        });
    }

    [Fact]
    public async Task Should_Rechain_When_An_Effective_Date_Is_Moved()
    {
        //Arrange
        var employee = CreateTestEmployee("EB600");
        var bank = CreateTestBank("BK600");
        await AddAsync(employee.Id, bank.Id, new DateTime(2024, 1, 1));
        var secondId = await AddAsync(employee.Id, bank.Id, new DateTime(2025, 1, 1));

        //Act
        await _appService.CreateOrEdit(new CreateOrEditEmployeeBankDto
        {
            Id = secondId,
            EmployeeId = employee.Id,
            BankId = bank.Id,
            StartDate = new DateTime(2025, 6, 1),
            PaymentType = PaymentType.Bank
        });

        //Assert
        Periods(employee.Id).ShouldBe(new[]
        {
            (new DateTime(2024, 1, 1), new DateTime(2025, 5, 31)),
            (new DateTime(2025, 6, 1), EmployeeBankEndDateChain.OpenEnded)
        });
    }

    [Fact]
    public async Task Should_Reopen_The_Previous_Record_When_The_Latest_Is_Deleted()
    {
        //Arrange
        var employee = CreateTestEmployee("EB700");
        var bank = CreateTestBank("BK700");
        await AddAsync(employee.Id, bank.Id, new DateTime(2024, 1, 1));
        var latestId = await AddAsync(employee.Id, bank.Id, new DateTime(2025, 1, 1));

        //Act
        await _appService.Delete(new EntityDto(latestId));

        //Assert
        Periods(employee.Id).ShouldBe(new[] { (new DateTime(2024, 1, 1), EmployeeBankEndDateChain.OpenEnded) });
    }

    [Fact]
    public async Task Should_Not_Let_A_Pending_Request_Close_The_Current_Account()
    {
        //Arrange
        var employee = CreateTestEmployee("EB800");
        var bank = CreateTestBank("BK800");
        await AddAsync(employee.Id, bank.Id, new DateTime(2024, 1, 1));
        UsingDbContext(context => context.Set<EmployeeBank>().Add(new EmployeeBank
        {
            TenantId = AbpSession.TenantId ?? 1,
            EmployeeId = employee.Id,
            BankId = bank.Id,
            StartDate = new DateTime(2025, 1, 1),
            EndDate = EmployeeBankEndDateChain.OpenEnded,
            PaymentType = PaymentType.Bank,
            WorkflowStatus = RequestStatus.Open
        }));

        //Act
        await WithUnitOfWorkAsync(() => Resolve<EmployeeBankEndDateChain>().RecalculateAsync(employee.Id));

        //Assert
        Periods(employee.Id)[0].ShouldBe((new DateTime(2024, 1, 1), EmployeeBankEndDateChain.OpenEnded));
    }

    [Fact]
    public async Task Should_Not_Return_An_End_Date_For_Edit()
    {
        //Arrange
        var employee = CreateTestEmployee("EB900");
        var bank = CreateTestBank("BK900");
        var id = await AddAsync(employee.Id, bank.Id, new DateTime(2024, 1, 1));

        //Act
        var result = await _appService.GetEmployeeBankForEdit(new EntityDto(id));

        //Assert
        result.EmployeeBank.StartDate.ShouldBe(new DateTime(2024, 1, 1));
        typeof(CreateOrEditEmployeeBankDto).GetProperty("EndDate").ShouldBeNull();
    }

    [Fact]
    public async Task Should_List_Every_Employees_Banks_And_Filter_By_Text()
    {
        //Arrange
        var first = CreateTestEmployee("EB910");
        var second = CreateTestEmployee("EB920");
        var bank = CreateTestBank("BK910");
        var otherBank = CreateTestBank("BK920");
        await AddAsync(first.Id, bank.Id, new DateTime(2024, 1, 1));
        await AddAsync(second.Id, otherBank.Id, new DateTime(2024, 1, 1));

        //Act
        var all = await _appService.GetAll(new GetAllEmployeeBanksInput { Sorting = "accountNum ASC" });
        var byBank = await _appService.GetAll(new GetAllEmployeeBanksInput { Filter = " BK920 " });
        var byEmployee = await _appService.GetAll(new GetAllEmployeeBanksInput { Filter = "EB910" });

        //Assert
        all.Items.Select(i => i.EmployeeCode).ShouldBe(new[] { "EB910", "EB920" }, ignoreOrder: true);
        byBank.Items.Single().EmployeeCode.ShouldBe("EB920");
        byEmployee.Items.Single().BankNameEn.ShouldBe("BK910");
    }

    [Fact]
    public async Task Should_Offer_Every_Employee_In_The_Lookup()
    {
        //Arrange
        CreateTestEmployee("EB1000");
        CreateTestEmployee("EB930");

        //Act
        var result = await _appService.GetEmployeesForLookup(new GetEmployeeBankEmployeesInput { Filter = "EB" });

        //Assert -- shorter codes first, so EB930 comes before EB1000
        result.Items.Select(i => i.Code).ShouldBe(new[] { "EB930", "EB1000" });
    }

    [Fact]
    public async Task Should_Return_The_Employee_For_Edit()
    {
        //Arrange
        var employee = CreateTestEmployee("EB940");
        var id = await AddAsync(employee.Id, CreateTestBank("BK940").Id, new DateTime(2024, 1, 1));

        //Act
        var result = await _appService.GetEmployeeBankForEdit(new EntityDto(id));

        //Assert
        result.EmployeeCode.ShouldBe("EB940");
        result.EmployeeFullNameEn.ShouldBe("F L");
    }

    [Fact]
    public async Task Should_Refuse_A_Record_Without_An_Employee()
    {
        var bank = CreateTestBank("BK950");

        await Should.ThrowAsync<UserFriendlyException>(() => _appService.CreateOrEdit(new CreateOrEditEmployeeBankDto
        {
            BankId = bank.Id,
            StartDate = new DateTime(2024, 1, 1),
            PaymentType = PaymentType.Bank
        }));
    }
}
