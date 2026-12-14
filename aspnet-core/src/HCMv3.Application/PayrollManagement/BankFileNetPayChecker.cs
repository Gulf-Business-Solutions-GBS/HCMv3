using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using Abp.Dependency;
using Abp.Domain.Repositories;
using HCMv3.PayrollManagement.BankFiles;
using HCMv3.PayrollManagement.Dto;
using HCMv3.PayrollManagement.Services;
using HCMv3.PersonnelAdministration;
using Microsoft.EntityFrameworkCore;

namespace HCMv3.PayrollManagement;

/// <summary>
/// The "Net Pay Not Calculated" check the live legacy screen runs before it makes a bank file
/// (<c>uscBankFile.ascx.cs:3590-3776</c>, <c>PayrollNetPayService.GetMissingNetPayRegisters</c>): a salary
/// register with no net pay line (wage type 9000) at all means payroll was never finished for that employee, and
/// the file would silently leave them out. A net pay of zero is a calculated net pay and is not reported.
/// </summary>
public class BankFileNetPayChecker : HCMv3ServiceBase, ITransientDependency
{
    private const string NetPayWageTypeCode = "9000";
    private const string DateFormat = "dd/MM/yyyy";

    private readonly IRepository<SalaryRegister> _salaryRegisterRepository;
    private readonly IRepository<SalaryRegisterDetail> _salaryRegisterDetailRepository;
    private readonly IRepository<EmployeeOrgAssignment> _employeeOrgAssignmentRepository;
    private readonly IRepository<PayrollArea> _payrollAreaRepository;
    private readonly IRepository<PayrollControlRecord> _payrollControlRecordRepository;
    private readonly IEmployeePayrollAreaResolver _payrollAreaResolver;

    public BankFileNetPayChecker(
        IRepository<SalaryRegister> salaryRegisterRepository,
        IRepository<SalaryRegisterDetail> salaryRegisterDetailRepository,
        IRepository<EmployeeOrgAssignment> employeeOrgAssignmentRepository,
        IRepository<PayrollArea> payrollAreaRepository,
        IRepository<PayrollControlRecord> payrollControlRecordRepository,
        IEmployeePayrollAreaResolver payrollAreaResolver)
    {
        _salaryRegisterRepository = salaryRegisterRepository;
        _salaryRegisterDetailRepository = salaryRegisterDetailRepository;
        _employeeOrgAssignmentRepository = employeeOrgAssignmentRepository;
        _payrollAreaRepository = payrollAreaRepository;
        _payrollControlRecordRepository = payrollControlRecordRepository;
        _payrollAreaResolver = payrollAreaResolver;
    }

    /// <summary>
    /// The registers of the period with no net pay, by employee code. A register for an EARLIER period processed
    /// in this one (retro) counts too.
    /// </summary>
    /// <param name="payrollAreaId">When chosen, the WHOLE area is checked, whatever the other filters leave out.</param>
    /// <param name="filteredEmployeeIds">The employees the screen's filters leave; used when no area is chosen.</param>
    /// <param name="period">The period's end date.</param>
    /// <param name="payrollRunType">R, O, or anything else for both.</param>
    /// <param name="offCycleCutoff">With both run types, only off-cycle pay on or after this date counts.</param>
    public async Task<List<BankFileMissingNetPayDto>> FindMissingAsync(
        int? payrollAreaId, List<int> filteredEmployeeIds, DateTime period, string payrollRunType, DateTime offCycleCutoff)
    {
        string areaName = null;
        var employeeIds = filteredEmployeeIds;

        if (payrollAreaId.HasValue)
        {
            areaName = await _payrollAreaRepository.GetAll()
                .Where(a => a.Id == payrollAreaId.Value)
                .Select(a => a.Name)
                .FirstOrDefaultAsync();

            employeeIds = areaName == null
                ? new List<int>()
                : await _payrollAreaResolver.GetEmployeeIdsInPayrollAreaAsync(areaName, period);
        }

        var withNetPay = _salaryRegisterDetailRepository.GetAll()
            .Where(d => d.WageType != null && d.WageType.Code == NetPayWageTypeCode);

        var query = _salaryRegisterRepository.GetAll()
            .Where(r => employeeIds.Contains(r.EmployeeId)
                        && r.InPeriod == period
                        && !withNetPay.Any(d => d.SalaryRegisterId == r.Id));

        query = payrollRunType switch
        {
            "R" => query.Where(r => r.PayrollRunType == PayrollRunType.Regular),
            "O" => query.Where(r => r.PayrollRunType == PayrollRunType.OffCycle),
            _ => query.Where(r => r.PayrollRunType == PayrollRunType.Regular
                                  || (r.PayrollRunType == PayrollRunType.OffCycle && r.OffCyclePaymentDate >= offCycleCutoff))
        };

        var registers = await query
            .OrderBy(r => r.Employee.Code).ThenBy(r => r.ForPeriod).ThenBy(r => r.Id)
            .Select(r => new
            {
                r.Id, r.EmployeeId, r.Employee.Code, r.Employee.FullNameEn, r.ForPeriod, r.InPeriod, r.PayrollRunType
            })
            .ToListAsync();

        if (registers.Count == 0)
        {
            return new List<BankFileMissingNetPayDto>();
        }

        var areaByEmployee = areaName == null
            ? await AreaNamesAsync(registers.Select(r => r.EmployeeId).Distinct().ToList(), period)
            : null;

        return registers.Select(r => new BankFileMissingNetPayDto
        {
            RegisterId = r.Id,
            EmployeeId = r.EmployeeId,
            EmployeeCode = r.Code,
            EmployeeName = r.FullNameEn,
            PayrollArea = areaName ?? areaByEmployee.GetValueOrDefault(r.EmployeeId),
            ForPeriod = r.ForPeriod,
            ForPeriodText = r.ForPeriod.ToString(DateFormat, CultureInfo.InvariantCulture),
            InPeriodText = r.InPeriod.ToString(DateFormat, CultureInfo.InvariantCulture),
            IsRetro = r.ForPeriod != r.InPeriod,
            PayrollRunType = r.PayrollRunType
        }).ToList();
    }

    public async Task<BankFileNetPayWarningDto> BuildWarningAsync(
        List<BankFileMissingNetPayDto> missing, int? payrollAreaId, bool canForce, string token)
    {
        return new BankFileNetPayWarningDto
        {
            CanForce = canForce,
            Token = token,
            PayrollAreaText = string.Join(", ",
                missing.Select(r => r.PayrollArea).Where(a => !string.IsNullOrEmpty(a)).Distinct()),
            PayrollStatusText = await StatusTextAsync(missing, payrollAreaId),
            Registers = missing
        };
    }

    /// <summary>
    /// What the user was shown when they chose to force: the run's choices and the registers listed. If either has
    /// changed since, the token no longer matches and the list is shown again (legacy compared the same text).
    /// </summary>
    public static string TokenOf(
        BankFileRunParameters parameters, DateTime startDate, List<BankFileMissingNetPayDto> missing)
    {
        var text = parameters.ToLegacyString() + "|" +
                   startDate.ToString(DateFormat, CultureInfo.InvariantCulture) + "|" +
                   string.Join(",", missing.Select(r => r.RegisterId).OrderBy(id => id));

        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
    }

    /// <summary>
    /// The line a forced run adds to the log, word for word as legacy. English on purpose, like the rest of the
    /// log's parameter text.
    /// </summary>
    public static string ForcedDetailsOf(List<BankFileMissingNetPayDto> missing) =>
        "FORCED GENERATION WITHOUT NET PAY: " + string.Join(" | ", missing.Select(r =>
            $"Employee {r.EmployeeCode}; For Period {r.ForPeriodText}; In Period {r.InPeriodText}; " +
            $"{(r.IsRetro ? "Retro" : "Main")}; {r.PayrollRunType}; Register {r.RegisterId}"));

    private async Task<string> StatusTextAsync(List<BankFileMissingNetPayDto> missing, int? payrollAreaId)
    {
        List<int> areaIds;
        if (payrollAreaId.HasValue)
        {
            areaIds = new List<int> { payrollAreaId.Value };
        }
        else
        {
            var names = missing.Select(r => r.PayrollArea).Where(a => a != null).Distinct().ToList();
            areaIds = await _payrollAreaRepository.GetAll()
                .Where(a => names.Contains(a.Name))
                .Select(a => a.Id)
                .ToListAsync();
        }

        var records = await _payrollControlRecordRepository.GetAll()
            .Where(r => areaIds.Contains(r.PayrollAreaId))
            .OrderBy(r => r.Id)
            .ToListAsync();

        return string.Join(", ", records
            .Select(r => PayrollRunSetupAppService.BuildPeriodStatusText(
                r, PayrollRunSetupAppService.GetPeriodStatus(r), (key, month) => L(key, month)))
            .Where(t => !string.IsNullOrEmpty(t))
            .Distinct());
    }

    private async Task<Dictionary<int, string>> AreaNamesAsync(List<int> employeeIds, DateTime period)
    {
        var areaNames = await _payrollAreaRepository.GetAll().ToDictionaryAsync(a => a.Id, a => a.Name);

        var result = (await _employeeOrgAssignmentRepository.GetAll()
                .Where(a => employeeIds.Contains(a.EmployeeId) && a.PayrollAreaId != null
                            && a.StartDate <= period && a.EndDate >= period)
                .Select(a => new { a.EmployeeId, a.PayrollAreaId })
                .ToListAsync())
            .GroupBy(a => a.EmployeeId)
            .ToDictionary(g => g.Key, g => areaNames.GetValueOrDefault(g.First().PayrollAreaId.Value));

        // Assignments made before they carried an area of their own take their org unit's.
        foreach (var employeeId in employeeIds.Where(id => !result.ContainsKey(id)).ToList())
        {
            result[employeeId] = (await _payrollAreaResolver.GetEmployeePayrollAreaAsync(employeeId, period))?.Name;
        }

        return result;
    }
}
