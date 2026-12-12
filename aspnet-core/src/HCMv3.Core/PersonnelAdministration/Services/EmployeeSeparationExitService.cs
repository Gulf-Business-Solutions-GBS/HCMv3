using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Abp.Domain.Repositories;
using Abp.Timing;
using Abp.UI;
using HCMv3.Authorization.Users;
using HCMv3.Licensing;
using HCMv3.PayrollManagement.PayrollLock;
using HCMv3.SystemSettings.Services;
using HCMv3.TimeManagement;
using Microsoft.EntityFrameworkCore;

namespace HCMv3.PersonnelAdministration.Services;

/// <inheritdoc cref="IEmployeeSeparationExitService"/>
public class EmployeeSeparationExitService : HCMv3DomainServiceBase, IEmployeeSeparationExitService
{
    /// <summary>Legacy reopened a revoked exit's contract to this date.</summary>
    public static readonly DateTime OpenContractEndDate = new DateTime(9999, 12, 31);

    private const string AnnualLeaveCode = "1";

    private readonly IRepository<EmployeeSeparation> _separationRepository;
    private readonly IRepository<Employee> _employeeRepository;
    private readonly IRepository<EmployeeRejoin> _rejoinRepository;
    private readonly IRepository<EmployeeFnFPayment> _fnfPaymentRepository;
    private readonly IRepository<EmployeeContract> _contractRepository;
    private readonly IRepository<TimeRegister> _timeRegisterRepository;
    private readonly IRepository<EmployeeAbsenceQuota> _absenceQuotaRepository;
    private readonly IRepository<User, long> _userRepository;
    private readonly ISysSettingsAccessor _sysSettingsAccessor;
    private readonly IPayrollRetroTrigger _retroTrigger;
    private readonly IActiveEmployeeLimitChecker _activeEmployeeLimitChecker;

    public EmployeeSeparationExitService(
        IRepository<EmployeeSeparation> separationRepository,
        IRepository<Employee> employeeRepository,
        IRepository<EmployeeRejoin> rejoinRepository,
        IRepository<EmployeeFnFPayment> fnfPaymentRepository,
        IRepository<EmployeeContract> contractRepository,
        IRepository<TimeRegister> timeRegisterRepository,
        IRepository<EmployeeAbsenceQuota> absenceQuotaRepository,
        IRepository<User, long> userRepository,
        ISysSettingsAccessor sysSettingsAccessor,
        IPayrollRetroTrigger retroTrigger,
        IActiveEmployeeLimitChecker activeEmployeeLimitChecker)
    {
        _separationRepository = separationRepository;
        _employeeRepository = employeeRepository;
        _rejoinRepository = rejoinRepository;
        _fnfPaymentRepository = fnfPaymentRepository;
        _contractRepository = contractRepository;
        _timeRegisterRepository = timeRegisterRepository;
        _absenceQuotaRepository = absenceQuotaRepository;
        _userRepository = userRepository;
        _sysSettingsAccessor = sysSettingsAccessor;
        _retroTrigger = retroTrigger;
        _activeEmployeeLimitChecker = activeEmployeeLimitChecker;
    }

    /// <inheritdoc/>
    public async Task<int> CalculateNoticePeriodDaysAsync(DateTime submissionDate, DateTime? lastDayInService)
    {
        if (!lastDayInService.HasValue
            || lastDayInService.Value == default
            || lastDayInService.Value.Date == submissionDate.Date)
        {
            return 1;
        }

        var generalSettings = await _sysSettingsAccessor.GetGeneralSettingsAsync();
        var excludeSubmissionDate = generalSettings != null && generalSettings.NoticePeriodDaysExcludingSubmissionDate;
        var days = (int)lastDayInService.Value.Date.Subtract(submissionDate.Date).TotalDays;

        return excludeSubmissionDate ? days : days + 1;
    }

    /// <inheritdoc/>
    public async Task EnsureNotSettledAsync(int employeeId, DateTime submissionDate)
    {
        var employee = await _employeeRepository.GetAll()
            .Where(e => e.Id == employeeId)
            .Select(e => new { e.Code, e.FullNameEn, e.JoiningDate })
            .FirstOrDefaultAsync();
        if (employee == null)
        {
            return;
        }

        var startExit = await GetServiceStartAsync(employeeId, employee.JoiningDate, submissionDate);

        var payment = await _fnfPaymentRepository.GetAll()
            .Where(r => r.EmployeeId == employeeId && r.CompensationDate >= startExit)
            .OrderBy(r => r.CompensationDate)
            .Select(r => new { r.CompensationDate })
            .FirstOrDefaultAsync();

        if (payment != null)
        {
            throw new UserFriendlyException(L(
                "SeparationBlockedByFullAndFinalPayment",
                EmployeeLabel(employee.Code, employee.FullNameEn),
                payment.CompensationDate.ToString("dd/MM/yyyy")));
        }
    }

    /// <inheritdoc/>
    public async Task EnsureNoOtherActiveExitAsync(int employeeId, DateTime submissionDate, int? separationId)
    {
        var employee = await _employeeRepository.GetAll()
            .Where(e => e.Id == employeeId)
            .Select(e => new { e.Code, e.FullNameEn, e.JoiningDate })
            .FirstOrDefaultAsync();
        if (employee == null)
        {
            return;
        }

        var startExit = await GetServiceStartAsync(employeeId, employee.JoiningDate, submissionDate);
        var excludeId = separationId ?? 0;

        var other = await _separationRepository.GetAll()
            .Where(s => s.Id != excludeId
                        && s.EmployeeId == employeeId
                        && s.SubmissionDate >= startExit
                        && s.RevokeDate == null)
            .Select(s => new { s.SubmissionDate })
            .FirstOrDefaultAsync();

        if (other != null)
        {
            throw new UserFriendlyException(L(
                "SeparationAlreadyEntered",
                EmployeeLabel(employee.Code, employee.FullNameEn),
                other.SubmissionDate.ToString("dd/MM/yyyy")));
        }
    }

    /// <inheritdoc/>
    public async Task ApplyAsync(EmployeeSeparation separation)
    {
        var lastDay = separation.LastDayInService.Date;

        // << Set Contract EndDate >>: the latest contract (by StartDate) ends with the service, or is reopened when
        // the exit is revoked. Legacy flagged it IsEndDateAutoChange so this save is not a pay change of its own.
        var contract = await _contractRepository.GetAll()
            .Where(c => c.EmployeeId == separation.EmployeeId)
            .OrderByDescending(c => c.StartDate)
            .FirstOrDefaultAsync();
        if (contract != null)
        {
            contract.EndDate = separation.RevokeDate.HasValue ? OpenContractEndDate : lastDay;
            _retroTrigger.MarkEndDateAutoChange(contract);
            await _contractRepository.UpdateAsync(contract);
        }

        // << Delete TimeRegister >>: no time is evaluated after the last day in service.
        var laterDays = await _timeRegisterRepository.GetAll()
            .Where(r => r.EmployeeId == separation.EmployeeId && r.DayDate > lastDay)
            .ToListAsync();
        await RemoveAnnualLeaveAccrualAsync(separation.EmployeeId, laterDays);
        foreach (var day in laterDays)
        {
            await _timeRegisterRepository.DeleteAsync(day);
        }

        // Legacy SetRetroDate(Session, GetType(), Employee, LastDayInService): payroll recalculates from that day.
        _retroTrigger.SetRetroDate(typeof(EmployeeSeparation), separation.EmployeeId, lastDay, separation.Id);
    }

    /// <summary>
    /// Legacy <c>TimeRegister.OnDeleting</c>: a deleted day gives back the annual leave it had accrued. Without
    /// this a leaver evaluated beyond the last day in service keeps leave never earned, and the Full &amp; Final
    /// offers it for payment.
    /// </summary>
    private async Task RemoveAnnualLeaveAccrualAsync(int employeeId, List<TimeRegister> deletedDays)
    {
        var accruedDays = deletedDays.Where(d => d.AnnualLeaveAccrualPerDay != 0).ToList();
        if (accruedDays.Count == 0)
        {
            return;
        }

        var quotas = await _absenceQuotaRepository.GetAll()
            .Where(q => q.EmployeeId == employeeId && q.AbsenceType.Code == AnnualLeaveCode)
            .OrderBy(q => q.Id)
            .ToListAsync();

        // Each day belongs to the first quota whose entitlement covers it.
        foreach (var quotaDays in accruedDays
                     .GroupBy(d => quotas.FirstOrDefault(q => q.EntitlementFrom <= d.DayDate && q.EntitlementTo >= d.DayDate))
                     .Where(g => g.Key != null))
        {
            var quota = quotaDays.Key;
            var previousAccrued = quota.QuotaAccrued;

            quota.QuotaAccrued = Math.Round(previousAccrued - quotaDays.Sum(d => d.AnnualLeaveAccrualPerDay), 6);
            quota.ActualQuotaAccrued += quota.QuotaAccrued - previousAccrued;
            await _absenceQuotaRepository.UpdateAsync(quota);
        }
    }

    /// <inheritdoc/>
    public async Task ReactivateAfterExitRemovalAsync(int employeeId, int separationId, DateTime previousLastDayInService)
    {
        if (previousLastDayInService == default || previousLastDayInService.Date >= Clock.Now.Date)
        {
            return;
        }

        var employee = await _employeeRepository.FirstOrDefaultAsync(e => e.Id == employeeId);
        if (employee == null)
        {
            return;
        }

        // Ignore historical exits that were followed by a rejoin, as legacy did.
        var rejoinDates = await _rejoinRepository.GetAll()
            .Where(r => r.EmployeeId == employeeId)
            .Select(r => r.RejoinDate)
            .ToListAsync();
        var otherExits = await _separationRepository.GetAll()
            .Where(s => s.EmployeeId == employeeId && s.Id != separationId && s.RevokeDate == null)
            .Select(s => s.LastDayInService)
            .ToListAsync();
        var hasOtherValidExit = otherExits.Any(lastDay => !rejoinDates.Any(rejoin => rejoin.Date > lastDay.Date));
        if (hasOtherValidExit)
        {
            return;
        }

        if (employee.Status != EmployeeStatus.Active)
        {
            // Reactivating counts against the subscription's active-employee limit, as a rejoin does.
            await _activeEmployeeLimitChecker.EnsureCanActivateAsync(employee.TenantId, employee.Id);
            employee.Status = EmployeeStatus.Active;
            await _employeeRepository.UpdateAsync(employee);
        }

        if (employee.UserId.HasValue)
        {
            var user = await _userRepository.FirstOrDefaultAsync(u => u.Id == employee.UserId.Value);
            if (user != null && !user.IsActive)
            {
                user.IsActive = true;
                await _userRepository.UpdateAsync(user);
            }
        }
    }

    /// <summary>
    /// Legacy <c>startExit</c>: the later of the joining date and the earliest evaluation date, moved up to the
    /// latest rejoin under the same employee code between then and <paramref name="submissionDate"/>.
    /// </summary>
    private async Task<DateTime> GetServiceStartAsync(int employeeId, DateTime joiningDate, DateTime submissionDate)
    {
        var timeSettings = await _sysSettingsAccessor.GetTimeSettingsAsync();
        var earliestEvaluationDate = timeSettings?.EarliestEvaluationDate ?? default;

        var startExit = joiningDate > earliestEvaluationDate ? joiningDate : earliestEvaluationDate;
        var submission = submissionDate.Date;

        var rejoin = await _rejoinRepository.GetAll()
            .Where(r => r.EmployeeId == employeeId
                        && !r.CreateNewEmployeeCode
                        && r.RejoinDate <= submission
                        && r.RejoinDate >= startExit)
            .OrderByDescending(r => r.RejoinDate)
            .Select(r => (DateTime?)r.RejoinDate)
            .FirstOrDefaultAsync();

        return rejoin ?? startExit;
    }

    private static string EmployeeLabel(string code, string name)
    {
        return string.IsNullOrWhiteSpace(name) ? code : code + " - " + name;
    }
}
