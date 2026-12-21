using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Abp.Domain.Repositories;
using Abp.Timing;
using Abp.UI;
using HCMv3.PayrollManagement;
using HCMv3.PayrollManagement.PayrollLock;
using HCMv3.PayrollManagement.Services;
using HCMv3.PersonnelAdministration;
using HCMv3.PersonnelAdministration.Services;
using HCMv3.SystemSecurity;
using HCMv3.SystemSettings;
using HCMv3.SystemSettings.Services;
using HCMv3.Workflow;

namespace HCMv3.TimeManagement.Services;

/// <inheritdoc cref="IHolidayPeriodManager"/>
/// <remarks>
/// Ported from legacy <c>HCM10.Module.BusinessObjects.TimeManagement.HolidayPeriod</c> (lines 52-1097). The
/// legacy line each rule comes from is given on the method that carries it.
///
/// <para><b>Order.</b> Legacy ran inside <c>OnSaving</c>/<c>OnDeleting</c>, i.e. BEFORE the holiday row was
/// written, and its "is this day already excluded from the leave" test relies on that. The same order is kept:
/// leave and attendance are reworked first, then the row is written. Only the probation step runs after the
/// row is written, because HCMv3's probation service reads the holidays back from the database, where legacy
/// handed it an in-memory list with the change already applied.</para>
///
/// <para><b>Kept exactly as legacy has it, including where it is uneven:</b></para>
/// <list type="bullet">
/// <item><description>Every leave covering the date is reworked, whichever holiday calendar the employee is
/// on; legacy does not filter by calendar here.</description></item>
/// <item><description>A leave type WITHOUT quota accrual loses a day when a holiday is ADDED on it, but gets
/// nothing back when the holiday is moved or removed, and loses nothing when a holiday is moved ONTO it; only
/// the payroll recalculation date moves in those cases.</description></item>
/// <item><description>Removing a holiday does not move the recalculation date of every active employee; adding
/// or moving one does.</description></item>
/// <item><description>Only leave and attendance starting on or after <c>EarliestEvaluationDate</c> is touched.</description></item>
/// </list>
///
/// <para><b>Deliberately different from legacy</b> (each one is a defect in the legacy code that loses or
/// corrupts data, not a rule):</para>
/// <list type="bullet">
/// <item><description>Removing a holiday from the middle of a leave with no balance left: legacy overwrote the
/// leave's end date with "holiday - 1" before testing whether anything came after the holiday (line 812 against
/// 882), so the part of the leave after the holiday was silently dropped. It is recreated here, as legacy's own
/// move-a-holiday path (lines 432-461) does.</description></item>
/// <item><description>Moving a holiday off a day with attendance: legacy found the attendance by the OLD date
/// but cut it at the NEW date (lines 528-571), which trims the wrong days whenever the two differ. It is cut at
/// the old date here -- the day that stopped being a holiday -- as legacy's delete path (1011-1044) does.</description></item>
/// <item><description>Saving a holiday date without changing the date does nothing. XPO never called
/// <c>OnSaving</c> for an unchanged object; an explicit update call here must not rework leave twice.</description></item>
/// <item><description>A leave with no payroll status row is skipped where legacy's move path would have thrown
/// a null reference (lines 329-331, 480-481).</description></item>
/// </list>
///
/// <para><b><c>IsHolidayChanged</c> / <c>IsSystemGenerated</c>.</b> Both are non-persistent flags in legacy
/// that tell <c>EmployeeAbsence.OnSaving</c> not to recalculate the days and quota it was just given. HCMv3
/// has no such hook on the entity -- that calculation lives in the application service -- so writing the row
/// through the repository already has that effect and no flag is needed. <c>IsSystemGenerated</c> additionally
/// skipped legacy's own "record changed, move the recalculation date" step; that is
/// <see cref="IPayrollRetroTrigger.MarkStopRetroEffect"/> here.</para>
/// </remarks>
public class HolidayPeriodManager : HCMv3DomainServiceBase, IHolidayPeriodManager
{
    /// <summary>Legacy <c>new XPQuery&lt;AbsenceType&gt;(Session).Where(r =&gt; r.Code == "2")</c>: the unpaid leave type.</summary>
    public const string UnpaidAbsenceTypeCode = "2";

    /// <summary>Legacy <c>AbsenceType.Code == "1"</c>: the annual leave type every annual-leave quota hangs on.</summary>
    public const string AnnualAbsenceTypeCode = "1";

    private readonly IRepository<HolidayPeriod> _periods;
    private readonly IRepository<Holiday> _holidays;
    private readonly IRepository<EmployeeAbsence> _absences;
    private readonly IRepository<AbsenceType> _absenceTypes;
    private readonly IRepository<EmployeeAbsenceQuota> _quotas;
    private readonly IRepository<EmployeeAttendance> _attendances;
    private readonly IRepository<AttendanceType> _attendanceTypes;
    private readonly IRepository<EmployeePayrollStatus> _payrollStatuses;
    private readonly IRepository<RetroReasonLog> _retroReasonLogs;
    private readonly IRepository<Employee> _employees;
    private readonly IRepository<EmployeeOrgAssignment> _orgAssignments;
    private readonly IRepository<EmployeeSubstituteDuty> _substituteDuties;
    private readonly IRepository<EmployeeDutyPeriod> _employeeDutyPeriods;
    private readonly ISysSettingsAccessor _settings;
    private readonly IEmployeeAbsenceCalculationService _absenceCalculation;
    private readonly IEmployeeAttendanceCalculationService _attendanceCalculation;
    private readonly ITimeDataService _timeData;
    private readonly IAccrualService _accrual;
    private readonly ILeaveQuotaLedger _quotaLedger;
    private readonly IPayrollSensitiveTypes _sensitiveTypes;
    private readonly IPayrollDataService _payrollData;
    private readonly IEmployeePayrollAreaResolver _payrollAreas;
    private readonly IPayrollRetroTrigger _retroTrigger;
    private readonly IProbationEndDateService _probation;

    public HolidayPeriodManager(
        IRepository<HolidayPeriod> periods,
        IRepository<Holiday> holidays,
        IRepository<EmployeeAbsence> absences,
        IRepository<AbsenceType> absenceTypes,
        IRepository<EmployeeAbsenceQuota> quotas,
        IRepository<EmployeeAttendance> attendances,
        IRepository<AttendanceType> attendanceTypes,
        IRepository<EmployeePayrollStatus> payrollStatuses,
        IRepository<RetroReasonLog> retroReasonLogs,
        IRepository<Employee> employees,
        IRepository<EmployeeOrgAssignment> orgAssignments,
        IRepository<EmployeeSubstituteDuty> substituteDuties,
        IRepository<EmployeeDutyPeriod> employeeDutyPeriods,
        ISysSettingsAccessor settings,
        IEmployeeAbsenceCalculationService absenceCalculation,
        IEmployeeAttendanceCalculationService attendanceCalculation,
        ITimeDataService timeData,
        IAccrualService accrual,
        ILeaveQuotaLedger quotaLedger,
        IPayrollSensitiveTypes sensitiveTypes,
        IPayrollDataService payrollData,
        IEmployeePayrollAreaResolver payrollAreas,
        IPayrollRetroTrigger retroTrigger,
        IProbationEndDateService probation)
    {
        _periods = periods;
        _holidays = holidays;
        _absences = absences;
        _absenceTypes = absenceTypes;
        _quotas = quotas;
        _attendances = attendances;
        _attendanceTypes = attendanceTypes;
        _payrollStatuses = payrollStatuses;
        _retroReasonLogs = retroReasonLogs;
        _employees = employees;
        _orgAssignments = orgAssignments;
        _substituteDuties = substituteDuties;
        _employeeDutyPeriods = employeeDutyPeriods;
        _settings = settings;
        _absenceCalculation = absenceCalculation;
        _attendanceCalculation = attendanceCalculation;
        _timeData = timeData;
        _accrual = accrual;
        _quotaLedger = quotaLedger;
        _sensitiveTypes = sensitiveTypes;
        _payrollData = payrollData;
        _payrollAreas = payrollAreas;
        _retroTrigger = retroTrigger;
        _probation = probation;
    }

    #region << Create / Update / Delete >>

    public async Task CreateAsync(HolidayPeriod period)
    {
        period.HolidayDate = period.HolidayDate.Date;

        var run = await StartAsync(period, period.HolidayId, "created");
        EnsureDateIsFree(period.Id, run, period.HolidayDate);

        // Legacy 123-198, before the row exists: the "already excluded" test must not see this holiday yet.
        await TakeHolidayOutOfLeavesAsync(run, period.HolidayDate, isNewHoliday: true);

        await _periods.InsertAsync(period);
        await SaveChangesAsync();
        run.PeriodId = period.Id;

        // Legacy 578-606.
        await LowerRetroDateForActiveEmployeesAsync(run, period.HolidayDate);

        // Legacy 658-692.
        await RecalculateProbationAsync(period.HolidayDate);
    }

    public async Task UpdateAsync(HolidayPeriod period, int holidayId, DateTime holidayDate)
    {
        var oldDate = period.HolidayDate.Date;
        var newDate = holidayDate.Date;

        var run = await StartAsync(period, holidayId, "modified");
        EnsureDateIsFree(period.Id, run, newDate);

        if (newDate != oldDate)
        {
            // Legacy 201-267: the day the holiday moves TO comes out of the leaves covering it.
            await TakeHolidayOutOfLeavesAsync(run, newDate, isNewHoliday: false);

            // Legacy 269-507: the day it moves FROM goes back into the leaves covering it.
            await PutDayBackIntoLeavesAsync(run, oldDate, "Old HolidayDate");

            // Legacy 511-576.
            await CutAttendanceAsync(run, oldDate, lowerRetroDate: false);
        }

        period.HolidayId = holidayId;
        period.HolidayDate = newDate;
        await _periods.UpdateAsync(period);
        await SaveChangesAsync();

        if (newDate != oldDate)
        {
            // Legacy 523-524: the earlier of the two dates.
            await LowerRetroDateForActiveEmployeesAsync(run, newDate < oldDate ? newDate : oldDate);

            // Legacy 611-692: first the employees on probation over the old date, then over the new one.
            await RecalculateProbationAsync(oldDate, newDate);
        }
    }

    public async Task DeleteAsync(HolidayPeriod period)
    {
        var date = period.HolidayDate.Date;
        var run = await StartAsync(period, period.HolidayId, "deleted");

        // Legacy 720-963.
        await PutDayBackIntoLeavesAsync(run, date, "Holiday Date");

        // Legacy 965-1046.
        await CutAttendanceAsync(run, date, lowerRetroDate: true);

        await _periods.DeleteAsync(period);
        await SaveChangesAsync();

        // Legacy 1048-1090.
        await RecalculateProbationAsync(date);
    }

    #endregion

    #region << Validation >>

    /// <summary>
    /// Legacy <c>PerformValidations</c> (52-81): no other holiday date on the same day anywhere in the same
    /// holiday CALENDAR. The same day may be a holiday in another calendar.
    /// </summary>
    private void EnsureDateIsFree(int periodId, Run run, DateTime date)
    {
        var nextDay = date.AddDays(1);

        var existing = _periods.GetAll()
            .Where(p => p.Id != periodId
                        && p.Holiday.HolidayCalendarId == run.HolidayCalendarId
                        && p.HolidayDate >= date
                        && p.HolidayDate < nextDay)
            .Select(p => new { p.HolidayDate, HolidayName = p.Holiday.NameEn })
            .FirstOrDefault();

        if (existing != null)
        {
            throw new UserFriendlyException(L(
                "HolidayPeriodAlreadyExistsInCalendar",
                Day(existing.HolidayDate),
                existing.HolidayName,
                run.HolidayCalendarName));
        }
    }

    #endregion

    #region << Leave: a holiday arrives on a day >>

    /// <summary>
    /// Legacy 123-198 (new holiday date) and 201-267 (a holiday date moved onto this day). A leave covering the
    /// day stops counting it -- unless the day was not being counted anyway (a week-off, rest day or existing
    /// holiday the leave type excludes), which is what <c>ActualLeaveDays(day, day) == 0</c> tests.
    /// </summary>
    private async Task TakeHolidayOutOfLeavesAsync(Run run, DateTime date, bool isNewHoliday)
    {
        foreach (var leave in LeavesCovering(run, date))
        {
            var type = run.AbsenceType(leave.AbsenceTypeId);
            if (type == null)
            {
                continue;
            }

            if (type.HaveQuotaAccrual)
            {
                var quota = FindQuota(run, leave, type);
                if (quota == null || !await IsCountedAsLeaveDayAsync(leave, date))
                {
                    continue;
                }

                quota.QuotaUsed -= 1;
                await _quotas.UpdateAsync(quota);

                leave.TotalLeaveDays -= 1;
                if (isNewHoliday)
                {
                    // Legacy sets IsSystemGenerated only on this branch (line 143, not 218-220).
                    _retroTrigger.MarkStopRetroEffect(leave);
                }

                await _absences.UpdateAsync(leave);

                await RecalculateForfeitAsync(run, leave.EmployeeId, leave.StartDate, leave.EndDate);
            }
            else
            {
                if (!await IsCountedAsLeaveDayAsync(leave, date))
                {
                    continue;
                }

                if (isNewHoliday)
                {
                    // Legacy 157-160. The move branch (231-266) leaves the day count alone.
                    leave.TotalLeaveDays -= 1;
                    _retroTrigger.MarkStopRetroEffect(leave);
                    await _absences.UpdateAsync(leave);
                }

                await LowerRetroDateForLeaveAsync(run, leave, type, date, date.AddDays(-1), "Holiday Date", date);
            }
        }
    }

    /// <summary>Legacy <c>(double)EmployeeAbsence.ActualLeaveDays(emp, day, day, type) == 0</c>.</summary>
    private async Task<bool> IsCountedAsLeaveDayAsync(EmployeeAbsence leave, DateTime date)
    {
        var excluded = await _absenceCalculation.ActualLeaveDaysAsync(leave.EmployeeId, date, date, leave.AbsenceTypeId);
        return excluded == 0;
    }

    #endregion

    #region << Leave: a holiday leaves a day >>

    /// <summary>
    /// Legacy 277-507 (holiday date moved away) and 720-963 (holiday date deleted). The day is a leave day again
    /// for every leave covering it, provided the leave type counts that weekday at all.
    ///
    /// <para>With quota left, the leave simply takes one more day. With none left, the day cannot be paid leave:
    /// the leave is split around it and the day itself becomes unpaid leave.</para>
    /// </summary>
    private async Task PutDayBackIntoLeavesAsync(Run run, DateTime date, string dateLabel)
    {
        foreach (var leave in LeavesCovering(run, date))
        {
            var type = run.AbsenceType(leave.AbsenceTypeId);
            if (type == null)
            {
                continue;
            }

            // Legacy "Get Duty Info" (286-291, 728-733).
            var substituteDuties = _substituteDuties.GetAll()
                .Where(s => s.EmployeeId == leave.EmployeeId && s.SubstituteDate >= leave.StartDate && s.SubstituteDate <= leave.EndDate)
                .ToList();
            var dutyPeriods = _employeeDutyPeriods.GetAll()
                .Where(d => d.EmployeeId == leave.EmployeeId && !(d.StartDate > leave.EndDate || d.EndDate < leave.StartDate))
                .ToList();

            var employee = _employees.GetAll().FirstOrDefault(e => e.Id == leave.EmployeeId);
            if (employee == null)
            {
                continue;
            }

            EmployeeAbsenceQuota quota = null;
            if (type.HaveQuotaAccrual)
            {
                quota = FindQuota(run, leave, type);
                if (quota == null)
                {
                    continue;
                }
            }

            // Legacy 301-303: IncludeWeekend || no week-off on the day, and IncludeRestDay || no rest day on it.
            var countsWeekday =
                (type.IncludeWeekend
                 || (await _timeData.GetWeeklyOffDatesListAsync(employee, date, date, substituteDuties, dutyPeriods)).Count == 0)
                && (type.IncludeRestDay
                    || (await _timeData.GetRestDaysListAsync(employee, date, date, substituteDuties, dutyPeriods)).Count == 0);

            if (!countsWeekday)
            {
                continue;
            }

            if (!type.HaveQuotaAccrual)
            {
                // Legacy 469-506 / 920-961: only the recalculation date moves.
                await LowerRetroDateForLeaveAsync(run, leave, type, date.AddDays(-1), date.AddDays(-1), dateLabel, date);
                continue;
            }

            if (QuotaBalance(quota) > 0)
            {
                // Legacy 305-314 / 748-757.
                quota.QuotaUsed += 1;
                await _quotas.UpdateAsync(quota);

                leave.TotalLeaveDays += 1;
                await _absences.UpdateAsync(leave);

                await RecalculateForfeitAsync(run, leave.EmployeeId, leave.StartDate, leave.EndDate);
                continue;
            }

            // Legacy 320-463 / 763-913: nothing left to pay the day from.
            var validateOn = run.Action == "deleted" ? date.AddDays(-1) : date;
            await LowerRetroDateForLeaveAsync(run, leave, type, validateOn, date.AddDays(-1), dateLabel, date);
            await SplitLeaveAroundAsync(run, leave, type, employee, date, substituteDuties, dutyPeriods);
        }
    }

    /// <summary>
    /// Legacy 356-461: the leave is deleted and written again as up to three leaves -- the days before
    /// <paramref name="date"/> under the original type, the day itself as unpaid leave (type code "2"), and the
    /// days after it under the original type.
    ///
    /// <para>Legacy relied on <c>EmployeeAbsence.OnDeleting</c>/<c>OnSaving</c> to give the old leave's days
    /// back to the quota and charge the new ones; here that is <see cref="ILeaveQuotaLedger"/>, the one place
    /// HCMv3 moves <c>QuotaUsed</c> for a leave being created or removed.</para>
    /// </summary>
    private async Task SplitLeaveAroundAsync(
        Run run,
        EmployeeAbsence leave,
        AbsenceType type,
        Employee employee,
        DateTime date,
        List<EmployeeSubstituteDuty> substituteDuties,
        List<EmployeeDutyPeriod> dutyPeriods)
    {
        var unpaidType = run.AbsenceTypeByCode(UnpaidAbsenceTypeCode);
        if (unpaidType == null)
        {
            throw new UserFriendlyException(L("HolidayPeriodUnpaidLeaveTypeMissing", UnpaidAbsenceTypeCode));
        }

        var startDate = leave.StartDate;
        var endDate = leave.EndDate;

        await _quotaLedger.ReleaseAsync(leave.EmployeeId, leave.AbsenceTypeId, leave.TotalLeaveDays, leave.StartDate);
        await _absences.DeleteAsync(leave);

        var parts = new List<EmployeeAbsence>();

        if (date.Subtract(startDate).Days > 0)
        {
            parts.Add(CopyOf(leave, type.Id, startDate, date.AddDays(-1)));
        }

        parts.Add(CopyOf(leave, unpaidType.Id, date, date));

        if (endDate.Subtract(date).Days > 0)
        {
            parts.Add(CopyOf(leave, type.Id, date.AddDays(1), endDate));
        }

        foreach (var part in parts)
        {
            var partType = part.AbsenceTypeId == unpaidType.Id ? unpaidType : type;

            // Legacy 393-400: calendar days less the rest days and week-offs the type does not count.
            var totalDays = part.EndDate.Subtract(part.StartDate).TotalDays + 1;
            if (!partType.IncludeRestDay)
            {
                totalDays -= await _timeData.GetRestDaysCountAsync(employee, part.StartDate, part.EndDate, substituteDuties, dutyPeriods);
            }

            if (!partType.IncludeWeekend)
            {
                totalDays -= await _timeData.GetWeeklyOffDaysCountAsync(employee, part.StartDate, part.EndDate, substituteDuties, dutyPeriods);
            }

            part.TotalLeaveDays = totalDays;
            await _absences.InsertAsync(part);
            await _quotaLedger.ConsumeAsync(part.EmployeeId, part.AbsenceTypeId, part.TotalLeaveDays, part.StartDate);
        }

        // An unpaid day inside probation pushes its end out, as it does when HR enters one by hand.
        await _probation.RecalculateAfterLeaveChangeAsync(leave.EmployeeId, unpaidType.Id);

        await RecalculateForfeitAsync(run, leave.EmployeeId, startDate, endDate);
    }

    /// <summary>The fields legacy carries from the original leave onto each part (356-391).</summary>
    private static EmployeeAbsence CopyOf(EmployeeAbsence leave, int absenceTypeId, DateTime startDate, DateTime endDate)
    {
        return new EmployeeAbsence
        {
            TenantId = leave.TenantId,
            EmployeeId = leave.EmployeeId,
            AbsenceTypeId = absenceTypeId,
            StartDate = startDate,
            EndDate = endDate,
            StartTime = leave.StartTime,
            EndTime = leave.EndTime,
            ReturnDate = leave.ReturnDate,
            PaymentDate = leave.PaymentDate,
            LeavePaymentType = leave.LeavePaymentType,
            IsTravelling = leave.IsTravelling,
            Comments = leave.Comments,
            AdvanceLeavePaid = leave.AdvanceLeavePaid,
            AbsenceHours = leave.AbsenceHours,
            CalendarDays = endDate.Subtract(startDate).TotalDays + 1,
            InitialEndDate = endDate,
        };
    }

    #endregion

    #region << Attendance >>

    /// <summary>
    /// Legacy 528-573 (holiday date moved away) and 969-1045 (deleted): attendance recorded over the day that
    /// stopped being a holiday loses that day -- a one-day entry is removed, an entry starting or ending on the
    /// day is shortened, and an entry running through it is split in two.
    /// </summary>
    private async Task CutAttendanceAsync(Run run, DateTime date, bool lowerRetroDate)
    {
        var rows = _attendances.GetAll()
            .Where(a => a.StartDate <= date && a.EndDate >= date && a.StartDate >= run.EarliestEvaluationDate)
            .ToList()
            .Where(a => IsEffective(a.WorkflowStatus))
            .ToList();

        var attendanceIsPayrollSensitive = _sensitiveTypes.IsPayrollSensitive(run.TenantId, typeof(EmployeeAttendance));
        var attendanceIsTimeSensitive = _sensitiveTypes.IsTimeSensitive(run.TenantId, typeof(EmployeeAttendance));

        foreach (var attendance in rows)
        {
            if (lowerRetroDate && attendanceIsPayrollSensitive)
            {
                // Legacy 977-1009: to the holiday date itself here, not the day before.
                await ValidateRetroAsync(run, attendance.EmployeeId, date, typeof(EmployeeAttendance));

                var status = _payrollStatuses.GetAll().FirstOrDefault(s => s.EmployeeId == attendance.EmployeeId);
                if (status != null)
                {
                    var typeName = run.AttendanceTypeName(attendance.AttendanceTypeId);
                    var reason = string.Format(
                        "HolidayPeriod deleted. HolidayPeriodOid : {0} | HolidayDate : {1} | Holiday : {2} | Holiday Calendar : {3} | Attendance Type : {4} | Start Date : {5} | End Date : {6}",
                        run.PeriodId, Day(date), run.HolidayName, run.HolidayCalendarName, typeName, Day(attendance.StartDate), Day(attendance.EndDate));

                    await LowerAsync(run, status, date, attendanceIsTimeSensitive, typeof(EmployeeAttendance), attendance.Id, reason);
                }
            }

            var before = AttendanceQuotaSnapshot.Of(attendance);
            await _attendanceCalculation.ReleaseAttendanceQuotaAsync(before);
            _retroTrigger.MarkStopRetroEffect(attendance);

            if (attendance.StartDate.Date == attendance.EndDate.Date)
            {
                await _attendances.DeleteAsync(attendance);
                continue;
            }

            EmployeeAttendance remainder = null;

            if (date == attendance.StartDate.Date)
            {
                attendance.StartDate = date.AddDays(1);
            }
            else if (date == attendance.EndDate.Date)
            {
                attendance.EndDate = date.AddDays(-1);
            }
            else
            {
                remainder = new EmployeeAttendance
                {
                    TenantId = attendance.TenantId,
                    EmployeeId = attendance.EmployeeId,
                    AttendanceTypeId = attendance.AttendanceTypeId,
                    AttendanceUnit = attendance.AttendanceUnit,
                    StartDate = date.AddDays(1),
                    EndDate = attendance.EndDate,
                };

                attendance.EndDate = date.AddDays(-1);
            }

            await _attendanceCalculation.ApplyTotalAttendDaysAsync(attendance);
            await _attendances.UpdateAsync(attendance);
            await _attendanceCalculation.AccrueAttendanceQuotaAsync(attendance);

            if (remainder != null)
            {
                _retroTrigger.MarkStopRetroEffect(remainder);
                await _attendanceCalculation.ApplyTotalAttendDaysAsync(remainder);
                await _attendances.InsertAsync(remainder);
                await _attendanceCalculation.AccrueAttendanceQuotaAsync(remainder);
            }
        }
    }

    #endregion

    #region << Payroll recalculation dates >>

    /// <summary>
    /// The block legacy repeats for a leave (162-194, 233-264, 324-354, 475-503, 767-799, 926-958): when leave
    /// is payroll sensitive, the employee's recalculation starts no later than the day before the holiday.
    /// </summary>
    private async Task LowerRetroDateForLeaveAsync(
        Run run, EmployeeAbsence leave, AbsenceType type, DateTime validateOn, DateTime retroDate, string dateLabel, DateTime shownDate)
    {
        if (!run.LeaveIsPayrollSensitive)
        {
            return;
        }

        await ValidateRetroAsync(run, leave.EmployeeId, validateOn, typeof(EmployeeAbsence));

        var status = _payrollStatuses.GetAll().FirstOrDefault(s => s.EmployeeId == leave.EmployeeId);
        if (status == null)
        {
            return;
        }

        var reason = string.Format(
            "HolidayPeriod {0}. HolidayPeriodOid : {1} | {2} : {3} | Holiday : {4} | Holiday Calendar : {5} | Leave Type : {6} | Start Date : {7} | End Date : {8}",
            run.Action, run.PeriodId, dateLabel, Day(shownDate), run.HolidayName, run.HolidayCalendarName, type.NameEn, Day(leave.StartDate), Day(leave.EndDate));

        await LowerAsync(run, status, retroDate, run.LeaveIsTimeSensitive, typeof(EmployeeAbsence), leave.Id, reason);
    }

    /// <summary>
    /// Legacy 578-606, "Change RetroDate for all": every ACTIVE employee's recalculation and next time
    /// evaluation start no later than the holiday date, whatever the System Objects flags say.
    /// </summary>
    private async Task LowerRetroDateForActiveEmployeesAsync(Run run, DateTime retroDate)
    {
        var statuses = _payrollStatuses.GetAll()
            .Where(s => s.Employee.Status == EmployeeStatus.Active)
            .ToList();

        var reason = string.Format(
            "HolidayPeriod {0}. Oid: {1} | retro HolidayDate : {2} | Holiday : {3} | Holiday Calendar : {4}",
            run.Action, run.PeriodId, Day(retroDate), run.HolidayName, run.HolidayCalendarName);

        foreach (var status in statuses)
        {
            await ValidateRetroAsync(run, status.EmployeeId, retroDate, typeof(HolidayPeriod));
            await LowerAsync(run, status, retroDate, lowerTimeEvaluation: true, typeof(HolidayPeriod), run.PeriodId, reason);
        }
    }

    /// <summary>
    /// Moves the two dates DOWN to <paramref name="date"/>, never up, and writes the reason when the
    /// recalculation date moved. An unset date (legacy <c>default(DateTime)</c> / <c>DBDtMinDate</c>) counts as
    /// "later than anything".
    /// </summary>
    private async Task LowerAsync(
        Run run, EmployeePayrollStatus status, DateTime date, bool lowerTimeEvaluation, Type entityType, int entityId, string reason)
    {
        var changed = false;

        if (PayrollDates.IsUnset(status.EarliestMasterDataChange) || status.EarliestMasterDataChange > date)
        {
            status.EarliestMasterDataChange = date;
            changed = true;

            await _retroReasonLogs.InsertAsync(new RetroReasonLog
            {
                TenantId = run.TenantId,
                EmployeeId = status.EmployeeId,
                ChangedOn = Clock.Now,
                RetroDate = date,
                EntityObjectName = entityType.FullName,
                EntityObjectId = entityId,
                RetroReason = reason,
            });
        }

        if (lowerTimeEvaluation && (PayrollDates.IsUnset(status.NextTimeEvaluationFrom) || status.NextTimeEvaluationFrom > date))
        {
            status.NextTimeEvaluationFrom = date;
            changed = true;
        }

        if (changed)
        {
            await _payrollStatuses.UpdateAsync(status);
        }
    }

    /// <summary>
    /// Legacy <c>PayrollDataService.ValidateRetroCalculation(Session, employee.CurrentPayrollArea, date, type)</c>.
    /// The answer depends only on the payroll area, so each area is asked once per date and type.
    /// </summary>
    private async Task ValidateRetroAsync(Run run, int employeeId, DateTime date, Type entityType)
    {
        var payrollArea = await _payrollAreas.GetEmployeePayrollAreaAsync(employeeId, Clock.Now.Date);
        if (payrollArea == null)
        {
            return;
        }

        if (!run.ValidatedRetro.Add((payrollArea.Id, date, entityType)))
        {
            return;
        }

        await _payrollData.ValidateRetroCalculationAsync(payrollArea, date, entityType);
    }

    #endregion

    #region << Probation >>

    /// <summary>
    /// Legacy 608-694 / 1048-1090: in working-days mode a holiday inside an employee's probation does not count
    /// towards it, so every active employee whose probation covers one of the dates has the end date worked out
    /// again. Called after the holiday row is written -- see the class remarks.
    /// </summary>
    private async Task RecalculateProbationAsync(params DateTime[] dates)
    {
        var personnelSettings = await _settings.GetPersonnelSettingsAsync();
        if (personnelSettings?.ProbationDaysCalculation != ProbationDaysCalculation.WorkingDays)
        {
            return;
        }

        var handled = new HashSet<int>();

        foreach (var date in dates.Distinct())
        {
            var employees = _employees.GetAll()
                .Where(e => e.Status == EmployeeStatus.Active && e.JoiningDate <= date && e.ProbationEndDate >= date)
                .ToList();

            foreach (var employee in employees)
            {
                if (!handled.Add(employee.Id))
                {
                    continue;
                }

                var probationEnd = await _probation.CalculateAsync(employee.Id);
                if (probationEnd == default || probationEnd == employee.ProbationEndDate.Date)
                {
                    continue;
                }

                employee.ProbationEndDate = probationEnd;
                await _employees.UpdateAsync(employee);
            }
        }
    }

    #endregion

    #region << Helpers >>

    /// <summary>
    /// Legacy <c>conflictLeave</c> (125-129): leave covering the day and starting on or after
    /// <c>EarliestEvaluationDate</c>. Only leave that is in effect -- legacy's table held nothing else.
    /// </summary>
    private List<EmployeeAbsence> LeavesCovering(Run run, DateTime date)
    {
        return _absences.GetAll()
            .Where(a => a.StartDate <= date && a.EndDate >= date && a.StartDate >= run.EarliestEvaluationDate)
            .ToList()
            .Where(a => IsEffective(a.WorkflowStatus))
            .OrderBy(a => a.EmployeeId)
            .ThenBy(a => a.StartDate)
            .ToList();
    }

    /// <summary>
    /// Legacy <c>EmployeeAbsenceQuota.GetEmployeeAbsenceQuota(emp, type, startDate, endDate, session)</c>
    /// (300-309): any annual-leave type shares the quota of type code "1", and the row is the one whose
    /// DEDUCTION period contains the whole leave.
    /// </summary>
    private EmployeeAbsenceQuota FindQuota(Run run, EmployeeAbsence leave, AbsenceType type)
    {
        var quotaType = type.QuotaType != QuotaType.AnnualLeave ? type : run.AbsenceTypeByCode(AnnualAbsenceTypeCode);
        if (quotaType == null)
        {
            return null;
        }

        return _quotas.GetAll()
            .FirstOrDefault(q => q.EmployeeId == leave.EmployeeId
                                 && q.AbsenceTypeId == quotaType.Id
                                 && q.DeductionFrom <= leave.StartDate
                                 && q.DeductionTo >= leave.EndDate);
    }

    /// <summary>Legacy <c>QuotaBalance</c>: accrued less used, adjusted and forfeited.</summary>
    private static double QuotaBalance(EmployeeAbsenceQuota quota)
    {
        return quota.QuotaAccrued - (quota.QuotaUsed + quota.QuotaAdjusted + quota.QuotaForfeited);
    }

    /// <summary>Legacy <c>if (forfeitRule == ForfeitRule.Monthly) AccrualService.CalculateForfeitForLeave(...)</c>.</summary>
    private async Task RecalculateForfeitAsync(Run run, int employeeId, DateTime startDate, DateTime endDate)
    {
        if (run.ForfeitRule != ForfeitRule.Monthly)
        {
            return;
        }

        // The forfeit reads the leave rows back from the database, so the change has to be there first.
        await SaveChangesAsync();

        var from = startDate.Date;
        var subGroupId = _orgAssignments.GetAll()
            .Where(a => a.EmployeeId == employeeId && a.StartDate <= from && a.EndDate >= from)
            .OrderByDescending(a => a.StartDate)
            .Select(a => a.EmployeeSubGroupId)
            .FirstOrDefault();

        await _accrual.CalculateForfeitForLeaveAsync(employeeId, subGroupId, from, endDate.Date, prevEmployeeAbsenceId: null);
    }

    private static bool IsEffective(RequestStatus? status)
    {
        return status is null or RequestStatus.Approved or RequestStatus.Closed;
    }

    private async Task SaveChangesAsync()
    {
        var unitOfWork = UnitOfWorkManager?.Current;
        if (unitOfWork != null)
        {
            await unitOfWork.SaveChangesAsync();
        }
    }

    /// <summary>Legacy's dd/MM/yyyy, pinned to the invariant culture so the separator is always a slash.</summary>
    private static string Day(DateTime date) => date.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);

    private async Task<Run> StartAsync(HolidayPeriod period, int holidayId, string action)
    {
        var holiday = _holidays.GetAll()
            .Where(h => h.Id == holidayId)
            .Select(h => new { h.NameEn, h.HolidayCalendarId, CalendarName = h.HolidayCalendar.NameEn })
            .FirstOrDefault();

        if (holiday == null)
        {
            // Legacy: "Holiday Cannot be blank."
            throw new UserFriendlyException(L("HolidayCannotBeBlank"));
        }

        var timeSettings = await _settings.GetTimeSettingsAsync();
        var tenantId = period.TenantId;

        return new Run(_absenceTypes)
        {
            Action = action,
            TenantId = tenantId,
            PeriodId = period.Id,
            HolidayName = holiday.NameEn,
            HolidayCalendarId = holiday.HolidayCalendarId,
            HolidayCalendarName = holiday.CalendarName,
            EarliestEvaluationDate = timeSettings?.EarliestEvaluationDate ?? default,
            ForfeitRule = timeSettings?.ForfeitRule ?? ForfeitRule.None,
            LeaveIsPayrollSensitive = _sensitiveTypes.IsPayrollSensitive(tenantId, typeof(EmployeeAbsence)),
            LeaveIsTimeSensitive = _sensitiveTypes.IsTimeSensitive(tenantId, typeof(EmployeeAbsence)),
            AttendanceTypeNameLookup = id => _attendanceTypes.GetAll().Where(t => t.Id == id).Select(t => t.NameEn).FirstOrDefault(),
        };
    }

    /// <summary>What one create, move or delete needs throughout: read once, at the start.</summary>
    private sealed class Run
    {
        private readonly IRepository<AbsenceType> _absenceTypes;
        private readonly Dictionary<int, AbsenceType> _typesById = new();
        private readonly Dictionary<string, AbsenceType> _typesByCode = new();
        private readonly Dictionary<int, string> _attendanceTypeNames = new();

        public Run(IRepository<AbsenceType> absenceTypes)
        {
            _absenceTypes = absenceTypes;
        }

        public string Action { get; init; }

        public int TenantId { get; init; }

        public int PeriodId { get; set; }

        public string HolidayName { get; init; }

        public int HolidayCalendarId { get; init; }

        public string HolidayCalendarName { get; init; }

        public DateTime EarliestEvaluationDate { get; init; }

        public ForfeitRule ForfeitRule { get; init; }

        public bool LeaveIsPayrollSensitive { get; init; }

        public bool LeaveIsTimeSensitive { get; init; }

        public HashSet<(int PayrollAreaId, DateTime Date, Type EntityType)> ValidatedRetro { get; } = new();

        public Func<int, string> AttendanceTypeNameLookup { get; init; }

        public AbsenceType AbsenceType(int id)
        {
            if (!_typesById.TryGetValue(id, out var type))
            {
                type = _absenceTypes.GetAll().FirstOrDefault(t => t.Id == id);
                _typesById[id] = type;
            }

            return type;
        }

        public AbsenceType AbsenceTypeByCode(string code)
        {
            if (!_typesByCode.TryGetValue(code, out var type))
            {
                type = _absenceTypes.GetAll().FirstOrDefault(t => t.Code == code);
                _typesByCode[code] = type;
            }

            return type;
        }

        public string AttendanceTypeName(int id)
        {
            if (!_attendanceTypeNames.TryGetValue(id, out var name))
            {
                name = AttendanceTypeNameLookup?.Invoke(id);
                _attendanceTypeNames[id] = name;
            }

            return name;
        }
    }

    #endregion
}
