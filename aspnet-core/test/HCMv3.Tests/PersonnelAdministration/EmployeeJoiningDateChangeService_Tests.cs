using System;
using System.Linq;
using System.Threading.Tasks;
using Abp.Domain.Uow;
using HCMv3.GeneralMasterInfo;
using HCMv3.PayrollManagement;
using HCMv3.PersonnelAdministration;
using HCMv3.PersonnelAdministration.Services;
using HCMv3.SystemSecurity;
using HCMv3.TimeManagement;
using Shouldly;
using Xunit;

namespace HCMv3.Tests.PersonnelAdministration;

/// <summary>
/// Legacy <c>Employee.ValidateJoiningDate</c> cascade (Employee.cs 1776-1995). Every test starts from an employee who
/// joined on 01/01/2020 with the hire-time records dated the same day.
/// </summary>
// ReSharper disable once InconsistentNaming
public class EmployeeJoiningDateChangeService_Tests : AppTestBase
{
    private static readonly DateTime OldJoining = new(2020, 1, 1);
    private static readonly DateTime LaterJoining = new(2020, 3, 15);
    private static readonly DateTime EarlierJoining = new(2019, 11, 20);

    private readonly IEmployeeJoiningDateChangeService _service;
    private readonly IUnitOfWorkManager _unitOfWorkManager;

    public EmployeeJoiningDateChangeService_Tests()
    {
        LoginAsDefaultTenantAdmin();
        _service = Resolve<IEmployeeJoiningDateChangeService>();
        _unitOfWorkManager = Resolve<IUnitOfWorkManager>();
    }

    #region Fixtures

    private int TenantId => AbpSession.TenantId ?? 1;

    private int CreateEmployee(string code)
    {
        return UsingDbContext(context =>
        {
            var nationality = context.Nationalities.Add(new Nationality
            {
                TenantId = TenantId,
                Code = Guid.NewGuid().ToString("N").Substring(0, 8),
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
                JoiningDate = OldJoining,
                ProbationEndDate = OldJoining.AddDays(90),
                NationalityId = nationality.Id
            }).Entity;
            context.SaveChanges();
            return employee.Id;
        });
    }

    private int AddContract(int employeeId, DateTime start)
    {
        return UsingDbContext(context =>
        {
            var type = context.Set<ContractType>().Add(new ContractType
            {
                TenantId = TenantId, Code = Guid.NewGuid().ToString("N").Substring(0, 8), NameEn = "CT", NameAr = "CT"
            }).Entity;
            context.SaveChanges();
            var row = context.Set<EmployeeContract>().Add(new EmployeeContract
            {
                TenantId = TenantId, EmployeeId = employeeId, ContractTypeId = type.Id, StartDate = start, EndDate = new DateTime(9999, 12, 31)
            }).Entity;
            context.SaveChanges();
            return row.Id;
        });
    }

    private int AddOrgAssignment(int employeeId, DateTime start)
    {
        return UsingDbContext(context =>
        {
            var row = context.Set<EmployeeOrgAssignment>().Add(new EmployeeOrgAssignment
            {
                TenantId = TenantId, EmployeeId = employeeId, StartDate = start, EndDate = new DateTime(9999, 12, 31)
            }).Entity;
            context.SaveChanges();
            return row.Id;
        });
    }

    private int AddBasicPay(int employeeId, DateTime start)
    {
        return UsingDbContext(context =>
        {
            var row = context.Set<EmployeeBasicPay>().Add(new EmployeeBasicPay
            {
                TenantId = TenantId, EmployeeId = employeeId, StartDate = start, EndDate = new DateTime(9999, 12, 31)
            }).Entity;
            context.SaveChanges();
            return row.Id;
        });
    }

    private int AddBank(int employeeId, DateTime start)
    {
        return UsingDbContext(context =>
        {
            var row = context.Set<EmployeeBank>().Add(new EmployeeBank
            {
                TenantId = TenantId, EmployeeId = employeeId, StartDate = start, EndDate = new DateTime(9999, 12, 31)
            }).Entity;
            context.SaveChanges();
            return row.Id;
        });
    }

    private int AddManager(int employeeId, int managerId, DateTime start)
    {
        return UsingDbContext(context =>
        {
            var row = context.Set<EmployeeManager>().Add(new EmployeeManager
            {
                TenantId = TenantId, EmployeeId = employeeId, ManagerId = managerId, StartDate = start, EndDate = new DateTime(9999, 12, 31)
            }).Entity;
            context.SaveChanges();
            return row.Id;
        });
    }

    private int AddTimePolicy(int employeeId, DateTime start)
    {
        return UsingDbContext(context =>
        {
            var policy = context.Set<TimePolicy>().Add(new TimePolicy
            {
                TenantId = TenantId, Code = Guid.NewGuid().ToString("N").Substring(0, 8), NameEn = "TP", NameAr = "TP"
            }).Entity;
            context.SaveChanges();
            var row = context.Set<EmployeeTimePolicy>().Add(new EmployeeTimePolicy
            {
                TenantId = TenantId, EmployeeId = employeeId, TimePolicyId = policy.Id, StartDate = start, EndDate = new DateTime(9999, 12, 31)
            }).Entity;
            context.SaveChanges();
            return row.Id;
        });
    }

    private int AddDutyPeriod(int employeeId, DateTime start)
    {
        return UsingDbContext(context =>
        {
            var period = context.Set<DutyPeriod>().Add(new DutyPeriod
            {
                TenantId = TenantId, Code = Guid.NewGuid().ToString("N").Substring(0, 8), NameEn = "DP", NameAr = "DP",
                StartDate = new DateTime(2019, 1, 1), EndDate = new DateTime(9999, 12, 31)
            }).Entity;
            context.SaveChanges();
            var row = context.Set<EmployeeDutyPeriod>().Add(new EmployeeDutyPeriod
            {
                TenantId = TenantId, EmployeeId = employeeId, DutyPeriodId = period.Id, StartDate = start, EndDate = new DateTime(9999, 12, 31)
            }).Entity;
            context.SaveChanges();
            return row.Id;
        });
    }

    private int AddAction(int employeeId, string personalActionCode, DateTime start)
    {
        return UsingDbContext(context =>
        {
            var action = context.Set<PersonalAction>().FirstOrDefault(a => a.Code == personalActionCode)
                         ?? context.Set<PersonalAction>().Add(new PersonalAction
                         {
                             TenantId = TenantId, Code = personalActionCode, NameEn = "PA" + personalActionCode, NameAr = "PA" + personalActionCode
                         }).Entity;
            context.SaveChanges();
            var reason = context.Set<PersonalActionReason>().Add(new PersonalActionReason
            {
                TenantId = TenantId, Code = Guid.NewGuid().ToString("N").Substring(0, 8), NameEn = "R", NameAr = "R", PersonalActionId = action.Id
            }).Entity;
            context.SaveChanges();
            var row = context.Set<EmployeeAction>().Add(new EmployeeAction
            {
                TenantId = TenantId, EmployeeId = employeeId, PersonalActionId = action.Id, ActionReasonId = reason.Id, StartDate = start
            }).Entity;
            context.SaveChanges();
            return row.Id;
        });
    }

    private void AddTimeRegisterDays(int employeeId, params DateTime[] days)
    {
        UsingDbContext(context =>
        {
            foreach (var day in days)
            {
                context.Set<TimeRegister>().Add(new TimeRegister { TenantId = TenantId, EmployeeId = employeeId, DayDate = day });
            }
        });
    }

    private int AddPayrollStatus(int employeeId, DateTime earliestMasterDataChange, DateTime nextTimeEvaluationFrom, DateTime? earliestRetroAccountingDate = null)
    {
        return UsingDbContext(context =>
        {
            var row = context.Set<EmployeePayrollStatus>().Add(new EmployeePayrollStatus
            {
                TenantId = TenantId,
                EmployeeId = employeeId,
                EarliestRetroAccountingDate = earliestRetroAccountingDate ?? OldJoining,
                EarliestMasterDataChange = earliestMasterDataChange,
                NextTimeEvaluationFrom = nextTimeEvaluationFrom
            }).Entity;
            context.SaveChanges();
            return row.Id;
        });
    }

    private async Task ApplyAsync(int employeeId, DateTime newJoiningDate)
    {
        using (var uow = _unitOfWorkManager.Begin())
        {
            var employee = UsingDbContext(context => context.Set<Employee>().Single(e => e.Id == employeeId));
            employee.JoiningDate = newJoiningDate;
            await _service.ApplyAsync(employee, OldJoining);
            await uow.CompleteAsync();
        }
    }

    private DateTime StartDateOf<T>(int id) where T : Abp.Domain.Entities.Entity<int>, IEmployeeDatedRecord =>
        UsingDbContext(context => context.Set<T>().Single(r => r.Id == id).StartDate);

    #endregion

    [Fact]
    public async Task Should_Do_Nothing_When_The_Joining_Date_Is_Unchanged()
    {
        var employeeId = CreateEmployee("JD100");
        var contractId = AddContract(employeeId, OldJoining);
        AddTimeRegisterDays(employeeId, new DateTime(2019, 12, 31));

        await ApplyAsync(employeeId, OldJoining);

        StartDateOf<EmployeeContract>(contractId).ShouldBe(OldJoining);
        UsingDbContext(context => context.Set<TimeRegister>().Count(r => r.EmployeeId == employeeId && !r.IsDeleted)).ShouldBe(1);
        UsingDbContext(context => context.Set<RetroReasonLog>().Count(r => r.EmployeeId == employeeId)).ShouldBe(0);
    }

    [Fact]
    public async Task Should_Move_The_First_Hire_Time_Records_To_The_New_Joining_Date()
    {
        var employeeId = CreateEmployee("JD110");
        var managerId = CreateEmployee("JD110M");
        var contractId = AddContract(employeeId, OldJoining);
        var orgId = AddOrgAssignment(employeeId, OldJoining);
        var payId = AddBasicPay(employeeId, OldJoining);
        var bankId = AddBank(employeeId, OldJoining);
        var mgrId = AddManager(employeeId, managerId, OldJoining);
        var policyId = AddTimePolicy(employeeId, OldJoining);

        await ApplyAsync(employeeId, LaterJoining);

        StartDateOf<EmployeeContract>(contractId).ShouldBe(LaterJoining);
        StartDateOf<EmployeeOrgAssignment>(orgId).ShouldBe(LaterJoining);
        StartDateOf<EmployeeBasicPay>(payId).ShouldBe(LaterJoining);
        StartDateOf<EmployeeBank>(bankId).ShouldBe(LaterJoining);
        StartDateOf<EmployeeManager>(mgrId).ShouldBe(LaterJoining);
        StartDateOf<EmployeeTimePolicy>(policyId).ShouldBe(LaterJoining);
    }

    /// <summary>Legacy OrderBy(StartDate).FirstOrDefault(): only the earliest record of each kind moves.</summary>
    [Fact]
    public async Task Should_Leave_Later_Records_Of_The_Same_Kind_Alone()
    {
        var employeeId = CreateEmployee("JD120");
        // Legacy MyBaseObject.OnSaving (and PayrollRetroTrigger here) refuse a record dated before the employee's
        // Earliest Retro Accounting Date, so back-dating the joining date needs that floor lowered first.
        AddPayrollStatus(employeeId, new DateTime(2020, 6, 1), new DateTime(2020, 6, 1), earliestRetroAccountingDate: new DateTime(2019, 1, 1));
        var firstId = AddContract(employeeId, OldJoining);
        var secondId = AddContract(employeeId, new DateTime(2021, 1, 1));

        await ApplyAsync(employeeId, EarlierJoining);

        StartDateOf<EmployeeContract>(firstId).ShouldBe(EarlierJoining);
        StartDateOf<EmployeeContract>(secondId).ShouldBe(new DateTime(2021, 1, 1));
    }

    /// <summary>Legacy: duty periods are month-aligned, so the first one starts on the 1st of the joining month.</summary>
    [Fact]
    public async Task Should_Move_The_First_Duty_Period_To_The_First_Of_The_Joining_Month()
    {
        var employeeId = CreateEmployee("JD130");
        var dutyId = AddDutyPeriod(employeeId, OldJoining);

        await ApplyAsync(employeeId, LaterJoining);

        StartDateOf<EmployeeDutyPeriod>(dutyId).ShouldBe(new DateTime(2020, 3, 1));
    }

    [Fact]
    public async Task Should_Move_The_Hiring_Action_But_Not_Other_Actions()
    {
        var employeeId = CreateEmployee("JD140");
        var hireId = AddAction(employeeId, EmployeeJoiningDateChangeService.JoiningPersonalActionCode, OldJoining);
        var otherId = AddAction(employeeId, "JD140X", new DateTime(2020, 6, 1));

        await ApplyAsync(employeeId, LaterJoining);

        UsingDbContext(context => context.Set<EmployeeAction>().Single(a => a.Id == hireId).StartDate).ShouldBe(LaterJoining);
        UsingDbContext(context => context.Set<EmployeeAction>().Single(a => a.Id == otherId).StartDate).ShouldBe(new DateTime(2020, 6, 1));
    }

    [Fact]
    public async Task Should_Delete_Time_Register_Days_Before_A_Later_Joining_Date()
    {
        var employeeId = CreateEmployee("JD150");
        AddTimeRegisterDays(employeeId, new DateTime(2020, 1, 1), new DateTime(2020, 3, 14), new DateTime(2020, 3, 15), new DateTime(2020, 3, 16));

        await ApplyAsync(employeeId, LaterJoining);

        // TimeRegister is soft-deleted; the test context has no soft-delete filter, so exclude deleted rows explicitly.
        var remaining = UsingDbContext(context =>
            context.Set<TimeRegister>().Where(r => r.EmployeeId == employeeId && !r.IsDeleted).Select(r => r.DayDate).OrderBy(d => d).ToList());
        remaining.ShouldBe(new[] { new DateTime(2020, 3, 15), new DateTime(2020, 3, 16) });
    }

    /// <summary>Legacy only deletes when the date moves later; an earlier joining date keeps every day.</summary>
    [Fact]
    public async Task Should_Keep_Time_Register_Days_When_The_Joining_Date_Moves_Earlier()
    {
        var employeeId = CreateEmployee("JD160");
        AddTimeRegisterDays(employeeId, new DateTime(2020, 1, 1), new DateTime(2020, 1, 2));

        await ApplyAsync(employeeId, EarlierJoining);

        UsingDbContext(context => context.Set<TimeRegister>().Count(r => r.EmployeeId == employeeId && !r.IsDeleted)).ShouldBe(2);
    }

    [Fact]
    public async Task Should_Lower_Payroll_Status_Dates_And_Log_The_Retro_Reason()
    {
        var employeeId = CreateEmployee("JD170");
        var statusId = AddPayrollStatus(employeeId, new DateTime(2020, 6, 1), new DateTime(2020, 6, 1));

        await ApplyAsync(employeeId, EarlierJoining);

        var status = UsingDbContext(context => context.Set<EmployeePayrollStatus>().Single(s => s.Id == statusId));
        status.EarliestMasterDataChange.ShouldBe(EarlierJoining);
        status.NextTimeEvaluationFrom.ShouldBe(EarlierJoining);

        var log = UsingDbContext(context => context.Set<RetroReasonLog>().Single(r => r.EmployeeId == employeeId));
        log.RetroDate.ShouldBe(EarlierJoining);
        log.RetroReason.ShouldBe("Joining Date changed from 01/01/2020 to 20/11/2019");
        log.EntityObjectName.ShouldBe(typeof(Employee).FullName);
    }

    /// <summary>Legacy moves the dates DOWN only: a pending earlier change is never shortened.</summary>
    [Fact]
    public async Task Should_Not_Raise_Payroll_Status_Dates_That_Are_Already_Earlier()
    {
        var employeeId = CreateEmployee("JD180");
        var pending = new DateTime(2019, 6, 1);
        var statusId = AddPayrollStatus(employeeId, pending, pending);

        await ApplyAsync(employeeId, LaterJoining);

        var status = UsingDbContext(context => context.Set<EmployeePayrollStatus>().Single(s => s.Id == statusId));
        status.EarliestMasterDataChange.ShouldBe(pending);
        status.NextTimeEvaluationFrom.ShouldBe(pending);
        UsingDbContext(context => context.Set<RetroReasonLog>().Count(r => r.EmployeeId == employeeId)).ShouldBe(0);
    }

    [Fact]
    public async Task Should_Create_The_Payroll_Status_On_The_Joining_Date_When_The_Employee_Has_None()
    {
        var employeeId = CreateEmployee("JD190");

        await ApplyAsync(employeeId, LaterJoining);

        var status = UsingDbContext(context => context.Set<EmployeePayrollStatus>().Single(s => s.EmployeeId == employeeId));
        status.EarliestMasterDataChange.ShouldBe(LaterJoining);
        status.NextTimeEvaluationFrom.ShouldBe(LaterJoining);
        UsingDbContext(context => context.Set<RetroReasonLog>().Count(r => r.EmployeeId == employeeId)).ShouldBe(1);
    }
}
