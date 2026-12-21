using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Abp.Domain.Entities;
using Abp.Domain.Repositories;
using Abp.Localization;
using Abp.UI;
using HCMv3.PayrollManagement;
using HCMv3.PayrollManagement.PayrollLock;
using HCMv3.PayrollManagement.Services;
using HCMv3.PersonnelAdministration;
using HCMv3.PersonnelAdministration.Services;
using HCMv3.SystemSecurity;
using HCMv3.SystemSettings;
using HCMv3.SystemSettings.Services;
using HCMv3.TimeManagement;
using HCMv3.TimeManagement.Services;
using HCMv3.Workflow;
using NSubstitute;
using Shouldly;
using Xunit;

namespace HCMv3.Tests.TimeManagement;

/// <summary>
/// The legacy <c>HolidayPeriod</c> rules (PerformValidations, OnSaving, OnDeleting) with the day counting, the
/// quota ledger, the forfeit and the probation calculation stubbed: what is under test is which leave,
/// attendance and payroll status rows a holiday date touches and what is done to them.
/// </summary>
// ReSharper disable once InconsistentNaming
public class HolidayPeriodManager_Tests : AppTestBase
{
    private const int TenantId = 1;
    private const int EmployeeId = 7;
    private const int AnnualTypeId = 1;
    private const int UnpaidTypeId = 2;
    private const int SickTypeId = 3;
    private const int CalendarId = 10;
    private const int HolidayId = 20;

    private static readonly DateTime HolidayDate = new(2026, 3, 10);

    private readonly List<HolidayPeriod> _periods = new();
    private readonly List<Holiday> _holidays = new();
    private readonly List<EmployeeAbsence> _leaves = new();
    private readonly List<AbsenceType> _absenceTypes = new();
    private readonly List<EmployeeAbsenceQuota> _quotas = new();
    private readonly List<EmployeeAttendance> _attendances = new();
    private readonly List<AttendanceType> _attendanceTypes = new();
    private readonly List<EmployeePayrollStatus> _statuses = new();
    private readonly List<RetroReasonLog> _retroLogs = new();
    private readonly List<Employee> _employees = new();
    private readonly List<EmployeeOrgAssignment> _orgAssignments = new();

    private readonly ISysSettingsAccessor _settings = Substitute.For<ISysSettingsAccessor>();
    private readonly IEmployeeAbsenceCalculationService _absenceCalculation = Substitute.For<IEmployeeAbsenceCalculationService>();
    private readonly IEmployeeAttendanceCalculationService _attendanceCalculation = Substitute.For<IEmployeeAttendanceCalculationService>();
    private readonly ITimeDataService _timeData = Substitute.For<ITimeDataService>();
    private readonly IAccrualService _accrual = Substitute.For<IAccrualService>();
    private readonly ILeaveQuotaLedger _ledger = Substitute.For<ILeaveQuotaLedger>();
    private readonly IPayrollSensitiveTypes _sensitiveTypes = Substitute.For<IPayrollSensitiveTypes>();
    private readonly IPayrollDataService _payrollData = Substitute.For<IPayrollDataService>();
    private readonly IEmployeePayrollAreaResolver _payrollAreas = Substitute.For<IEmployeePayrollAreaResolver>();
    private readonly IPayrollRetroTrigger _retroTrigger = Substitute.For<IPayrollRetroTrigger>();
    private readonly IProbationEndDateService _probation = Substitute.For<IProbationEndDateService>();

    private readonly ManageTimeSettings _timeSettings = new() { EarliestEvaluationDate = new DateTime(2026, 1, 1), ForfeitRule = ForfeitRule.None };
    private readonly ManagePersonnelSettings _personnelSettings = new() { ProbationDaysCalculation = ProbationDaysCalculation.CalendarDays };

    private readonly Employee _employee;
    private readonly Holiday _holiday;

    public HolidayPeriodManager_Tests()
    {
        var calendar = new HolidayCalendar { Id = CalendarId, TenantId = TenantId, Code = "KW", NameEn = "Kuwait Calendar", NameAr = "Kuwait Calendar" };
        _holiday = new Holiday { Id = HolidayId, TenantId = TenantId, Code = "1", NameEn = "National Day", NameAr = "National Day", HolidayCalendarId = CalendarId, HolidayCalendar = calendar };
        _holidays.Add(_holiday);

        _absenceTypes.Add(new AbsenceType { Id = AnnualTypeId, Code = "1", NameEn = "Annual", HaveQuotaAccrual = true, QuotaType = QuotaType.AnnualLeave });
        _absenceTypes.Add(new AbsenceType { Id = UnpaidTypeId, Code = "2", NameEn = "Unpaid" });
        _absenceTypes.Add(new AbsenceType { Id = SickTypeId, Code = "3", NameEn = "Sick" });

        _employee = new Employee
        {
            Id = EmployeeId,
            TenantId = TenantId,
            Status = EmployeeStatus.Active,
            JoiningDate = new DateTime(2020, 1, 1),
            ProbationEndDate = new DateTime(2020, 4, 1)
        };
        _employees.Add(_employee);

        _settings.GetTimeSettingsAsync().Returns(_timeSettings);
        _settings.GetPersonnelSettingsAsync().Returns(_personnelSettings);

        // Unless a test says otherwise: the day is an ordinary working day for every leave.
        _absenceCalculation.ActualLeaveDaysAsync(default, default, default, default).ReturnsForAnyArgs(0m);
        _timeData.GetWeeklyOffDatesListAsync(default, default, default).ReturnsForAnyArgs(new List<DateTime>());
        _timeData.GetRestDaysListAsync(default, default, default).ReturnsForAnyArgs(new List<DateTime>());
        _timeData.GetWeeklyOffDaysCountAsync(default, default, default).ReturnsForAnyArgs(0d);
        _timeData.GetRestDaysCountAsync(default, default, default).ReturnsForAnyArgs(0d);
        _payrollAreas.GetEmployeePayrollAreaAsync(default, default).ReturnsForAnyArgs(new PayrollArea { Id = 1 });
    }

    #region << Arrange helpers >>

    private static IRepository<T> RepositoryOver<T>(List<T> rows) where T : class, IEntity<int>
    {
        var repository = Substitute.For<IRepository<T>>();
        repository.GetAll().Returns(_ => rows.AsQueryable());

        repository.InsertAsync(Arg.Any<T>()).Returns(call =>
        {
            var entity = call.Arg<T>();
            if (entity.Id == 0)
            {
                entity.Id = rows.Count == 0 ? 1000 : Math.Max(1000, rows.Max(r => r.Id) + 1);
            }

            rows.Add(entity);
            return Task.FromResult(entity);
        });

        repository.UpdateAsync(Arg.Any<T>()).Returns(call => Task.FromResult(call.Arg<T>()));

        repository.DeleteAsync(Arg.Any<T>()).Returns(call =>
        {
            rows.Remove(call.Arg<T>());
            return Task.CompletedTask;
        });

        return repository;
    }

    private HolidayPeriodManager CreateManager()
    {
        return new HolidayPeriodManager(
            RepositoryOver(_periods),
            RepositoryOver(_holidays),
            RepositoryOver(_leaves),
            RepositoryOver(_absenceTypes),
            RepositoryOver(_quotas),
            RepositoryOver(_attendances),
            RepositoryOver(_attendanceTypes),
            RepositoryOver(_statuses),
            RepositoryOver(_retroLogs),
            RepositoryOver(_employees),
            RepositoryOver(_orgAssignments),
            RepositoryOver(new List<EmployeeSubstituteDuty>()),
            RepositoryOver(new List<EmployeeDutyPeriod>()),
            _settings,
            _absenceCalculation,
            _attendanceCalculation,
            _timeData,
            _accrual,
            _ledger,
            _sensitiveTypes,
            _payrollData,
            _payrollAreas,
            _retroTrigger,
            _probation)
        {
            LocalizationManager = LocalIocManager.Resolve<ILocalizationManager>(),
            UnitOfWorkManager = Substitute.For<Abp.Domain.Uow.IUnitOfWorkManager>()
        };
    }

    private static HolidayPeriod NewPeriod(DateTime date, int holidayId = HolidayId)
    {
        return new HolidayPeriod { TenantId = TenantId, HolidayId = holidayId, HolidayDate = date };
    }

    private HolidayPeriod ExistingPeriod(DateTime date, Holiday holiday = null)
    {
        holiday ??= _holiday;
        var period = new HolidayPeriod { Id = 500 + _periods.Count, TenantId = TenantId, HolidayId = holiday.Id, Holiday = holiday, HolidayDate = date };
        _periods.Add(period);
        return period;
    }

    private EmployeeAbsence AddLeave(DateTime start, DateTime end, double days, int typeId = AnnualTypeId, RequestStatus? status = null)
    {
        var leave = new EmployeeAbsence
        {
            Id = 100 + _leaves.Count,
            TenantId = TenantId,
            EmployeeId = EmployeeId,
            AbsenceTypeId = typeId,
            StartDate = start,
            EndDate = end,
            TotalLeaveDays = days,
            Comments = "Family visit",
            WorkflowStatus = status
        };
        _leaves.Add(leave);
        return leave;
    }

    private EmployeeAbsenceQuota AddAnnualQuota(double accrued, double used)
    {
        var quota = new EmployeeAbsenceQuota
        {
            Id = 1,
            TenantId = TenantId,
            EmployeeId = EmployeeId,
            AbsenceTypeId = AnnualTypeId,
            DeductionFrom = new DateTime(2026, 1, 1),
            DeductionTo = new DateTime(2026, 12, 31),
            QuotaAccrued = accrued,
            QuotaUsed = used
        };
        _quotas.Add(quota);
        return quota;
    }

    private EmployeePayrollStatus AddPayrollStatus(DateTime earliestMasterDataChange, Employee employee = null)
    {
        employee ??= _employee;
        var status = new EmployeePayrollStatus
        {
            Id = 1 + _statuses.Count,
            TenantId = TenantId,
            EmployeeId = employee.Id,
            Employee = employee,
            EarliestMasterDataChange = earliestMasterDataChange,
            NextTimeEvaluationFrom = earliestMasterDataChange
        };
        _statuses.Add(status);
        return status;
    }

    private EmployeeAttendance AddAttendance(DateTime start, DateTime end)
    {
        var attendance = new EmployeeAttendance
        {
            Id = 300 + _attendances.Count,
            TenantId = TenantId,
            EmployeeId = EmployeeId,
            AttendanceTypeId = 1,
            StartDate = start,
            EndDate = end
        };
        _attendances.Add(attendance);
        return attendance;
    }

    private void LeaveIsPayrollSensitive()
    {
        _sensitiveTypes.IsPayrollSensitive(TenantId, typeof(EmployeeAbsence)).Returns(true);
        _sensitiveTypes.IsTimeSensitive(TenantId, typeof(EmployeeAbsence)).Returns(true);
    }

    #endregion

    #region << Validation >>

    [Fact]
    public async Task Should_Refuse_A_Date_Already_Used_By_Another_Holiday_Of_The_Same_Calendar()
    {
        var otherHoliday = new Holiday { Id = 21, NameEn = "Liberation Day", HolidayCalendarId = CalendarId, HolidayCalendar = _holiday.HolidayCalendar };
        _holidays.Add(otherHoliday);
        ExistingPeriod(HolidayDate, otherHoliday);

        var exception = await Should.ThrowAsync<UserFriendlyException>(() => CreateManager().CreateAsync(NewPeriod(HolidayDate)));

        exception.Message.ShouldContain("10/03/2026");
        exception.Message.ShouldContain("Liberation Day");
        exception.Message.ShouldContain("Kuwait Calendar");
        _periods.Count.ShouldBe(1);
    }

    [Fact]
    public async Task Should_Allow_The_Same_Date_In_Another_Calendar()
    {
        var otherCalendar = new HolidayCalendar { Id = 11, NameEn = "Other Calendar" };
        var otherHoliday = new Holiday { Id = 21, NameEn = "Liberation Day", HolidayCalendarId = 11, HolidayCalendar = otherCalendar };
        _holidays.Add(otherHoliday);
        ExistingPeriod(HolidayDate, otherHoliday);

        await CreateManager().CreateAsync(NewPeriod(HolidayDate));

        _periods.Count.ShouldBe(2);
    }

    [Fact]
    public async Task Should_Refuse_A_Date_Without_A_Holiday()
    {
        await Should.ThrowAsync<UserFriendlyException>(() => CreateManager().CreateAsync(NewPeriod(HolidayDate, holidayId: 999)));
    }

    #endregion

    #region << Create >>

    [Fact]
    public async Task Should_Take_The_Holiday_Out_Of_A_Quota_Leave_Covering_It()
    {
        var leave = AddLeave(new DateTime(2026, 3, 8), new DateTime(2026, 3, 12), 5);
        var quota = AddAnnualQuota(accrued: 30, used: 5);

        await CreateManager().CreateAsync(NewPeriod(HolidayDate));

        leave.TotalLeaveDays.ShouldBe(4);
        quota.QuotaUsed.ShouldBe(4);
        _retroTrigger.Received(1).MarkStopRetroEffect(leave);
    }

    [Fact]
    public async Task Should_Leave_A_Leave_Alone_When_The_Day_Was_Not_Counted_Anyway()
    {
        var leave = AddLeave(new DateTime(2026, 3, 8), new DateTime(2026, 3, 12), 4);
        var quota = AddAnnualQuota(accrued: 30, used: 4);
        _absenceCalculation.ActualLeaveDaysAsync(EmployeeId, HolidayDate, HolidayDate, AnnualTypeId).Returns(1m);

        await CreateManager().CreateAsync(NewPeriod(HolidayDate));

        leave.TotalLeaveDays.ShouldBe(4);
        quota.QuotaUsed.ShouldBe(4);
    }

    [Fact]
    public async Task Should_Not_Touch_A_Leave_That_Started_Before_The_Earliest_Evaluation_Date()
    {
        _timeSettings.EarliestEvaluationDate = new DateTime(2026, 3, 9);
        var leave = AddLeave(new DateTime(2026, 3, 8), new DateTime(2026, 3, 12), 5);
        AddAnnualQuota(accrued: 30, used: 5);

        await CreateManager().CreateAsync(NewPeriod(HolidayDate));

        leave.TotalLeaveDays.ShouldBe(5);
    }

    [Fact]
    public async Task Should_Not_Touch_A_Leave_Still_Awaiting_Approval()
    {
        var leave = AddLeave(new DateTime(2026, 3, 8), new DateTime(2026, 3, 12), 5, status: RequestStatus.Open);
        AddAnnualQuota(accrued: 30, used: 0);

        await CreateManager().CreateAsync(NewPeriod(HolidayDate));

        leave.TotalLeaveDays.ShouldBe(5);
    }

    [Fact]
    public async Task Should_Take_The_Holiday_Out_Of_A_Leave_Without_Quota_And_Start_Recalculation_The_Day_Before()
    {
        LeaveIsPayrollSensitive();
        var leave = AddLeave(new DateTime(2026, 3, 8), new DateTime(2026, 3, 12), 5, SickTypeId);
        var status = AddPayrollStatus(new DateTime(2026, 6, 1));
        _employee.Status = EmployeeStatus.Inactive; // keeps the "every active employee" step out of this test

        await CreateManager().CreateAsync(NewPeriod(HolidayDate));

        leave.TotalLeaveDays.ShouldBe(4);
        status.EarliestMasterDataChange.ShouldBe(new DateTime(2026, 3, 9));
        status.NextTimeEvaluationFrom.ShouldBe(new DateTime(2026, 3, 9));
        _retroLogs.Single().RetroReason.ShouldContain("Leave Type : Sick");
        _retroLogs.Single().EntityObjectName.ShouldBe(typeof(EmployeeAbsence).FullName);
    }

    [Fact]
    public async Task Should_Work_The_Forfeit_Out_Again_When_The_Forfeit_Rule_Is_Monthly()
    {
        _timeSettings.ForfeitRule = ForfeitRule.Monthly;
        var leave = AddLeave(new DateTime(2026, 3, 8), new DateTime(2026, 3, 12), 5);
        AddAnnualQuota(accrued: 30, used: 5);

        await CreateManager().CreateAsync(NewPeriod(HolidayDate));

        await _accrual.Received(1).CalculateForfeitForLeaveAsync(EmployeeId, null, leave.StartDate, leave.EndDate, null);
    }

    [Fact]
    public async Task Should_Start_Every_Active_Employees_Recalculation_No_Later_Than_The_Holiday()
    {
        var later = AddPayrollStatus(new DateTime(2026, 6, 1));
        var inactive = new Employee { Id = 8, Status = EmployeeStatus.Inactive };
        var inactiveStatus = AddPayrollStatus(new DateTime(2026, 6, 1), inactive);
        var earlier = AddPayrollStatus(new DateTime(2026, 1, 15), new Employee { Id = 9, Status = EmployeeStatus.Active });
        var unset = AddPayrollStatus(default, new Employee { Id = 10, Status = EmployeeStatus.Active });

        await CreateManager().CreateAsync(NewPeriod(HolidayDate));

        later.EarliestMasterDataChange.ShouldBe(HolidayDate);
        later.NextTimeEvaluationFrom.ShouldBe(HolidayDate);
        unset.EarliestMasterDataChange.ShouldBe(HolidayDate);
        earlier.EarliestMasterDataChange.ShouldBe(new DateTime(2026, 1, 15));
        inactiveStatus.EarliestMasterDataChange.ShouldBe(new DateTime(2026, 6, 1));
        _retroLogs.Count.ShouldBe(2);
        _retroLogs.ShouldAllBe(l => l.EntityObjectName == typeof(HolidayPeriod).FullName && l.EntityObjectId == _periods.Single().Id);
    }

    [Fact]
    public async Task Should_Ask_Each_Payroll_Area_Once_Whether_Retro_Calculation_Is_Allowed()
    {
        AddPayrollStatus(new DateTime(2026, 6, 1));
        AddPayrollStatus(new DateTime(2026, 6, 1), new Employee { Id = 9, Status = EmployeeStatus.Active });

        await CreateManager().CreateAsync(NewPeriod(HolidayDate));

        await _payrollData.Received(1).ValidateRetroCalculationAsync(Arg.Any<PayrollArea>(), HolidayDate, typeof(HolidayPeriod));
    }

    [Fact]
    public async Task Should_Work_Out_Probation_Again_In_Working_Days_Mode()
    {
        _personnelSettings.ProbationDaysCalculation = ProbationDaysCalculation.WorkingDays;
        _employee.JoiningDate = new DateTime(2026, 2, 1);
        _employee.ProbationEndDate = new DateTime(2026, 5, 1);
        _probation.CalculateAsync(EmployeeId).Returns(new DateTime(2026, 5, 2));

        await CreateManager().CreateAsync(NewPeriod(HolidayDate));

        _employee.ProbationEndDate.ShouldBe(new DateTime(2026, 5, 2));
    }

    [Fact]
    public async Task Should_Leave_Probation_Alone_In_Calendar_Days_Mode()
    {
        _employee.JoiningDate = new DateTime(2026, 2, 1);
        _employee.ProbationEndDate = new DateTime(2026, 5, 1);

        await CreateManager().CreateAsync(NewPeriod(HolidayDate));

        await _probation.DidNotReceiveWithAnyArgs().CalculateAsync(default);
        _employee.ProbationEndDate.ShouldBe(new DateTime(2026, 5, 1));
    }

    #endregion

    #region << Update >>

    [Fact]
    public async Task Should_Rework_Nothing_When_The_Date_Is_Not_Changed()
    {
        var period = ExistingPeriod(HolidayDate);
        var leave = AddLeave(new DateTime(2026, 3, 8), new DateTime(2026, 3, 12), 4);
        var quota = AddAnnualQuota(accrued: 30, used: 4);
        var status = AddPayrollStatus(new DateTime(2026, 6, 1));

        await CreateManager().UpdateAsync(period, HolidayId, HolidayDate);

        leave.TotalLeaveDays.ShouldBe(4);
        quota.QuotaUsed.ShouldBe(4);
        status.EarliestMasterDataChange.ShouldBe(new DateTime(2026, 6, 1));
    }

    [Fact]
    public async Task Should_Move_The_Day_From_One_Leave_To_Another_When_The_Holiday_Moves()
    {
        var period = ExistingPeriod(HolidayDate);
        var leaveOverOldDate = AddLeave(new DateTime(2026, 3, 8), new DateTime(2026, 3, 12), 4);
        var leaveOverNewDate = AddLeave(new DateTime(2026, 4, 5), new DateTime(2026, 4, 9), 5);
        var quota = AddAnnualQuota(accrued: 30, used: 9);

        await CreateManager().UpdateAsync(period, HolidayId, new DateTime(2026, 4, 7));

        leaveOverOldDate.TotalLeaveDays.ShouldBe(5);
        leaveOverNewDate.TotalLeaveDays.ShouldBe(4);
        quota.QuotaUsed.ShouldBe(9);
        period.HolidayDate.ShouldBe(new DateTime(2026, 4, 7));
    }

    [Fact]
    public async Task Should_Not_Change_The_Days_Of_A_Leave_Without_Quota_When_A_Holiday_Moves_Onto_It()
    {
        var period = ExistingPeriod(HolidayDate);
        var leave = AddLeave(new DateTime(2026, 4, 5), new DateTime(2026, 4, 9), 5, SickTypeId);

        await CreateManager().UpdateAsync(period, HolidayId, new DateTime(2026, 4, 7));

        leave.TotalLeaveDays.ShouldBe(5);
    }

    [Fact]
    public async Task Should_Use_The_Earlier_Of_The_Two_Dates_For_Recalculation_When_The_Holiday_Moves()
    {
        var period = ExistingPeriod(HolidayDate);
        var status = AddPayrollStatus(new DateTime(2026, 6, 1));

        await CreateManager().UpdateAsync(period, HolidayId, new DateTime(2026, 4, 7));

        status.EarliestMasterDataChange.ShouldBe(HolidayDate);
    }

    [Fact]
    public async Task Should_Cut_Attendance_At_The_Day_The_Holiday_Moved_Away_From()
    {
        var period = ExistingPeriod(HolidayDate);
        var attendance = AddAttendance(new DateTime(2026, 3, 9), new DateTime(2026, 3, 10));

        await CreateManager().UpdateAsync(period, HolidayId, new DateTime(2026, 4, 7));

        attendance.StartDate.ShouldBe(new DateTime(2026, 3, 9));
        attendance.EndDate.ShouldBe(new DateTime(2026, 3, 9));
    }

    #endregion

    #region << Delete >>

    [Fact]
    public async Task Should_Put_The_Day_Back_Into_A_Quota_Leave_While_Balance_Remains()
    {
        var period = ExistingPeriod(HolidayDate);
        var leave = AddLeave(new DateTime(2026, 3, 8), new DateTime(2026, 3, 12), 4);
        var quota = AddAnnualQuota(accrued: 30, used: 4);

        await CreateManager().DeleteAsync(period);

        leave.TotalLeaveDays.ShouldBe(5);
        quota.QuotaUsed.ShouldBe(5);
        _periods.ShouldBeEmpty();
    }

    [Fact]
    public async Task Should_Not_Put_The_Day_Back_When_It_Is_A_Week_Off_The_Leave_Type_Excludes()
    {
        var period = ExistingPeriod(HolidayDate);
        var leave = AddLeave(new DateTime(2026, 3, 8), new DateTime(2026, 3, 12), 4);
        var quota = AddAnnualQuota(accrued: 30, used: 4);
        _timeData.GetWeeklyOffDatesListAsync(default, default, default).ReturnsForAnyArgs(new List<DateTime> { HolidayDate });

        await CreateManager().DeleteAsync(period);

        leave.TotalLeaveDays.ShouldBe(4);
        quota.QuotaUsed.ShouldBe(4);
    }

    [Fact]
    public async Task Should_Split_The_Leave_Around_The_Day_As_Unpaid_When_No_Balance_Is_Left()
    {
        var period = ExistingPeriod(HolidayDate);
        var leave = AddLeave(new DateTime(2026, 3, 8), new DateTime(2026, 3, 12), 4);
        AddAnnualQuota(accrued: 4, used: 4);

        await CreateManager().DeleteAsync(period);

        _leaves.ShouldNotContain(leave);
        _leaves.Count.ShouldBe(3);

        var before = _leaves[0];
        before.AbsenceTypeId.ShouldBe(AnnualTypeId);
        before.StartDate.ShouldBe(new DateTime(2026, 3, 8));
        before.EndDate.ShouldBe(new DateTime(2026, 3, 9));
        before.TotalLeaveDays.ShouldBe(2);
        before.Comments.ShouldBe("Family visit");

        var unpaidDay = _leaves[1];
        unpaidDay.AbsenceTypeId.ShouldBe(UnpaidTypeId);
        unpaidDay.StartDate.ShouldBe(HolidayDate);
        unpaidDay.EndDate.ShouldBe(HolidayDate);
        unpaidDay.TotalLeaveDays.ShouldBe(1);

        var after = _leaves[2];
        after.AbsenceTypeId.ShouldBe(AnnualTypeId);
        after.StartDate.ShouldBe(new DateTime(2026, 3, 11));
        after.EndDate.ShouldBe(new DateTime(2026, 3, 12));
        after.TotalLeaveDays.ShouldBe(2);

        await _ledger.Received(1).ReleaseAsync(EmployeeId, AnnualTypeId, 4, new DateTime(2026, 3, 8));
        await _ledger.Received(1).ConsumeAsync(EmployeeId, AnnualTypeId, 2, new DateTime(2026, 3, 8));
        await _ledger.Received(1).ConsumeAsync(EmployeeId, AnnualTypeId, 2, new DateTime(2026, 3, 11));
        await _probation.Received(1).RecalculateAfterLeaveChangeAsync(EmployeeId, UnpaidTypeId);
    }

    [Fact]
    public async Task Should_Not_Count_Week_Offs_In_The_Split_Parts()
    {
        var period = ExistingPeriod(HolidayDate);
        AddLeave(new DateTime(2026, 3, 8), new DateTime(2026, 3, 12), 3);
        AddAnnualQuota(accrued: 3, used: 3);
        _timeData.GetWeeklyOffDaysCountAsync(Arg.Any<Employee>(), new DateTime(2026, 3, 11), new DateTime(2026, 3, 12), Arg.Any<List<EmployeeSubstituteDuty>>(), Arg.Any<List<EmployeeDutyPeriod>>())
            .Returns(1d);

        await CreateManager().DeleteAsync(period);

        _leaves[2].TotalLeaveDays.ShouldBe(1);
    }

    [Fact]
    public async Task Should_Refuse_To_Split_When_The_Unpaid_Leave_Type_Is_Not_Set_Up()
    {
        _absenceTypes.RemoveAll(t => t.Code == "2");
        var period = ExistingPeriod(HolidayDate);
        var leave = AddLeave(new DateTime(2026, 3, 8), new DateTime(2026, 3, 12), 4);
        AddAnnualQuota(accrued: 4, used: 4);

        await Should.ThrowAsync<UserFriendlyException>(() => CreateManager().DeleteAsync(period));

        _leaves.ShouldContain(leave);
    }

    [Fact]
    public async Task Should_Only_Move_The_Recalculation_Date_For_A_Leave_Without_Quota()
    {
        LeaveIsPayrollSensitive();
        var period = ExistingPeriod(HolidayDate);
        var leave = AddLeave(new DateTime(2026, 3, 8), new DateTime(2026, 3, 12), 4, SickTypeId);
        var status = AddPayrollStatus(new DateTime(2026, 6, 1));

        await CreateManager().DeleteAsync(period);

        leave.TotalLeaveDays.ShouldBe(4);
        status.EarliestMasterDataChange.ShouldBe(new DateTime(2026, 3, 9));
    }

    [Fact]
    public async Task Should_Not_Move_Other_Employees_Recalculation_Date_On_Delete()
    {
        var period = ExistingPeriod(HolidayDate);
        var status = AddPayrollStatus(new DateTime(2026, 6, 1));

        await CreateManager().DeleteAsync(period);

        status.EarliestMasterDataChange.ShouldBe(new DateTime(2026, 6, 1));
    }

    [Fact]
    public async Task Should_Remove_A_One_Day_Attendance_On_The_Day()
    {
        var period = ExistingPeriod(HolidayDate);
        var attendance = AddAttendance(HolidayDate, HolidayDate);

        await CreateManager().DeleteAsync(period);

        _attendances.ShouldNotContain(attendance);
        await _attendanceCalculation.Received(1).ReleaseAttendanceQuotaAsync(Arg.Any<AttendanceQuotaSnapshot>());
    }

    [Fact]
    public async Task Should_Shorten_An_Attendance_That_Starts_On_The_Day()
    {
        var period = ExistingPeriod(HolidayDate);
        var attendance = AddAttendance(HolidayDate, new DateTime(2026, 3, 12));

        await CreateManager().DeleteAsync(period);

        attendance.StartDate.ShouldBe(new DateTime(2026, 3, 11));
        attendance.EndDate.ShouldBe(new DateTime(2026, 3, 12));
    }

    [Fact]
    public async Task Should_Split_An_Attendance_That_Runs_Through_The_Day()
    {
        var period = ExistingPeriod(HolidayDate);
        var attendance = AddAttendance(new DateTime(2026, 3, 8), new DateTime(2026, 3, 12));

        await CreateManager().DeleteAsync(period);

        attendance.EndDate.ShouldBe(new DateTime(2026, 3, 9));
        _attendances.Count.ShouldBe(2);
        _attendances[1].StartDate.ShouldBe(new DateTime(2026, 3, 11));
        _attendances[1].EndDate.ShouldBe(new DateTime(2026, 3, 12));
        _attendances[1].EmployeeId.ShouldBe(EmployeeId);
    }

    [Fact]
    public async Task Should_Start_Recalculation_On_The_Holiday_For_An_Employee_With_Attendance_On_It()
    {
        _sensitiveTypes.IsPayrollSensitive(TenantId, typeof(EmployeeAttendance)).Returns(true);
        var period = ExistingPeriod(HolidayDate);
        AddAttendance(HolidayDate, HolidayDate);
        var status = AddPayrollStatus(new DateTime(2026, 6, 1));

        await CreateManager().DeleteAsync(period);

        status.EarliestMasterDataChange.ShouldBe(HolidayDate);
        _retroLogs.Single().EntityObjectName.ShouldBe(typeof(EmployeeAttendance).FullName);
    }

    #endregion
}
