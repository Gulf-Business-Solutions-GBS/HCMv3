using System;
using System.Linq;
using System.Threading.Tasks;
using Abp.Application.Services.Dto;
using Abp.UI;
using HCMv3.GeneralMasterInfo;
using HCMv3.PayrollManagement;
using HCMv3.PersonnelAdministration;
using HCMv3.PersonnelAdministration.Dto;
using HCMv3.PersonnelAdministration.Services;
using HCMv3.SystemSettings;
using HCMv3.TimeManagement;
using Shouldly;
using Xunit;

namespace HCMv3.Tests.PersonnelAdministration;

/// <summary>
/// The legacy (LHRMS) "Employee Exit" calculations and side effects: planned last day, last-day defaulting, notice
/// period, the Full &amp; Final and duplicate-exit refusals, contract end date, time register clean-up, reactivation
/// on delete/revoke, and the list screen's search and employee lookup.
/// </summary>
// ReSharper disable once InconsistentNaming
public class EmployeeSeparationsAppService_Exit_Tests : AppTestBase
{
    private readonly IEmployeeSeparationsAppService _appService;

    public EmployeeSeparationsAppService_Exit_Tests()
    {
        LoginAsDefaultTenantAdmin();
        _appService = Resolve<IEmployeeSeparationsAppService>();
    }

    private int TenantId => AbpSession.TenantId ?? 1;

    private Employee CreateEmployee(string code, EmployeeStatus status = EmployeeStatus.Active)
    {
        Nationality nationality = null;
        Employee employee = null;
        UsingDbContext(context =>
        {
            nationality = context.Nationalities.Add(new Nationality
            {
                TenantId = TenantId,
                Code = Guid.NewGuid().ToString("N").Substring(0, 8),
                NameEn = "N",
                NameAr = "N"
            }).Entity;
        });

        UsingDbContext(context =>
        {
            employee = context.Set<Employee>().Add(new Employee
            {
                TenantId = TenantId,
                Code = code,
                FirstNameEn = "F",
                LastNameEn = "L",
                FirstNameAr = "ف",
                LastNameAr = "ل",
                FullNameEn = "Exit " + code,
                FullNameAr = "ف ل",
                BirthDate = new DateTime(1990, 1, 1),
                JoiningDate = new DateTime(2020, 1, 1),
                ProbationEndDate = new DateTime(2020, 4, 1),
                NationalityId = nationality.Id,
                Status = status
            }).Entity;
        });
        return employee;
    }

    private SeparationReason CreateReason(string code)
    {
        SeparationReason reason = null;
        UsingDbContext(context =>
        {
            reason = context.Set<SeparationReason>().Add(new SeparationReason
            {
                TenantId = TenantId,
                Code = code,
                NameEn = code,
                NameAr = code
            }).Entity;
        });
        return reason;
    }

    private CreateOrEditEmployeeSeparationDto NewExit(int employeeId, int reasonId, DateTime submission, DateTime lastDay)
    {
        return new CreateOrEditEmployeeSeparationDto
        {
            EmployeeId = employeeId,
            SubmissionDate = submission,
            LastDayInService = lastDay,
            SeparationType = SeparationType.Resignation,
            SeparationReasonId = reasonId
        };
    }

    private EmployeeSeparation GetStoredExit(int employeeId)
    {
        EmployeeSeparation stored = null;
        UsingDbContext(context => stored = context.Set<EmployeeSeparation>().Single(s => s.EmployeeId == employeeId));
        return stored;
    }

    [Fact]
    public async Task Should_Plan_The_Last_Day_As_The_Last_Day_In_Service_On_Create()
    {
        // Arrange
        var employee = CreateEmployee("EX01");
        var reason = CreateReason("EXR01");
        var input = NewExit(employee.Id, reason.Id, new DateTime(2023, 1, 1), new DateTime(2023, 3, 31));
        input.PlannedLastDayInService = new DateTime(2030, 1, 1); // whatever the screen sent

        // Act
        await _appService.CreateOrEdit(input);

        // Assert
        GetStoredExit(employee.Id).PlannedLastDayInService.ShouldBe(new DateTime(2023, 3, 31));
    }

    [Fact]
    public async Task Should_Keep_The_Planned_Last_Day_When_The_Last_Day_Moves_On_Edit()
    {
        // Arrange
        var employee = CreateEmployee("EX02");
        var reason = CreateReason("EXR02");
        await _appService.CreateOrEdit(NewExit(employee.Id, reason.Id, new DateTime(2023, 1, 1), new DateTime(2023, 3, 31)));
        var id = GetStoredExit(employee.Id).Id;

        // Act
        var edit = NewExit(employee.Id, reason.Id, new DateTime(2023, 1, 1), new DateTime(2023, 4, 30));
        edit.Id = id;
        await _appService.CreateOrEdit(edit);

        // Assert
        var stored = GetStoredExit(employee.Id);
        stored.LastDayInService.ShouldBe(new DateTime(2023, 4, 30));
        stored.PlannedLastDayInService.ShouldBe(new DateTime(2023, 3, 31));
    }

    [Fact]
    public async Task Should_Default_A_Blank_Last_Day_To_The_Submission_Date_With_A_One_Day_Notice()
    {
        // Arrange
        var employee = CreateEmployee("EX03");
        var reason = CreateReason("EXR03");

        // Act
        await _appService.CreateOrEdit(NewExit(employee.Id, reason.Id, new DateTime(2023, 5, 10), default));

        // Assert
        var stored = GetStoredExit(employee.Id);
        stored.LastDayInService.ShouldBe(new DateTime(2023, 5, 10));
        stored.NoticePeriodDays.ShouldBe(1);
    }

    [Theory]
    [InlineData(false, 31)]
    [InlineData(true, 30)]
    public async Task Should_Return_The_Notice_Period_For_The_Dialog(bool excludeSubmissionDate, int expectedDays)
    {
        // Arrange
        UsingDbContext(context =>
        {
            var settings = context.Set<ManageGeneralSettings>().FirstOrDefault(s => s.TenantId == TenantId)
                           ?? context.Set<ManageGeneralSettings>().Add(new ManageGeneralSettings { TenantId = TenantId }).Entity;
            settings.NoticePeriodDaysExcludingSubmissionDate = excludeSubmissionDate;
        });

        // Act
        var days = await _appService.GetNoticePeriodDays(new GetEmployeeSeparationNoticePeriodInput
        {
            SubmissionDate = new DateTime(2023, 1, 1),
            LastDayInService = new DateTime(2023, 1, 31)
        });

        // Assert
        days.ShouldBe(expectedDays);
    }

    [Fact]
    public async Task Should_Return_One_Day_Notice_When_There_Is_No_Last_Day_Yet()
    {
        var days = await _appService.GetNoticePeriodDays(new GetEmployeeSeparationNoticePeriodInput
        {
            SubmissionDate = new DateTime(2023, 1, 1),
            LastDayInService = null
        });

        days.ShouldBe(1);
    }

    [Fact]
    public async Task Should_Refuse_An_Exit_When_Full_And_Final_Payment_Is_Already_Made()
    {
        // Arrange
        var employee = CreateEmployee("EX04");
        var reason = CreateReason("EXR04");
        UsingDbContext(context => context.Set<EmployeeFnFPayment>().Add(new EmployeeFnFPayment
        {
            TenantId = TenantId,
            EmployeeId = employee.Id,
            CompensationDate = new DateTime(2023, 2, 28)
        }));

        // Act / Assert
        await Should.ThrowAsync<UserFriendlyException>(() =>
            _appService.CreateOrEdit(NewExit(employee.Id, reason.Id, new DateTime(2023, 1, 1), new DateTime(2023, 2, 28))));
    }

    [Fact]
    public async Task Should_Refuse_A_Second_Unrevoked_Exit()
    {
        // Arrange
        var employee = CreateEmployee("EX05");
        var reason = CreateReason("EXR05");
        await _appService.CreateOrEdit(NewExit(employee.Id, reason.Id, new DateTime(2023, 1, 1), new DateTime(2023, 1, 31)));

        // Act / Assert
        await Should.ThrowAsync<UserFriendlyException>(() =>
            _appService.CreateOrEdit(NewExit(employee.Id, reason.Id, new DateTime(2023, 6, 1), new DateTime(2023, 6, 30))));
    }

    [Fact]
    public async Task Should_Allow_A_New_Exit_Once_The_Previous_One_Is_Revoked()
    {
        // Arrange
        var employee = CreateEmployee("EX06");
        var reason = CreateReason("EXR06");
        await _appService.CreateOrEdit(NewExit(employee.Id, reason.Id, new DateTime(2023, 1, 1), new DateTime(2023, 1, 31)));
        var first = GetStoredExit(employee.Id);
        var revoke = NewExit(employee.Id, reason.Id, first.SubmissionDate, first.LastDayInService);
        revoke.Id = first.Id;
        revoke.RevokeDate = new DateTime(2023, 1, 20);
        await _appService.CreateOrEdit(revoke);

        // Act
        await _appService.CreateOrEdit(NewExit(employee.Id, reason.Id, new DateTime(2023, 6, 1), new DateTime(2023, 6, 30)));

        // Assert
        var result = await _appService.GetAll(new GetAllEmployeeSeparationsInput { EmployeeId = employee.Id });
        result.TotalCount.ShouldBe(2);
    }

    [Fact]
    public async Task Should_End_The_Latest_Contract_On_The_Last_Day_And_Reopen_It_On_Revoke()
    {
        // Arrange
        var employee = CreateEmployee("EX07");
        var reason = CreateReason("EXR07");
        int contractId = 0;
        UsingDbContext(context =>
        {
            var type = context.Set<ContractType>().Add(new ContractType { TenantId = TenantId, Code = "CTX07", NameEn = "C", NameAr = "C" }).Entity;
            context.SaveChanges();
            context.Set<EmployeeContract>().Add(new EmployeeContract
            {
                TenantId = TenantId, EmployeeId = employee.Id, ContractTypeId = type.Id,
                StartDate = new DateTime(2020, 1, 1), EndDate = new DateTime(2021, 12, 31)
            });
            var latest = context.Set<EmployeeContract>().Add(new EmployeeContract
            {
                TenantId = TenantId, EmployeeId = employee.Id, ContractTypeId = type.Id,
                StartDate = new DateTime(2022, 1, 1), EndDate = new DateTime(9999, 12, 31)
            }).Entity;
            context.SaveChanges();
            contractId = latest.Id;
        });

        // Act: exit
        await _appService.CreateOrEdit(NewExit(employee.Id, reason.Id, new DateTime(2023, 1, 1), new DateTime(2023, 3, 31)));

        // Assert
        DateTime endDate = default;
        UsingDbContext(context => endDate = context.Set<EmployeeContract>().Single(c => c.Id == contractId).EndDate);
        endDate.ShouldBe(new DateTime(2023, 3, 31));

        // Act: revoke
        var stored = GetStoredExit(employee.Id);
        var revoke = NewExit(employee.Id, reason.Id, stored.SubmissionDate, stored.LastDayInService);
        revoke.Id = stored.Id;
        revoke.RevokeDate = new DateTime(2023, 2, 1);
        await _appService.CreateOrEdit(revoke);

        // Assert
        UsingDbContext(context => endDate = context.Set<EmployeeContract>().Single(c => c.Id == contractId).EndDate);
        endDate.ShouldBe(new DateTime(9999, 12, 31));
    }

    [Fact]
    public async Task Should_Delete_Time_Register_Days_After_The_Last_Day_In_Service()
    {
        // Arrange
        var employee = CreateEmployee("EX08");
        var reason = CreateReason("EXR08");
        UsingDbContext(context =>
        {
            foreach (var day in new[] { new DateTime(2023, 3, 30), new DateTime(2023, 3, 31), new DateTime(2023, 4, 1), new DateTime(2023, 4, 2) })
            {
                context.Set<TimeRegister>().Add(new TimeRegister { TenantId = TenantId, EmployeeId = employee.Id, DayDate = day });
            }
        });

        // Act
        await _appService.CreateOrEdit(NewExit(employee.Id, reason.Id, new DateTime(2023, 1, 1), new DateTime(2023, 3, 31)));

        // Assert
        UsingDbContext(context =>
        {
            // Time register rows are soft-deleted, and this raw context does not filter them out.
            var days = context.Set<TimeRegister>()
                .Where(r => r.EmployeeId == employee.Id && !r.IsDeleted)
                .Select(r => r.DayDate)
                .ToList();
            days.ShouldBe(new[] { new DateTime(2023, 3, 30), new DateTime(2023, 3, 31) }, ignoreOrder: true);
        });
    }

    [Fact]
    public async Task Should_Take_Back_The_Annual_Leave_Accrued_After_The_Last_Day_In_Service()
    {
        // Arrange
        var employee = CreateEmployee("EX16");
        var reason = CreateReason("EXR16");
        UsingDbContext(context =>
        {
            var annualLeave = context.Set<AbsenceType>().FirstOrDefault(t => t.TenantId == TenantId && t.Code == "1")
                              ?? context.Set<AbsenceType>().Add(new AbsenceType
                              {
                                  TenantId = TenantId, Code = "1", NameEn = "Annual Leave", NameAr = "إجازة", IsActive = true
                              }).Entity;
            context.SaveChanges();

            context.Set<EmployeeAbsenceQuota>().Add(new EmployeeAbsenceQuota
            {
                TenantId = TenantId,
                EmployeeId = employee.Id,
                AbsenceTypeId = annualLeave.Id,
                EntitlementFrom = new DateTime(2020, 1, 1),
                EntitlementTo = new DateTime(9999, 12, 31),
                QuotaAccrued = 10,
                ActualQuotaAccrued = 10
            });

            foreach (var day in new[] { new DateTime(2023, 3, 31), new DateTime(2023, 4, 1), new DateTime(2023, 4, 2) })
            {
                context.Set<TimeRegister>().Add(new TimeRegister
                {
                    TenantId = TenantId, EmployeeId = employee.Id, DayDate = day, AnnualLeaveAccrualPerDay = 0.08
                });
            }
        });

        // Act
        await _appService.CreateOrEdit(NewExit(employee.Id, reason.Id, new DateTime(2023, 1, 1), new DateTime(2023, 3, 31)));

        // Assert: only the two days after the last day in service are given back.
        UsingDbContext(context =>
        {
            var quota = context.Set<EmployeeAbsenceQuota>().Single(q => q.EmployeeId == employee.Id);
            quota.QuotaAccrued.ShouldBe(9.84, 0.000001);
            quota.ActualQuotaAccrued.ShouldBe(9.84, 0.000001);
        });
    }

    [Fact]
    public async Task Should_Reactivate_The_Employee_When_A_Past_Exit_Is_Deleted()
    {
        // Arrange
        var employee = CreateEmployee("EX09");
        var reason = CreateReason("EXR09");
        await _appService.CreateOrEdit(NewExit(employee.Id, reason.Id, new DateTime(2023, 1, 1), new DateTime(2023, 1, 31)));
        UsingDbContext(context => context.Set<Employee>().Single(e => e.Id == employee.Id).Status = EmployeeStatus.Inactive);
        var id = GetStoredExit(employee.Id).Id;

        // Act
        await _appService.Delete(new EntityDto(id));

        // Assert
        UsingDbContext(context => context.Set<Employee>().Single(e => e.Id == employee.Id).Status.ShouldBe(EmployeeStatus.Active));
    }

    [Fact]
    public async Task Should_Reactivate_The_Employee_When_A_Past_Exit_Is_Revoked()
    {
        // Arrange
        var employee = CreateEmployee("EX10");
        var reason = CreateReason("EXR10");
        await _appService.CreateOrEdit(NewExit(employee.Id, reason.Id, new DateTime(2023, 1, 1), new DateTime(2023, 1, 31)));
        UsingDbContext(context => context.Set<Employee>().Single(e => e.Id == employee.Id).Status = EmployeeStatus.Inactive);
        var stored = GetStoredExit(employee.Id);

        // Act
        var revoke = NewExit(employee.Id, reason.Id, stored.SubmissionDate, stored.LastDayInService);
        revoke.Id = stored.Id;
        revoke.RevokeDate = new DateTime(2023, 1, 15);
        await _appService.CreateOrEdit(revoke);

        // Assert
        UsingDbContext(context => context.Set<Employee>().Single(e => e.Id == employee.Id).Status.ShouldBe(EmployeeStatus.Active));
    }

    [Fact]
    public async Task Should_Search_The_List_By_Employee_Code_Or_Name()
    {
        // Arrange
        var match = CreateEmployee("EXF11");
        var other = CreateEmployee("EXO12");
        var reason = CreateReason("EXR11");
        await _appService.CreateOrEdit(NewExit(match.Id, reason.Id, new DateTime(2023, 1, 1), new DateTime(2023, 1, 31)));
        await _appService.CreateOrEdit(NewExit(other.Id, reason.Id, new DateTime(2023, 1, 1), new DateTime(2023, 1, 31)));

        // Act
        var result = await _appService.GetAll(new GetAllEmployeeSeparationsInput { Filter = "EXF11" });

        // Assert
        result.Items.Select(i => i.EmployeeId).ShouldBe(new[] { match.Id });
        result.Items[0].EmployeeCode.ShouldBe("EXF11");
    }

    [Fact]
    public async Task Should_List_Employees_For_The_Dialog_Lookup()
    {
        // Arrange
        var employee = CreateEmployee("EXL13");

        // Act
        var result = await _appService.GetEmployeesForLookup(new GetEmployeeSeparationEmployeesInput { Filter = "EXL13" });

        // Assert
        result.Items.Select(i => i.Id).ShouldBe(new[] { employee.Id });
    }

    [Fact]
    public async Task Should_Return_The_Employee_With_The_Exit_For_Edit()
    {
        // Arrange
        var employee = CreateEmployee("EX14");
        var reason = CreateReason("EXR14");
        await _appService.CreateOrEdit(NewExit(employee.Id, reason.Id, new DateTime(2023, 1, 1), new DateTime(2023, 1, 31)));
        var id = GetStoredExit(employee.Id).Id;

        // Act
        var result = await _appService.GetEmployeeSeparationForEdit(new EntityDto(id));

        // Assert
        result.EmployeeCode.ShouldBe("EX14");
        result.EmployeeFullNameEn.ShouldBe("Exit EX14");
        result.EmployeeSeparation.NoticePeriodDays.ShouldBe(31);
    }
}
