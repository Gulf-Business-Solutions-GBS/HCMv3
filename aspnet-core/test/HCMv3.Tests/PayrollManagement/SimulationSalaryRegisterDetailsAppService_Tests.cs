using System;
using System.Threading.Tasks;
using HCMv3.PayrollManagement;
using HCMv3.PayrollManagement.Dto;
using HCMv3.PersonnelAdministration;
using Shouldly;
using Xunit;

namespace HCMv3.Tests.PayrollManagement;

// ReSharper disable once InconsistentNaming
public class SimulationSalaryRegisterDetailsAppService_Tests : PayrollManagementAppServiceTestBase
{
    private SimulationSalaryRegisterDetailsAppService CreateAppService()
    {
        return CreateService(() => new SimulationSalaryRegisterDetailsAppService(FakeRepository.For<SimulationSalaryRegisterDetail>(Context)));
    }

    private int CreateEmployee()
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
            JoiningDate = new DateTime(2020, 1, 1)
        };
        Context.Employees.Add(entity);
        Context.SaveChanges();
        return entity.Id;
    }

    private int CreatePayrollReasonType(string code)
    {
        var entity = new PayrollReasonType { TenantId = AbpSession.TenantId ?? 1, Code = code, NameEn = code, NameAr = code };
        Context.PayrollReasonTypes.Add(entity);
        Context.SaveChanges();
        return entity.Id;
    }

    private int CreateWageType(string code)
    {
        var entity = new WageType { TenantId = AbpSession.TenantId ?? 1, Code = code, NameEn = code, NameAr = code, PayrollOrder = 1 };
        Context.WageTypes.Add(entity);
        Context.SaveChanges();
        return entity.Id;
    }

    private int CreateSimulationSalaryRegister(int employeeId, int payrollReasonTypeId)
    {
        var entity = new SimulationSalaryRegister
        {
            TenantId = AbpSession.TenantId ?? 1,
            EmployeeId = employeeId,
            ForPeriod = new DateTime(2026, 1, 1),
            InPeriod = new DateTime(2026, 1, 1),
            PayrollRunType = PayrollRunType.Regular,
            PayrollResultType = PayrollResultType.Current,
            PayrollReasonTypeId = payrollReasonTypeId
        };
        Context.SimulationSalaryRegisters.Add(entity);
        Context.SaveChanges();
        return entity.Id;
    }

    [Fact]
    public async Task Should_Create_And_Retrieve_SimulationSalaryRegisterDetail()
    {
        var employeeId = CreateEmployee();
        var reasonTypeId = CreatePayrollReasonType("SSRD_RT1");
        var registerId = CreateSimulationSalaryRegister(employeeId, reasonTypeId);
        var wageTypeId = CreateWageType("SSRD_WT1");
        var service = CreateAppService();

        await service.CreateOrEdit(new CreateOrEditSimulationSalaryRegisterDetailDto
        {
            SimulationSalaryRegisterId = registerId,
            WageTypeId = wageTypeId,
            Rate = 10,
            Number = 5,
            Amount = 50
        });

        var result = await service.GetAll(new GetAllSimulationSalaryRegisterDetailsInput { SimulationSalaryRegisterId = registerId });
        result.TotalCount.ShouldBe(1);
        result.Items[0].Amount.ShouldBe(50);
    }

    [Fact]
    public async Task Should_List_Lines_In_Payslip_Order_With_Wage_Type_Colouring_Fields()
    {
        var employeeId = CreateEmployee();
        var reasonTypeId = CreatePayrollReasonType("SSRD_RT2");
        var registerId = CreateSimulationSalaryRegister(employeeId, reasonTypeId);
        var deduction = new WageType
        {
            TenantId = AbpSession.TenantId ?? 1, Code = "SSRD_DED", NameEn = "Ded", NameAr = "Ded",
            PayrollOrder = 20, BillingType = BillingType.Deduction, DontImpactNetPay = true
        };
        var earning = new WageType
        {
            TenantId = AbpSession.TenantId ?? 1, Code = "SSRD_ERN", NameEn = "Ern", NameAr = "Ern",
            PayrollOrder = 10, BillingType = BillingType.Earning
        };
        Context.WageTypes.AddRange(deduction, earning);
        Context.SaveChanges();
        var service = CreateAppService();
        // Created deduction first, so Id order and payslip order differ.
        await service.CreateOrEdit(new CreateOrEditSimulationSalaryRegisterDetailDto { SimulationSalaryRegisterId = registerId, WageTypeId = deduction.Id, Amount = 5 });
        await service.CreateOrEdit(new CreateOrEditSimulationSalaryRegisterDetailDto { SimulationSalaryRegisterId = registerId, WageTypeId = earning.Id, Amount = 100 });

        var result = await service.GetAll(new GetAllSimulationSalaryRegisterDetailsInput { SimulationSalaryRegisterId = registerId });

        result.Items[0].WageTypeCode.ShouldBe("SSRD_ERN");
        result.Items[0].PayrollOrder.ShouldBe(10);
        result.Items[0].BillingType.ShouldBe(BillingType.Earning);
        result.Items[1].WageTypeCode.ShouldBe("SSRD_DED");
        result.Items[1].BillingType.ShouldBe(BillingType.Deduction);
        result.Items[1].DontImpactNetPay.ShouldBeTrue();
    }
}
