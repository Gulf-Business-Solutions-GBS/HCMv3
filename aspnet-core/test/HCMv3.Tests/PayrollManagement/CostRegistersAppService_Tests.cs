using System;
using System.Threading.Tasks;
using HCMv3.PayrollManagement;
using HCMv3.PayrollManagement.Dto;
using HCMv3.PersonnelAdministration;
using Shouldly;
using Xunit;

namespace HCMv3.Tests.PayrollManagement;

// ReSharper disable once InconsistentNaming
public class CostRegistersAppService_Tests : PayrollManagementAppServiceTestBase
{
    private CostRegistersAppService CreateAppService()
    {
        return CreateService(() => new CostRegistersAppService(
            FakeRepository.For<CostRegister>(Context),
            FakeRepository.For<Employee>(Context)));
    }

    private int CreateEmployee(string code = null, string firstName = "F")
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
            Code = code,
            FirstNameEn = firstName,
            FullNameEn = firstName + " L",
            LastNameEn = "L",
            FirstNameAr = "ف",
            LastNameAr = "ل",
            NationalityId = nationality.Id,
            JoiningDate = new DateTime(2020, 1, 1)
        };
        Context.Employees.Add(entity);
        Context.SaveChanges();
        return entity.Id;
    }

    [Fact]
    public async Task Should_Create_And_Retrieve_CostRegister()
    {
        var employeeId = CreateEmployee();
        var service = CreateAppService();

        await service.CreateOrEdit(new CreateOrEditCostRegisterDto
        {
            EmployeeId = employeeId,
            Period = new DateTime(2026, 1, 1),
            PayrollRunType = PayrollRunType.Regular
        });

        var result = await service.GetAll(new GetAllCostRegistersInput { EmployeeId = employeeId });
        result.TotalCount.ShouldBe(1);
        result.Items[0].PayrollRunType.ShouldBe(PayrollRunType.Regular);
    }

    [Fact]
    public async Task Should_Return_One_Register_By_Id()
    {
        var employeeId = CreateEmployee();
        var service = CreateAppService();
        await service.CreateOrEdit(new CreateOrEditCostRegisterDto
        {
            EmployeeId = employeeId,
            Period = new DateTime(2026, 2, 1),
            PayrollRunType = PayrollRunType.Regular
        });
        var id = (await service.GetAll(new GetAllCostRegistersInput { EmployeeId = employeeId })).Items[0].Id;

        var register = await service.GetCostRegister(new Abp.Application.Services.Dto.EntityDto(id));

        register.Id.ShouldBe(id);
        register.EmployeeId.ShouldBe(employeeId);
        register.Period.ShouldBe(new DateTime(2026, 2, 1));
    }

    [Fact]
    public async Task Should_Throw_When_The_Register_Does_Not_Exist()
    {
        var service = CreateAppService();

        await Should.ThrowAsync<Abp.Domain.Entities.EntityNotFoundException>(
            () => service.GetCostRegister(new Abp.Application.Services.Dto.EntityDto(999999)));
    }

    [Fact]
    public async Task Should_List_The_Employee_Code_And_Name()
    {
        var employeeId = CreateEmployee("CR_E1", "Ahmad");
        var service = CreateAppService();
        await service.CreateOrEdit(new CreateOrEditCostRegisterDto
        {
            EmployeeId = employeeId,
            Period = new DateTime(2026, 3, 1),
            PayrollRunType = PayrollRunType.OffCycle
        });

        var item = (await service.GetAll(new GetAllCostRegistersInput { EmployeeId = employeeId })).Items[0];

        item.EmployeeCode.ShouldBe("CR_E1");
        item.EmployeeFullNameEn.ShouldBe("Ahmad L");
    }

    [Fact]
    public async Task Should_Offer_Every_Employee_In_The_Lookup()
    {
        CreateEmployee("CR_LK1", "Lookup");
        var service = CreateAppService();

        var result = await service.GetEmployeesForLookup(new GetCostRegisterEmployeesInput());

        result.Items.ShouldContain(e => e.Code == "CR_LK1" && e.NameEn == "Lookup L");
    }

    [Fact]
    public async Task Should_Filter_The_Employee_Lookup_By_Code_Or_Name()
    {
        CreateEmployee("CR_FA1", "Zayed");
        CreateEmployee("CR_FB1", "Omar");
        var service = CreateAppService();

        var result = await service.GetEmployeesForLookup(new GetCostRegisterEmployeesInput { Filter = "Zayed" });

        result.Items.ShouldContain(e => e.Code == "CR_FA1");
        result.Items.ShouldNotContain(e => e.Code == "CR_FB1");
    }
}
