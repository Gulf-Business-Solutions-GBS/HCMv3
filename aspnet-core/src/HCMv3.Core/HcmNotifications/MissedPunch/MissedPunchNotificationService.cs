using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Abp.Domain.Repositories;
using Abp.Domain.Uow;
using HCMv3.GeneralMasterInfo;
using HCMv3.PersonnelAdministration;
using HCMv3.SystemSecurity;
using HCMv3.TimeManagement;
using HCMv3.TimeManagement.Services;

namespace HCMv3.HcmNotifications.MissedPunch;

/// <inheritdoc cref="IMissedPunchNotificationService"/>
/// <remarks>
/// <para><b>Kept from legacy:</b> only policies with the notification switched on; only active employees;
/// the notice is due once <c>now</c> is past duty start (punch in) or duty end (punch out) plus the policy's
/// time limit, with no upper bound that day; nothing on a day off (a duty whose start equals its end), on
/// leave, on a public holiday or after the last day in service; a punch-out notice is sent whether or not
/// the employee punched in, and carries the punch-in time or "Not Done"; nothing is sent until a
/// Notification Config named <see cref="MissedPunchInConfigName"/> / <see cref="MissedPunchOutConfigName"/>
/// exists; an employee is notified about once per day and kind, and retried while nobody was reached.</para>
///
/// <para><b>Different from legacy, deliberately:</b>
/// (1) one notice per employee goes to whoever the Notification Config names (employee, manager, groups),
/// by in-app notice and email, where legacy mailed one summary table to the config's groups and a separate
/// template mail to the employee;
/// (2) the duty is the one the time engine would use (roster and substitute duty included), where legacy
/// read only the duty period's weekday slot;
/// (3) the policy is the one in force today, where legacy took the open-ended assignment;
/// (4) "already notified" is kept per kind, where legacy's punch-in check also counted a punch-out notice.</para>
/// </remarks>
[UnitOfWork]
public class MissedPunchNotificationService : HCMv3DomainServiceBase, IMissedPunchNotificationService
{
    /// <summary>Legacy's Notification Config names, kept verbatim so an existing configuration still matches.</summary>
    public const string MissedPunchInConfigName = "MissedPunchIn";
    public const string MissedPunchOutConfigName = "MissedPunchOut";

    private readonly IRepository<TimePolicy> _timePolicyRepository;
    private readonly IRepository<EmployeeTimePolicy> _employeeTimePolicyRepository;
    private readonly IRepository<Employee> _employeeRepository;
    private readonly IRepository<TimeEvent> _timeEventRepository;
    private readonly IRepository<TransType> _transTypeRepository;
    private readonly IRepository<EmployeeAbsence> _employeeAbsenceRepository;
    private readonly IRepository<EmployeeSeparation> _employeeSeparationRepository;
    private readonly IRepository<NotificationConfig> _notificationConfigRepository;
    private readonly IRepository<EmailTemplate> _emailTemplateRepository;
    private readonly IRepository<NotificationSentLog, long> _sentLogRepository;
    private readonly IPunchDutyResolver _punchDutyResolver;
    private readonly ITimeDataService _timeDataService;
    private readonly INotificationDeliveryService _deliveryService;

    public MissedPunchNotificationService(
        IRepository<TimePolicy> timePolicyRepository,
        IRepository<EmployeeTimePolicy> employeeTimePolicyRepository,
        IRepository<Employee> employeeRepository,
        IRepository<TimeEvent> timeEventRepository,
        IRepository<TransType> transTypeRepository,
        IRepository<EmployeeAbsence> employeeAbsenceRepository,
        IRepository<EmployeeSeparation> employeeSeparationRepository,
        IRepository<NotificationConfig> notificationConfigRepository,
        IRepository<EmailTemplate> emailTemplateRepository,
        IRepository<NotificationSentLog, long> sentLogRepository,
        IPunchDutyResolver punchDutyResolver,
        ITimeDataService timeDataService,
        INotificationDeliveryService deliveryService)
    {
        _timePolicyRepository = timePolicyRepository;
        _employeeTimePolicyRepository = employeeTimePolicyRepository;
        _employeeRepository = employeeRepository;
        _timeEventRepository = timeEventRepository;
        _transTypeRepository = transTypeRepository;
        _employeeAbsenceRepository = employeeAbsenceRepository;
        _employeeSeparationRepository = employeeSeparationRepository;
        _notificationConfigRepository = notificationConfigRepository;
        _emailTemplateRepository = emailTemplateRepository;
        _sentLogRepository = sentLogRepository;
        _punchDutyResolver = punchDutyResolver;
        _timeDataService = timeDataService;
        _deliveryService = deliveryService;
    }

    public virtual Task<int> SendMissedPunchInAsync(DateTime now)
    {
        return SendAsync(now, isPunchIn: true);
    }

    public virtual Task<int> SendMissedPunchOutAsync(DateTime now)
    {
        return SendAsync(now, isPunchIn: false);
    }

    private async Task<int> SendAsync(DateTime now, bool isPunchIn)
    {
        var today = now.Date;
        var tomorrow = today.AddDays(1);
        var notificationName = isPunchIn ? HcmNotificationNames.MissedPunchIn : HcmNotificationNames.MissedPunchOut;

        var policies = _timePolicyRepository.GetAll()
            .Where(p => isPunchIn ? p.IsMissedPunchInNotiEnabled : p.IsMissedPunchOutNotiEnabled)
            .ToList()
            .ToDictionary(p => p.Id);

        if (policies.Count == 0)
        {
            return 0;
        }

        var configName = isPunchIn ? MissedPunchInConfigName : MissedPunchOutConfigName;
        var config = _notificationConfigRepository.GetAll().FirstOrDefault(c => c.Name == configName);
        if (config == null)
        {
            return 0;
        }

        var template = config.EmailTemplateId.HasValue
            ? _emailTemplateRepository.GetAll().FirstOrDefault(t => t.Id == config.EmailTemplateId.Value)
            : null;

        var policyIds = policies.Keys.ToList();
        var assignments = _employeeTimePolicyRepository.GetAll()
            .Where(a => policyIds.Contains(a.TimePolicyId) && a.StartDate <= today && a.EndDate >= today)
            .Select(a => new { a.EmployeeId, a.TimePolicyId })
            .ToList();

        if (assignments.Count == 0)
        {
            return 0;
        }

        var employeeIds = assignments.Select(a => a.EmployeeId).Distinct().ToList();

        var employees = _employeeRepository.GetAll()
            .Where(e => employeeIds.Contains(e.Id) && e.Status == EmployeeStatus.Active)
            .ToList()
            .ToDictionary(e => e.Id);

        var alreadyNotified = _sentLogRepository.GetAll()
            .Where(l => l.NotificationName == notificationName && l.SentDate == today && l.WasSent)
            .Select(l => l.RecordId)
            .ToList()
            .ToHashSet();

        var onLeave = _employeeAbsenceRepository.GetAll()
            .Where(a => employeeIds.Contains(a.EmployeeId) && a.StartDate <= today && a.EndDate >= today)
            .Select(a => a.EmployeeId)
            .ToList()
            .ToHashSet();

        var separated = _employeeSeparationRepository.GetAll()
            .Where(s => employeeIds.Contains(s.EmployeeId) && s.LastDayInService < today)
            .Select(s => s.EmployeeId)
            .ToList()
            .ToHashSet();

        var clockInTypeId = TransTypeIdOf(TransTypeCodes.ClockIn);
        var clockOutTypeId = TransTypeIdOf(TransTypeCodes.ClockOut);

        var punches = _timeEventRepository.GetAll()
            .Where(t => employeeIds.Contains(t.EmployeeId)
                        && t.TransDate >= today && t.TransDate < tomorrow
                        && (t.TransTypeId == clockInTypeId || t.TransTypeId == clockOutTypeId))
            .Select(t => new { t.EmployeeId, t.TransTypeId, t.TransTime })
            .ToList();

        var sent = 0;

        foreach (var assignment in assignments)
        {
            if (!employees.TryGetValue(assignment.EmployeeId, out var employee)
                || alreadyNotified.Contains(employee.Id)
                || onLeave.Contains(employee.Id)
                || separated.Contains(employee.Id))
            {
                continue;
            }

            try
            {
                var policy = policies[assignment.TimePolicyId];

                var duty = await _punchDutyResolver.TryResolveDutyAsync(employee.Id, today);
                if (duty == null || duty.StartTime == duty.EndTime)
                {
                    // Legacy's only day-off test: an off duty runs 00:00 to 00:00.
                    continue;
                }

                var dutyStart = today.Add(WithoutSeconds(duty.StartTime));
                var dutyEnd = today.Add(WithoutSeconds(duty.EndTime));

                var notifyAt = isPunchIn
                    ? dutyStart.AddMinutes(policy.MissedPunchInNotiTimeLimit)
                    : dutyEnd.AddMinutes(policy.MissedPunchOutNotiTimeLimit);

                if (now <= notifyAt)
                {
                    continue;
                }

                var wantedTypeId = isPunchIn ? clockInTypeId : clockOutTypeId;
                if (punches.Any(p => p.EmployeeId == employee.Id && p.TransTypeId == wantedTypeId))
                {
                    continue;
                }

                var holidays = await _timeDataService.GetPublicHolidaysDatesAsync(employee, today, today);
                if (holidays.Any(h => h.Date == today))
                {
                    continue;
                }

                var shiftStart = dutyStart.ToString("hh:mm tt");
                var shiftEnd = dutyEnd.ToString("hh:mm tt");
                var firstPunchIn = punches
                    .Where(p => p.EmployeeId == employee.Id && p.TransTypeId == clockInTypeId)
                    .OrderBy(p => p.TransTime.TimeOfDay)
                    .Select(p => p.TransTime.ToString("HH:mm"))
                    .FirstOrDefault() ?? L("MissedPunchNotDone");

                var result = await _deliveryService.DeliverAsync(new NotificationDelivery
                {
                    NotificationName = notificationName,
                    NotificationConfig = config,
                    Subject = employee,
                    EmailTemplate = template,
                    MergeValues = new Dictionary<string, object>
                    {
                        ["ShiftStartDisplayTime"] = shiftStart,
                        ["ShiftEndDisplayTime"] = shiftEnd,
                        ["PunchIn"] = isPunchIn ? L("MissedPunchNotDone") : firstPunchIn,
                        ["PunchOut"] = L("MissedPunchNotDone")
                    },
                    FallbackMessage = isPunchIn
                        ? L("MissedPunchInNotificationMessage", employee.Code, employee.FullNameEn, shiftStart, shiftEnd)
                        : L("MissedPunchOutNotificationMessage", employee.Code, employee.FullNameEn, shiftStart, shiftEnd, firstPunchIn)
                });

                // Legacy logs only a successful send, so an employee nobody was reached about is tried again
                // on the next run.
                if (result.InAppCount > 0 || result.EmailSent)
                {
                    await _sentLogRepository.InsertAsync(new NotificationSentLog
                    {
                        TenantId = employee.TenantId,
                        NotificationName = notificationName,
                        SourceCode = NotificationRuleSourceCodes.Employee,
                        RecordId = employee.Id,
                        SentDate = today,
                        RecipientCount = result.RecipientCount,
                        WasSent = true,
                        IsFinal = true
                    });

                    sent++;
                }
            }
            catch (Exception exception)
            {
                // One employee's broken duty setup must not stop everyone else's notice (legacy lost the whole run).
                Logger.Error(
                    $"{notificationName} notice failed for employee {employee.Code}: {exception.Message}", exception);
            }
        }

        return sent;
    }

    private int TransTypeIdOf(string code)
    {
        return _transTypeRepository.GetAll().Where(t => t.Code == code).Select(t => t.Id).FirstOrDefault();
    }

    private static TimeSpan WithoutSeconds(TimeSpan time)
    {
        return new TimeSpan(time.Hours, time.Minutes, 0);
    }
}
