using System;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Abp.Domain.Repositories;
using Abp.Timing;
using HCMv3.GeneralMasterInfo;
using HCMv3.PayrollManagement;
using HCMv3.SystemSecurity;
using HCMv3.TimeManagement;
using Microsoft.EntityFrameworkCore;

namespace HCMv3.PersonnelAdministration.Services;

/// <summary>
/// Ported from legacy <c>Employee.ValidateJoiningDate</c> (Employee.cs 1776-1995), step for step and in the same
/// order. Legacy ran it from <c>OnSaving</c> on an existing employee whose joining date differed from the loaded
/// value, after the salary-register guard:
/// <list type="number">
/// <item><description>joining date moved LATER: delete the employee's <see cref="TimeRegister"/> days before it;</description></item>
/// <item><description>the FIRST (earliest StartDate) Contract, Org Assignment, Basic Pay, Time Policy, Manager,
/// Sponsor and Bank record moves its StartDate to the new joining date;</description></item>
/// <item><description>the first Duty Period moves to the 1st of the joining month;</description></item>
/// <item><description>the first Employee Action of the hiring Personal Action (legacy <c>Code == "1"</c>) moves to
/// the joining date (legacy also set its EndDate, which HCMv3's EmployeeAction does not have);</description></item>
/// <item><description>the first Leave Quota of every accruing leave type and the first Indemnity Quota follow it
/// (<see cref="IEmployeeLeaveQuotaRealignService"/>, <see cref="IEmployeeIndemnityQuotaSyncService"/>);</description></item>
/// <item><description><see cref="EmployeePayrollStatus"/>: created on the joining date when missing, otherwise
/// <c>EarliestMasterDataChange</c> and <c>NextTimeEvaluationFrom</c> move DOWN to the joining date (never up), with a
/// <see cref="RetroReasonLog"/> line "Joining Date changed from X to Y".</description></item>
/// </list>
/// Only the first record of each kind moves; later records (e.g. a second contract) are left alone, as in legacy.
/// The StartDate saves also go through <c>PayrollLockEntityHook</c>, exactly as legacy's <c>MyBaseObject.OnSaving</c>
/// ran for each of them.
/// </summary>
public class EmployeeJoiningDateChangeService : HCMv3DomainServiceBase, IEmployeeJoiningDateChangeService
{
    /// <summary>Legacy: <c>PersonalAction.Code == "1"</c> is Joining/Recruitment.</summary>
    public const string JoiningPersonalActionCode = "1";

    private readonly IRepository<TimeRegister> _timeRegisterRepository;
    private readonly IRepository<EmployeeContract> _contractRepository;
    private readonly IRepository<EmployeeOrgAssignment> _orgAssignmentRepository;
    private readonly IRepository<EmployeeBasicPay> _basicPayRepository;
    private readonly IRepository<EmployeeTimePolicy> _timePolicyRepository;
    private readonly IRepository<EmployeeDutyPeriod> _dutyPeriodRepository;
    private readonly IRepository<EmployeeManager> _managerRepository;
    private readonly IRepository<EmployeeSponsor> _sponsorRepository;
    private readonly IRepository<EmployeeBank> _bankRepository;
    private readonly IRepository<PersonalAction> _personalActionRepository;
    private readonly IRepository<EmployeeAction> _employeeActionRepository;
    private readonly IRepository<EmployeePayrollStatus> _payrollStatusRepository;
    private readonly IRepository<RetroReasonLog> _retroReasonLogRepository;
    private readonly IEmployeeLeaveQuotaRealignService _leaveQuotaRealignService;
    private readonly IEmployeeIndemnityQuotaSyncService _indemnityQuotaSyncService;

    public EmployeeJoiningDateChangeService(
        IRepository<TimeRegister> timeRegisterRepository,
        IRepository<EmployeeContract> contractRepository,
        IRepository<EmployeeOrgAssignment> orgAssignmentRepository,
        IRepository<EmployeeBasicPay> basicPayRepository,
        IRepository<EmployeeTimePolicy> timePolicyRepository,
        IRepository<EmployeeDutyPeriod> dutyPeriodRepository,
        IRepository<EmployeeManager> managerRepository,
        IRepository<EmployeeSponsor> sponsorRepository,
        IRepository<EmployeeBank> bankRepository,
        IRepository<PersonalAction> personalActionRepository,
        IRepository<EmployeeAction> employeeActionRepository,
        IRepository<EmployeePayrollStatus> payrollStatusRepository,
        IRepository<RetroReasonLog> retroReasonLogRepository,
        IEmployeeLeaveQuotaRealignService leaveQuotaRealignService,
        IEmployeeIndemnityQuotaSyncService indemnityQuotaSyncService)
    {
        _timeRegisterRepository = timeRegisterRepository;
        _contractRepository = contractRepository;
        _orgAssignmentRepository = orgAssignmentRepository;
        _basicPayRepository = basicPayRepository;
        _timePolicyRepository = timePolicyRepository;
        _dutyPeriodRepository = dutyPeriodRepository;
        _managerRepository = managerRepository;
        _sponsorRepository = sponsorRepository;
        _bankRepository = bankRepository;
        _personalActionRepository = personalActionRepository;
        _employeeActionRepository = employeeActionRepository;
        _payrollStatusRepository = payrollStatusRepository;
        _retroReasonLogRepository = retroReasonLogRepository;
        _leaveQuotaRealignService = leaveQuotaRealignService;
        _indemnityQuotaSyncService = indemnityQuotaSyncService;
    }

    public async Task ApplyAsync(Employee employee, DateTime previousJoiningDate)
    {
        var joiningDate = employee.JoiningDate.Date;
        if (joiningDate == previousJoiningDate.Date)
        {
            return;
        }

        var employeeId = employee.Id;

        // << Delete TimeRegister >> -- only when the employee now joins LATER: days before the new start never happened.
        if (joiningDate > previousJoiningDate.Date)
        {
            var staleDays = await _timeRegisterRepository.GetAll()
                .Where(r => r.EmployeeId == employeeId && r.DayDate < joiningDate)
                .ToListAsync();
            foreach (var day in staleDays)
            {
                await _timeRegisterRepository.DeleteAsync(day);
            }
        }

        // << Update ... StartDate >> -- the FIRST record of each kind, by StartDate, as legacy's OrderBy(StartDate).First().
        await MoveFirstStartDateAsync(_contractRepository, employeeId, joiningDate);
        await MoveFirstStartDateAsync(_orgAssignmentRepository, employeeId, joiningDate);
        await MoveFirstStartDateAsync(_basicPayRepository, employeeId, joiningDate);
        await MoveFirstStartDateAsync(_timePolicyRepository, employeeId, joiningDate);
        // << Update DutyPeriod StartDate >> -- duty periods are month-aligned: 1st of the joining month.
        await MoveFirstStartDateAsync(_dutyPeriodRepository, employeeId, new DateTime(joiningDate.Year, joiningDate.Month, 1));
        await MoveFirstStartDateAsync(_managerRepository, employeeId, joiningDate);
        await MoveFirstStartDateAsync(_sponsorRepository, employeeId, joiningDate);
        await MoveFirstStartDateAsync(_bankRepository, employeeId, joiningDate);

        // << Update Joining Action StartDate >>
        var joiningActionId = await _personalActionRepository.GetAll()
            .Where(a => a.Code == JoiningPersonalActionCode)
            .OrderBy(a => a.Id)
            .Select(a => (int?)a.Id)
            .FirstOrDefaultAsync();
        if (joiningActionId.HasValue)
        {
            var hireAction = await _employeeActionRepository.GetAll()
                .Where(a => a.EmployeeId == employeeId && a.PersonalActionId == joiningActionId.Value)
                .OrderBy(a => a.StartDate)
                .ThenBy(a => a.Id)
                .FirstOrDefaultAsync();
            if (hireAction != null)
            {
                hireAction.StartDate = joiningDate;
                await _employeeActionRepository.UpdateAsync(hireAction);
            }
        }

        // << Update LeaveQuota EntitlmentFrom and DeductionFrom >> and << Update Indemnity StartDate >>
        await _leaveQuotaRealignService.RealignAsync(employeeId, joiningDate);
        await _indemnityQuotaSyncService.AlignToJoiningDateAsync(employeeId, joiningDate);

        // << Update PayrollStatus >>
        await LowerPayrollStatusAsync(employee, previousJoiningDate, joiningDate);
    }

    private static async Task MoveFirstStartDateAsync<TEntity>(IRepository<TEntity> repository, int employeeId, DateTime startDate)
        where TEntity : Abp.Domain.Entities.Entity<int>, IEmployeeDatedRecord
    {
        var first = await repository.GetAll()
            .Where(r => r.EmployeeId == employeeId)
            .OrderBy(r => r.StartDate)
            .ThenBy(r => r.Id)
            .FirstOrDefaultAsync();
        if (first == null)
        {
            return;
        }

        first.StartDate = startDate;
        await repository.UpdateAsync(first);
    }

    /// <summary>
    /// Legacy 1961-1995. A missing status row is created on the joining date; an existing one only ever moves DOWN,
    /// so a joining date moved later than a pending change leaves the pending change in place. Each move that
    /// lowers EarliestMasterDataChange logs the reason, as legacy's <c>SysService.AddRetroReasonLog</c> did.
    /// </summary>
    private async Task LowerPayrollStatusAsync(Employee employee, DateTime previousJoiningDate, DateTime joiningDate)
    {
        var status = await _payrollStatusRepository.GetAll()
            .Where(s => s.EmployeeId == employee.Id)
            .OrderBy(s => s.Id)
            .FirstOrDefaultAsync();

        // Invariant culture: the log line must read the same whatever the saving user's UI culture is.
        var retroReason = string.Format("Joining Date changed from {0} to {1}",
            previousJoiningDate.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture),
            joiningDate.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture));

        if (status == null)
        {
            status = new EmployeePayrollStatus
            {
                TenantId = employee.TenantId,
                EmployeeId = employee.Id,
                EarliestMasterDataChange = joiningDate,
                NextTimeEvaluationFrom = joiningDate,
            };
            await _payrollStatusRepository.InsertAsync(status);
            await LogRetroReasonAsync(employee, joiningDate, retroReason);
            return;
        }

        if (status.EarliestMasterDataChange > joiningDate)
        {
            status.EarliestMasterDataChange = joiningDate;
            await LogRetroReasonAsync(employee, joiningDate, retroReason);
        }

        if (status.NextTimeEvaluationFrom > joiningDate)
        {
            status.NextTimeEvaluationFrom = joiningDate;
        }

        await _payrollStatusRepository.UpdateAsync(status);
    }

    private async Task LogRetroReasonAsync(Employee employee, DateTime retroDate, string reason)
    {
        await _retroReasonLogRepository.InsertAsync(new RetroReasonLog
        {
            TenantId = employee.TenantId,
            EmployeeId = employee.Id,
            ChangedOn = Clock.Now,
            RetroDate = retroDate,
            EntityObjectName = typeof(Employee).FullName,
            EntityObjectId = employee.Id,
            RetroReason = reason,
        });
    }
}
