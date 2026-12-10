using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Abp.Application.Services.Dto;
using Abp.Domain.Repositories;
using Abp.UI;
using HCMv3.PayrollManagement;
using NSubstitute;
using HCMv3.PersonnelAdministration;
using HCMv3.TimeManagement;
using HCMv3.TimeManagement.Dto;
using Shouldly;
using Xunit;

namespace HCMv3.Tests.TimeManagement;

// ReSharper disable once InconsistentNaming
public class EmployeeTimePoliciesAppService_Tests : TimeManagementAppServiceTestBase
{
    private EmployeeTimePoliciesAppService CreateAppService()
    {
        // SalaryRegister has no table in the standalone test context, so its repository is list-backed; the
        // service's default NullAsyncQueryableExecuter runs both kinds of query.
        var salaryRegisterRepository = Substitute.For<IRepository<SalaryRegister>>();
        salaryRegisterRepository.GetAll().Returns(_ => _salaryRegisters.AsQueryable());

        return CreateService(() => new EmployeeTimePoliciesAppService(
            FakeRepository.For<EmployeeTimePolicy>(Context),
            FakeRepository.For<TimeRegister>(Context),
            salaryRegisterRepository));
    }

    private readonly List<SalaryRegister> _salaryRegisters = new();

    private int CreateNationality()
    {
        var entity = new HCMv3.GeneralMasterInfo.Nationality
        {
            TenantId = AbpSession.TenantId ?? 1,
            NameEn = "Local",
            NameAr = "محلي"
        };
        Context.Nationalities.Add(entity);
        Context.SaveChanges();
        return entity.Id;
    }

    private int CreateEmployee(string firstName)
    {
        var entity = new Employee
        {
            TenantId = AbpSession.TenantId ?? 1,
            FirstNameEn = firstName,
            LastNameEn = "Doe",
            FirstNameAr = firstName,
            LastNameAr = "Doe",
            FullNameEn = firstName,
            FullNameAr = firstName,
            NationalityId = CreateNationality()
        };
        Context.Employees.Add(entity);
        Context.SaveChanges();
        return entity.Id;
    }

    private int CreateTimePolicy(string code)
    {
        var entity = new TimePolicy
        {
            TenantId = AbpSession.TenantId ?? 1,
            Code = code,
            NameEn = code,
            NameAr = code
        };
        Context.TimePolicies.Add(entity);
        Context.SaveChanges();
        return entity.Id;
    }

    [Fact]
    public async Task Should_Create_EmployeeTimePolicy()
    {
        var employeeId = CreateEmployee("John");
        var timePolicyId = CreateTimePolicy("TP1");
        var service = CreateAppService();

        await service.CreateOrEdit(new CreateOrEditEmployeeTimePolicyDto
        {
            EmployeeId = employeeId,
            TimePolicyId = timePolicyId,
            StartDate = new DateTime(2026, 1, 1)
        });

        var result = await service.GetAll(new GetAllEmployeeTimePoliciesInput());
        result.TotalCount.ShouldBe(1);
        result.Items[0].EmployeeId.ShouldBe(employeeId);
        result.Items[0].EndDate.ShouldBe(new DateTime(9999, 12, 31));
    }

    [Fact]
    public async Task Should_Throw_On_Duplicate_StartDate_For_Same_Employee()
    {
        var employeeId = CreateEmployee("Jane");
        var timePolicyId = CreateTimePolicy("TP2");
        var service = CreateAppService();

        await service.CreateOrEdit(new CreateOrEditEmployeeTimePolicyDto
        {
            EmployeeId = employeeId,
            TimePolicyId = timePolicyId,
            StartDate = new DateTime(2026, 1, 1)
        });

        await Should.ThrowAsync<UserFriendlyException>(async () =>
            await service.CreateOrEdit(new CreateOrEditEmployeeTimePolicyDto
            {
                EmployeeId = employeeId,
                TimePolicyId = timePolicyId,
                StartDate = new DateTime(2026, 1, 1)
            }));
    }

    [Fact]
    public async Task Should_Auto_Chain_EndDate_When_New_Record_Starts()
    {
        var employeeId = CreateEmployee("Alex");
        var timePolicyId = CreateTimePolicy("TP3");
        var service = CreateAppService();

        await service.CreateOrEdit(new CreateOrEditEmployeeTimePolicyDto
        {
            EmployeeId = employeeId,
            TimePolicyId = timePolicyId,
            StartDate = new DateTime(2020, 1, 1)
        });

        await service.CreateOrEdit(new CreateOrEditEmployeeTimePolicyDto
        {
            EmployeeId = employeeId,
            TimePolicyId = timePolicyId,
            StartDate = new DateTime(2021, 1, 1)
        });

        var records = Context.EmployeeTimePolicies
            .Where(e => e.EmployeeId == employeeId)
            .OrderBy(e => e.StartDate)
            .ToList();

        records.Count.ShouldBe(2);
        records[0].EndDate.ShouldBe(new DateTime(2020, 12, 31));
        records[1].EndDate.ShouldBe(new DateTime(9999, 12, 31));
    }

    [Fact]
    public async Task Should_Restore_Infinite_EndDate_On_Delete_Of_Latest_Record()
    {
        var employeeId = CreateEmployee("Sam");
        var timePolicyId = CreateTimePolicy("TP4");
        var service = CreateAppService();

        await service.CreateOrEdit(new CreateOrEditEmployeeTimePolicyDto
        {
            EmployeeId = employeeId,
            TimePolicyId = timePolicyId,
            StartDate = new DateTime(2020, 1, 1)
        });

        await service.CreateOrEdit(new CreateOrEditEmployeeTimePolicyDto
        {
            EmployeeId = employeeId,
            TimePolicyId = timePolicyId,
            StartDate = new DateTime(2021, 1, 1)
        });

        var secondRecordId = Context.EmployeeTimePolicies
            .Single(e => e.EmployeeId == employeeId && e.StartDate == new DateTime(2021, 1, 1)).Id;

        await service.Delete(new EntityDto(secondRecordId));

        var remaining = Context.EmployeeTimePolicies.Single(e => e.EmployeeId == employeeId);
        remaining.EndDate.ShouldBe(new DateTime(9999, 12, 31));
    }

    private async Task<int> CreateAssignmentAsync(EmployeeTimePoliciesAppService service, int employeeId, DateTime startDate)
    {
        await service.CreateOrEdit(new CreateOrEditEmployeeTimePolicyDto
        {
            EmployeeId = employeeId,
            TimePolicyId = CreateTimePolicy("TP" + Guid.NewGuid().ToString("N").Substring(0, 6)),
            StartDate = startDate
        });

        return Context.EmployeeTimePolicies.Single(e => e.EmployeeId == employeeId && e.StartDate == startDate).Id;
    }

    [Fact]
    public async Task Should_Not_Delete_When_TimeRegister_Exists_In_Window()
    {
        var employeeId = CreateEmployee("Tim");
        var service = CreateAppService();
        var id = await CreateAssignmentAsync(service, employeeId, new DateTime(2026, 1, 1));

        Context.TimeRegisters.Add(new TimeRegister
        {
            TenantId = AbpSession.TenantId ?? 1,
            EmployeeId = employeeId,
            DayDate = new DateTime(2026, 3, 10)
        });
        Context.SaveChanges();

        await Should.ThrowAsync<UserFriendlyException>(async () => await service.Delete(new EntityDto(id)));

        Context.EmployeeTimePolicies.Count(e => e.Id == id).ShouldBe(1);
    }

    [Fact]
    public async Task Should_Not_Delete_When_SalaryRegister_Exists_In_Window()
    {
        var employeeId = CreateEmployee("Sal");
        var service = CreateAppService();
        var id = await CreateAssignmentAsync(service, employeeId, new DateTime(2026, 1, 1));

        _salaryRegisters.Add(new SalaryRegister { EmployeeId = employeeId, ForPeriod = new DateTime(2026, 2, 1) });

        await Should.ThrowAsync<UserFriendlyException>(async () => await service.Delete(new EntityDto(id)));
    }

    [Fact]
    public async Task Should_Delete_When_Registers_Are_Outside_Window_Or_For_Another_Employee()
    {
        var employeeId = CreateEmployee("Out");
        var otherEmployeeId = CreateEmployee("Other");
        var service = CreateAppService();
        var id = await CreateAssignmentAsync(service, employeeId, new DateTime(2026, 1, 1));

        Context.TimeRegisters.Add(new TimeRegister
        {
            TenantId = AbpSession.TenantId ?? 1,
            EmployeeId = employeeId,
            DayDate = new DateTime(2025, 12, 31)
        });
        Context.SaveChanges();
        _salaryRegisters.Add(new SalaryRegister { EmployeeId = otherEmployeeId, ForPeriod = new DateTime(2026, 2, 1) });

        await service.Delete(new EntityDto(id));

        Context.EmployeeTimePolicies.Count(e => e.Id == id).ShouldBe(0);
    }

    [Fact]
    public async Task Should_Filter_All_Employees_List_By_Employee_Name()
    {
        var john = CreateEmployee("Johnathan");
        var mary = CreateEmployee("Mary");
        var service = CreateAppService();
        await CreateAssignmentAsync(service, john, new DateTime(2026, 1, 1));
        await CreateAssignmentAsync(service, mary, new DateTime(2026, 1, 1));

        var result = await service.GetAll(new GetAllEmployeeTimePoliciesInput { Filter = "Johna" });

        result.TotalCount.ShouldBe(1);
        result.Items[0].EmployeeId.ShouldBe(john);
        result.Items[0].EmployeeFullNameEn.ShouldBe("Johnathan");
    }
}
