using System;
using System.Linq;
using System.Threading.Tasks;
using Abp.Application.Services.Dto;
using Abp.Domain.Entities;
using HCMv3.GeneralMasterInfo;
using HCMv3.PersonnelAdministration;
using HCMv3.PersonnelAdministration.Dto;
using Shouldly;
using Xunit;

namespace HCMv3.Tests.PersonnelAdministration;

// ReSharper disable once InconsistentNaming
public class EmployeeRejoinsAppService_Tests : AppTestBase
{
    private readonly IEmployeeRejoinsAppService _appService;

    public EmployeeRejoinsAppService_Tests()
    {
        LoginAsDefaultTenantAdmin();
        _appService = Resolve<IEmployeeRejoinsAppService>();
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

    [Fact]
    public async Task Should_Save_The_Rejoin_With_Its_Ticks()
    {
        //Arrange
        var employee = CreateTestEmployee("R100");

        //Act
        await _appService.CreateOrEdit(new CreateOrEditEmployeeRejoinDto
        {
            EmployeeId = employee.Id,
            RejoinDate = new DateTime(2023, 1, 1),
            CarryForwardLeaveBalance = true,
            CarryForwardTicketBalance = false,
            CarryForwardIndemnityBalance = true,
            CarryForwardLoanBalance = false
        });

        //Assert
        var result = await _appService.GetAll(new GetAllEmployeeRejoinsInput { EmployeeId = employee.Id });
        result.TotalCount.ShouldBe(1);
        result.Items[0].CarryForwardLeaveBalance.ShouldBeTrue();
        result.Items[0].CarryForwardTicketBalance.ShouldBeFalse();
    }

    [Fact]
    public async Task Should_Return_The_Create_New_Employee_Code_Tick_For_Edit()
    {
        //Arrange
        var employee = CreateTestEmployee("R101");
        int rejoinId = 0;
        UsingDbContext(context =>
        {
            context.Set<EmployeeRejoin>().Add(new EmployeeRejoin
            {
                TenantId = AbpSession.TenantId ?? 1,
                EmployeeId = employee.Id,
                RejoinDate = new DateTime(2023, 1, 1),
                CreateNewEmployeeCode = true
            });
            context.SaveChanges();
            rejoinId = context.Set<EmployeeRejoin>().First(r => r.EmployeeId == employee.Id).Id;
        });

        //Act
        var result = await _appService.GetEmployeeRejoinForEdit(new EntityDto(rejoinId));

        //Assert
        result.EmployeeRejoin.CreateNewEmployeeCode.ShouldBeTrue();
    }

    [Fact]
    public async Task Should_Return_The_Employee_Code_And_Name_For_Edit()
    {
        //Arrange
        var employee = CreateTestEmployee("R102");
        var rejoinId = UsingDbContext(context =>
        {
            var rejoin = context.Set<EmployeeRejoin>().Add(new EmployeeRejoin
            {
                TenantId = AbpSession.TenantId ?? 1,
                EmployeeId = employee.Id,
                RejoinDate = new DateTime(2023, 1, 1)
            }).Entity;
            context.SaveChanges();
            return rejoin.Id;
        });

        //Act
        var result = await _appService.GetEmployeeRejoinForEdit(new EntityDto(rejoinId));

        //Assert
        result.EmployeeCode.ShouldBe("R102");
        result.EmployeeFullNameEn.ShouldBe("F L");
    }

    [Fact]
    public async Task Should_Filter_The_List_By_Employee_Code()
    {
        //Arrange
        var match = CreateTestEmployee("RJF1");
        var other = CreateTestEmployee("XYZ9");
        UsingDbContext(context =>
        {
            foreach (var id in new[] { match.Id, other.Id })
            {
                context.Set<EmployeeRejoin>().Add(new EmployeeRejoin
                {
                    TenantId = AbpSession.TenantId ?? 1,
                    EmployeeId = id,
                    RejoinDate = new DateTime(2023, 1, 1)
                });
            }
        });

        //Act
        var result = await _appService.GetAll(new GetAllEmployeeRejoinsInput { Filter = "RJF1" });

        //Assert
        result.Items.ShouldHaveSingleItem().EmployeeId.ShouldBe(match.Id);
    }

    [Fact]
    public async Task Should_Offer_Only_Employees_With_A_Full_And_Final_Payment_In_The_Lookup()
    {
        //Arrange
        var settled = CreateTestEmployee("RJL1");
        var notSettled = CreateTestEmployee("RJL2");
        UsingDbContext(context =>
        {
            context.Set<EmployeeFnFPayment>().Add(new EmployeeFnFPayment
            {
                TenantId = AbpSession.TenantId ?? 1,
                EmployeeId = settled.Id,
                CompensationDate = new DateTime(2022, 12, 31)
            });
        });

        //Act
        var result = await _appService.GetEmployeesForLookup(new GetEmployeeRejoinEmployeesInput());

        //Assert
        result.Items.ShouldContain(e => e.Id == settled.Id);
        result.Items.ShouldNotContain(e => e.Id == notSettled.Id);
    }

    [Fact]
    public async Task Should_Throw_When_Balances_Are_Asked_For_An_Unknown_Employee()
    {
        //Act & Assert
        await Assert.ThrowsAsync<Abp.UI.UserFriendlyException>(async () =>
            await _appService.GetRejoinBalances(new EntityDto(99999)));
    }

    [Fact]
    public async Task Should_Throw_When_Rejoin_Not_Found_For_Edit()
    {
        //Act & Assert
        await Assert.ThrowsAsync<EntityNotFoundException>(async () =>
            await _appService.GetEmployeeRejoinForEdit(new EntityDto(99999)));
    }
}
