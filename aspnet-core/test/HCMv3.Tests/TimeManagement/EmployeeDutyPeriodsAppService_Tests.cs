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
public class EmployeeDutyPeriodsAppService_Tests : TimeManagementAppServiceTestBase
{
    private readonly List<SalaryRegister> _salaryRegisters = new();

    private EmployeeDutyPeriodsAppService CreateAppService(bool enableRosterDuty = false)
    {
        // SalaryRegister has no table in the standalone test context, so its repository is list-backed.
        var salaryRegisterRepository = Substitute.For<IRepository<SalaryRegister>>();
        salaryRegisterRepository.GetAll().Returns(_ => _salaryRegisters.AsQueryable());

        return CreateService(() => new EmployeeDutyPeriodsAppService(
            FakeRepository.For<EmployeeDutyPeriod>(Context),
            FakeRepository.For<TimeRegister>(Context),
            salaryRegisterRepository,
            RosterDutySettings.With(enableRosterDuty)));
    }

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

    private int CreateDutyPeriod(string code)
    {
        var entity = new DutyPeriod
        {
            TenantId = AbpSession.TenantId ?? 1,
            Code = code,
            NameEn = code,
            NameAr = code,
            StartDate = new DateTime(2020, 1, 1),
            EndDate = new DateTime(9999, 12, 31)
        };
        Context.DutyPeriods.Add(entity);
        Context.SaveChanges();
        return entity.Id;
    }

    [Fact]
    public async Task Should_Create_EmployeeDutyPeriod()
    {
        var employeeId = CreateEmployee("John");
        var dutyPeriodId = CreateDutyPeriod("DP1");
        var service = CreateAppService();

        await service.CreateOrEdit(new CreateOrEditEmployeeDutyPeriodDto
        {
            EmployeeId = employeeId,
            DutyPeriodId = dutyPeriodId,
            StartDate = new DateTime(2026, 1, 1)
        });

        var result = await service.GetAll(new GetAllEmployeeDutyPeriodsInput());
        result.TotalCount.ShouldBe(1);
        result.Items[0].EmployeeId.ShouldBe(employeeId);
        result.Items[0].EndDate.ShouldBe(new DateTime(9999, 12, 31));
    }

    [Fact]
    public async Task Should_Throw_On_Duplicate_StartDate_For_Same_Employee()
    {
        var employeeId = CreateEmployee("Jane");
        var dutyPeriodId = CreateDutyPeriod("DP2");
        var service = CreateAppService();

        await service.CreateOrEdit(new CreateOrEditEmployeeDutyPeriodDto
        {
            EmployeeId = employeeId,
            DutyPeriodId = dutyPeriodId,
            StartDate = new DateTime(2026, 1, 1)
        });

        await Should.ThrowAsync<UserFriendlyException>(async () =>
            await service.CreateOrEdit(new CreateOrEditEmployeeDutyPeriodDto
            {
                EmployeeId = employeeId,
                DutyPeriodId = dutyPeriodId,
                StartDate = new DateTime(2026, 1, 1)
            }));
    }

    [Fact]
    public async Task Should_Auto_Chain_EndDate_When_New_Record_Starts()
    {
        var employeeId = CreateEmployee("Alex");
        var dutyPeriodId = CreateDutyPeriod("DP3");
        var service = CreateAppService();

        await service.CreateOrEdit(new CreateOrEditEmployeeDutyPeriodDto
        {
            EmployeeId = employeeId,
            DutyPeriodId = dutyPeriodId,
            StartDate = new DateTime(2020, 1, 1)
        });

        await service.CreateOrEdit(new CreateOrEditEmployeeDutyPeriodDto
        {
            EmployeeId = employeeId,
            DutyPeriodId = dutyPeriodId,
            StartDate = new DateTime(2021, 1, 1)
        });

        var records = Context.EmployeeDutyPeriods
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
        var dutyPeriodId = CreateDutyPeriod("DP4");
        var service = CreateAppService();

        await service.CreateOrEdit(new CreateOrEditEmployeeDutyPeriodDto
        {
            EmployeeId = employeeId,
            DutyPeriodId = dutyPeriodId,
            StartDate = new DateTime(2020, 1, 1)
        });

        await service.CreateOrEdit(new CreateOrEditEmployeeDutyPeriodDto
        {
            EmployeeId = employeeId,
            DutyPeriodId = dutyPeriodId,
            StartDate = new DateTime(2021, 1, 1)
        });

        var secondRecordId = Context.EmployeeDutyPeriods
            .Single(e => e.EmployeeId == employeeId && e.StartDate == new DateTime(2021, 1, 1)).Id;

        await service.Delete(new Abp.Application.Services.Dto.EntityDto(secondRecordId));

        var remaining = Context.EmployeeDutyPeriods.Single(e => e.EmployeeId == employeeId);
        remaining.EndDate.ShouldBe(new DateTime(9999, 12, 31));
    }

    private async Task<int> CreateAssignmentAsync(EmployeeDutyPeriodsAppService service, int employeeId, DateTime startDate, int startPoint = 0)
    {
        await service.CreateOrEdit(new CreateOrEditEmployeeDutyPeriodDto
        {
            EmployeeId = employeeId,
            DutyPeriodId = CreateDutyPeriod("DP" + Guid.NewGuid().ToString("N").Substring(0, 6)),
            StartDate = startDate,
            StartPoint = startPoint
        });

        return Context.EmployeeDutyPeriods.Single(e => e.EmployeeId == employeeId && e.StartDate == startDate).Id;
    }

    [Fact]
    public async Task Should_Save_And_Return_StartPoint()
    {
        var employeeId = CreateEmployee("Roster");
        var service = CreateAppService(enableRosterDuty: true);
        var id = await CreateAssignmentAsync(service, employeeId, new DateTime(2026, 1, 1), startPoint: 9);

        (await service.GetAll(new GetAllEmployeeDutyPeriodsInput())).Items.Single().StartPoint.ShouldBe(9);

        var edit = (await service.GetEmployeeDutyPeriodForEdit(new EntityDto(id))).EmployeeDutyPeriod;
        edit.StartPoint.ShouldBe(9);
        edit.StartPoint = 3;
        await service.CreateOrEdit(edit);

        Context.EmployeeDutyPeriods.Single().StartPoint.ShouldBe(3);
    }

    [Fact]
    public async Task Should_Report_Whether_Roster_Duty_Is_Enabled()
    {
        (await CreateAppService(enableRosterDuty: true).GetSettings()).EnableRosterDuty.ShouldBeTrue();
        (await CreateAppService().GetSettings()).EnableRosterDuty.ShouldBeFalse();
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

        Context.EmployeeDutyPeriods.Count(e => e.Id == id).ShouldBe(1);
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
    public async Task Should_Delete_When_Registers_Are_For_Another_Employee()
    {
        var employeeId = CreateEmployee("Out");
        var otherEmployeeId = CreateEmployee("Other");
        var service = CreateAppService();
        var id = await CreateAssignmentAsync(service, employeeId, new DateTime(2026, 1, 1));

        _salaryRegisters.Add(new SalaryRegister { EmployeeId = otherEmployeeId, ForPeriod = new DateTime(2026, 2, 1) });

        await service.Delete(new EntityDto(id));

        Context.EmployeeDutyPeriods.Count().ShouldBe(0);
    }

    [Fact]
    public async Task Should_Filter_All_Employees_List_By_Employee_Name()
    {
        var service = CreateAppService();
        await CreateAssignmentAsync(service, CreateEmployee("Alice"), new DateTime(2026, 1, 1));
        await CreateAssignmentAsync(service, CreateEmployee("Bob"), new DateTime(2026, 1, 1));

        var result = await service.GetAll(new GetAllEmployeeDutyPeriodsInput { Filter = "Ali" });

        result.TotalCount.ShouldBe(1);
        result.Items[0].EmployeeFullNameEn.ShouldBe("Alice");
    }
}
