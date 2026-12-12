using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using HCMv3.PersonnelAdministration;

namespace HCMv3.PayrollManagement.Services;

/// <summary>
/// Employee-selection half of <see cref="PayrollEngineService"/> -- the port of legacy
/// <c>HCM10.PayrollEngine/Program.GetEmployeeList</c> (legacy <c>Program.cs</c> lines 5346-5373) and of the
/// <c>enableTimeEngineAutorun == true</c> selection branches inside <c>CreateSalaryRegister</c>
/// (legacy lines 418-536).
/// </summary>
public partial class PayrollEngineService
{
    /// <summary>
    /// Legacy <c>CreateSalaryRegister</c>'s "Get Employee List" region (legacy lines 418-536). Two top-level
    /// branches, selected by <c>enableTimeEngineAutorun</c>, exactly as legacy.
    /// </summary>
    private async Task<List<Employee>> GetEmployeeListAsync(
        PayrollEngineRunInput input,
        DateTime payInDate,
        PayrollEngineSettings settings)
    {
        var employees = await SelectEmployeesAsync(input, payInDate, settings);

        return ExcludeProcessedEndOfService(input, employees, payInDate);
    }

    /// <summary>
    /// A simulation's employees: the plain legacy list. Legacy <c>SimulationPayrollHelper</c> lines 440-450 then
    /// narrows a REGULAR simulation as a live run is narrowed: active or still in service this month, and not
    /// already settled by End Of Service.
    /// </summary>
    private async Task<List<Employee>> GetSimulationEmployeeListAsync(PayrollEngineRunInput input, DateTime payInDate)
    {
        var employees = await GetEmployeeListLegacyAsync(
            input.PayrollAreaName,
            input.EmployeeCodes,
            payInDate,
            filterNamedEmployeesByStatus: input.PayrollRunType == PayrollRunType.Regular);

        return ExcludeProcessedEndOfService(input, employees, payInDate);
    }

    /// <summary>
    /// Legacy <c>CreateSalaryRegister</c> (LHRMS c195da547): a REGULAR run leaves out everyone already settled by
    /// an End Of Service off-cycle this month, otherwise the final month would be paid twice.
    /// </summary>
    private List<Employee> ExcludeProcessedEndOfService(
        PayrollEngineRunInput input,
        List<Employee> employees,
        DateTime payInDate)
    {
        if (input.PayrollRunType != PayrollRunType.Regular || employees.Count == 0)
        {
            return employees;
        }

        var settledIds = PayrollSeparationRules.GetEmployeeIdsWithProcessedEndOfService(
            _salaryRegisterRepository,
            _payrollReasonTypeRepository,
            EmployeeRejoinRepository,
            employees.Select(e => e.Id).ToList(),
            payInDate);

        return settledIds.Count == 0
            ? employees
            : employees.Where(e => !settledIds.Contains(e.Id)).ToList();
    }

    private async Task<List<Employee>> SelectEmployeesAsync(
        PayrollEngineRunInput input,
        DateTime payInDate,
        PayrollEngineSettings settings)
    {
        if (!settings.EnableTimeEngineAutorun)
        {
            // A LIVE run: legacy Program.GetEmployeeList (lines 5456-5464) filters named employees to the
            // active or still-separating ones. See GetSimulationEmployeeListAsync for a simulation.
            return await GetEmployeeListLegacyAsync(
                input.PayrollAreaName, input.EmployeeCodes, payInDate, filterNamedEmployeesByStatus: true);
        }

        if (input.PayrollRunType == PayrollRunType.Regular)
        {
            return await GetRegularAutorunEmployeeListAsync(input, payInDate);
        }

        return await GetOffCycleAutorunEmployeeListAsync(input, payInDate, settings);
    }

    /// <summary>
    /// Legacy <c>Program.GetEmployeeList</c> (lines 5346-5373), preserved warts and all:
    /// <list type="bullet">
    /// <item><description>When the payroll area is BLANK legacy returns the seed list
    /// <c>Employee.Where(x =&gt; x.Code == "")</c> -- i.e. effectively EMPTY -- regardless of the employee
    /// codes. Preserved: a run with no payroll area processes nobody.</description></item>
    /// <item><description>When an employee-code list IS supplied, legacy drops the payroll-area and the
    /// date-window filters (lines 5456-5464). On a LIVE run it keeps a status filter: the employee must be
    /// <c>Active</c> OR have a non-revoked separation whose <c>LastDayInService</c> falls on or after the 1st of
    /// the pay-in month (<c>payrollMonthStart</c>, line 5439) -- so an employee leaving this month can still be
    /// run by name, but one who left earlier cannot. An OFF-CYCLE simulation (<c>SimulationPayrollHelper.GetEmployeeList</c>
    /// lines 4500-4505) has NO such filter on the named branch; <paramref name="filterNamedEmployeesByStatus"/>
    /// selects which.</description></item>
    /// <item><description>The no-code branch orders by <c>Employee.Code</c> (line 5359), while the autorun
    /// branches order by <c>Employee.Oid</c> (lines 436/532). That inconsistency is legacy's.</description></item>
    /// </list>
    /// </summary>
    private Task<List<Employee>> GetEmployeeListLegacyAsync(
        string payrollAreaName,
        string employeeCodes,
        DateTime dayDate,
        bool filterNamedEmployeesByStatus = false)
    {
        if (string.IsNullOrWhiteSpace(payrollAreaName))
        {
            return Task.FromResult(new List<Employee>());
        }

        if (!string.IsNullOrWhiteSpace(employeeCodes))
        {
            var codes = SplitEmployeeCodes(employeeCodes);
            var named = _employeeRepository.GetAll().Where(r => codes.Contains(r.Code));

            if (filterNamedEmployeesByStatus)
            {
                // Legacy Program.cs line 5439 and 5459-5462:
                //   r.Status == Active || r.Separation.Any(s => s.RevokeDate == null && s.LastDayInService >= payrollMonthStart)
                var payrollMonthStart = new DateTime(dayDate.Year, dayDate.Month, 1);
                var separations = _employeeSeparationRepository.GetAll();

                named = named.Where(r => r.Status == EmployeeStatus.Active
                                         || separations.Any(s => s.EmployeeId == r.Id
                                                                 && s.RevokeDate == null
                                                                 && s.LastDayInService >= payrollMonthStart));
            }

            return Task.FromResult(named.Distinct().ToList());
        }

        return GetEmployeesInServiceInPayrollAreaAsync(payrollAreaName, dayDate, orderByCode: true);
    }

    /// <summary>Legacy lines 428-450 (autorun + Regular).</summary>
    private async Task<List<Employee>> GetRegularAutorunEmployeeListAsync(PayrollEngineRunInput input, DateTime payInDate)
    {
        var employees = await GetEmployeesInServiceInPayrollAreaAsync(input.PayrollAreaName, payInDate, orderByCode: false);

        if (!string.IsNullOrWhiteSpace(input.EmployeeCodes))
        {
            var codes = SplitEmployeeCodes(input.EmployeeCodes);
            employees = employees.Where(r => codes.Contains(r.Code)).ToList();
        }

        return employees;
    }

    /// <summary>
    /// Legacy lines 454-533 (autorun + OffCycle): the candidate set is driven by the OFF-CYCLE REASON, not by
    /// the payroll area alone.
    ///
    /// <para>Legacy narrows <c>payEndDate</c> to today when
    /// <c>ManagePayrollSettings.RunOffCycleForFutureDate</c> is false (lines 460-461) -- preserved.</para>
    ///
    /// <para>An unrecognised off-cycle reason leaves legacy's <c>dtEmployee</c> NULL and legacy then
    /// NullReferences at line 529/532. This port returns an empty list instead; the run simply processes
    /// nobody. That is the only behavioural change on this path and it is strictly safer.</para>
    /// </summary>
    private async Task<List<Employee>> GetOffCycleAutorunEmployeeListAsync(
        PayrollEngineRunInput input,
        DateTime payInDate,
        PayrollEngineSettings settings)
    {
        var payStartDate = new DateTime(payInDate.Year, payInDate.Month, 1, 0, 0, 0);
        var payEndDate = payInDate;

        if (!settings.RunOffCycleForFutureDate && payEndDate > Abp.Timing.Clock.Now.Date)
        {
            payEndDate = Abp.Timing.Clock.Now.Date;
        }

        var employeeIdsInArea = await _payrollAreaResolver.GetEmployeeIdsInPayrollAreaAsync(input.PayrollAreaName, payInDate);
        if (!employeeIdsInArea.Any())
        {
            return new List<Employee>();
        }

        var candidateIds = new List<int>();

        if (input.OffCycleReason == PayrollOffCycleReasons.AdvanceLeave)
        {
            // Legacy lines 465-489: advance-leave absences UNION advance-paid annual-leave encashments.
            candidateIds.AddRange(_employeeAbsenceRepository.GetAll()
                .Where(r => r.AbsenceType.IsPaid
                            && r.LeavePaymentType == LeavePaymentType.PayInAdvance
                            && r.PaymentDate >= payStartDate
                            && r.PaymentDate <= payEndDate
                            && r.Employee.Status == EmployeeStatus.Active
                            && employeeIdsInArea.Contains(r.EmployeeId))
                .Select(r => r.EmployeeId)
                .ToList());

            candidateIds.AddRange(GetAdvancePaidEncashmentEmployeeIds(payStartDate, payEndDate, employeeIdsInArea, requireActive: true));
        }
        else if (input.OffCycleReason == PayrollOffCycleReasons.EndOfService)
        {
            // Legacy lines 494-504. NOTE legacy does NOT apply Status == Active here (an exiting employee is
            // typically already inactive). Preserved.
            var fnfEmployeeIds = _employeeFnFPaymentRepository.GetAll()
                .Where(r => r.CompensationDate >= payStartDate
                            && r.CompensationDate <= payEndDate
                            && employeeIdsInArea.Contains(r.EmployeeId))
                .Select(r => r.EmployeeId)
                .Distinct()
                .ToList();

            // Legacy lines 505-506: only employees whose separation is still CURRENT -- not revoked, and not
            // superseded by a later rejoin (EmployeeSeparation.GetEmployeeOidsWithCurrentSeparation).
            var eligibleIds = GetEmployeeIdsWithCurrentSeparation(fnfEmployeeIds);
            candidateIds.AddRange(fnfEmployeeIds.Where(id => eligibleIds.Contains(id)));
        }
        else if (input.OffCycleReason == PayrollOffCycleReasons.LeaveEncashment)
        {
            // Legacy lines 509-523.
            candidateIds.AddRange(GetAdvancePaidEncashmentEmployeeIds(payStartDate, payEndDate, employeeIdsInArea, requireActive: true));
        }

        var distinctIds = candidateIds.Distinct().ToList();
        if (!distinctIds.Any())
        {
            return new List<Employee>();
        }

        var employees = _employeeRepository.GetAll().Where(r => distinctIds.Contains(r.Id)).ToList();

        // Legacy lines 526-532.
        if (!string.IsNullOrWhiteSpace(input.EmployeeCodes))
        {
            var codes = SplitEmployeeCodes(input.EmployeeCodes);
            employees = employees.Where(r => codes.Contains(r.Code)).ToList();
        }

        return employees.OrderBy(r => r.Id).ToList();
    }

    /// <summary>
    /// Rejoin records, for <see cref="GetEmployeeIdsWithCurrentSeparation"/>. PROPERTY-injected (ABP's container
    /// fills public settable properties) rather than a constructor parameter, so the many tests that build this
    /// service by hand keep compiling. When it is not set, no rejoin is seen and every non-revoked separation
    /// counts as current.
    /// </summary>
    public Abp.Domain.Repositories.IRepository<EmployeeRejoin> EmployeeRejoinRepository { get; set; }

    /// <summary>
    /// Legacy <c>HCM10.Module EmployeeSeparation.GetEmployeeOidsWithCurrentSeparation</c> (lines 730-758): of
    /// <paramref name="employeeIds"/>, those with a NON-REVOKED separation that is not superseded by a rejoin --
    /// i.e. with no rejoin at all, or whose latest rejoin starts on or before that separation's
    /// <c>SubmissionDate</c>. Legacy's <c>EmployeeRejoin.StartDate</c> is this port's
    /// <see cref="EmployeeRejoin.RejoinDate"/>.
    /// </summary>
    private HashSet<int> GetEmployeeIdsWithCurrentSeparation(List<int> employeeIds)
    {
        return PayrollSeparationRules.GetEmployeeIdsWithCurrentSeparation(
            _employeeSeparationRepository, EmployeeRejoinRepository, employeeIds);
    }

    /// <summary>
    /// The <c>EmployeeAbsAdjustment</c> predicate legacy repeats verbatim at lines 477-486 and 511-520:
    /// annual leave (by <c>AbsenceType.Code == "1"</c> OR <c>QuotaType.AnnualLeave</c> -- legacy's OR, both
    /// arms kept), Encashment/Fractional adjustment, paid in advance, effective inside the period.
    /// </summary>
    private List<int> GetAdvancePaidEncashmentEmployeeIds(
        DateTime payStartDate,
        DateTime payEndDate,
        List<int> employeeIdsInArea,
        bool requireActive)
    {
        return _employeeAbsAdjustmentRepository.GetAll()
            .Where(r => (r.AbsenceType.Code == "1" || r.AbsenceType.QuotaType == QuotaType.AnnualLeave)
                        && r.EffectiveDate >= payStartDate
                        && r.EffectiveDate <= payEndDate
                        && (r.AdjustmentType == AdjustmentType.Encashment || r.AdjustmentType == AdjustmentType.Fractional)
                        && r.AdjustmentPaymentType == AdjustmentPaymentType.PayInAdvance
                        && (!requireActive || r.Employee.Status == EmployeeStatus.Active)
                        && employeeIdsInArea.Contains(r.EmployeeId))
            .Select(r => r.EmployeeId)
            .ToList();
    }

    /// <summary>
    /// Legacy's <c>EmployeeOrgAssignment.Where(... &amp;&amp; r.PayrollArea.Name == payrollArea)</c>
    /// selection, routed through <see cref="IEmployeePayrollAreaResolver"/> because this port's
    /// <see cref="EmployeeOrgAssignment"/> carries no <c>PayrollAreaId</c> FK -- see that interface for the
    /// substitute lookup and its two documented deltas.
    ///
    /// <para>Active employees, plus inactive ones whose last day in service falls in this month or later
    /// (LHRMS 62bf08847): a leaver's final month is still paid by the area-wide run.</para>
    /// </summary>
    private async Task<List<Employee>> GetEmployeesInServiceInPayrollAreaAsync(string payrollAreaName, DateTime asOnDate, bool orderByCode)
    {
        var employeeIds = await _payrollAreaResolver.GetEmployeeIdsInPayrollAreaAsync(payrollAreaName, asOnDate);
        if (!employeeIds.Any())
        {
            return new List<Employee>();
        }

        var leaverIds = PayrollSeparationRules
            .GetEmployeeIdsInServiceDuring(_employeeSeparationRepository, employeeIds, asOnDate)
            .ToList();

        var query = _employeeRepository.GetAll()
            .Where(r => employeeIds.Contains(r.Id)
                        && (r.Status == EmployeeStatus.Active || leaverIds.Contains(r.Id)));

        return orderByCode
            ? query.OrderBy(r => r.Code).ToList()
            : query.OrderBy(r => r.Id).ToList();
    }

    /// <summary>
    /// Legacy <c>CreateSalaryRegister</c>'s "Check if Employee Not in profile, Not in payroll area, not active"
    /// region (Program.cs lines 1492-1576). For each requested code that is NOT in the selected list, one FAILED
    /// <see cref="PayrollLog"/> row (<c>NoOfEmployee = 0</c>, legacy line 1567) explaining why -- written to the
    /// same places as a per-employee failure (PayrollLog, the run's progress grid, the in-memory result) so it
    /// shows on the run screen.
    ///
    /// <para>One deviation, for consistency with this port's selection: legacy splits the codes WITHOUT trimming
    /// (line 1497) while its own selection used the same untrimmed codes; this port's selection trims
    /// (<see cref="SplitEmployeeCodes"/>), so the codes are compared trimmed here too -- otherwise an employee who
    /// WAS processed from "E1, E2" would be reported as not found.</para>
    /// </summary>
    private async Task LogUnprocessedEmployeeCodesAsync(
        PayrollEngineRunInput input,
        List<Employee> selectedEmployees,
        EmployeeLoopState loop,
        PayrollEngineRunResult result)
    {
        if (string.IsNullOrWhiteSpace(input.EmployeeCodes))
        {
            return;
        }

        // Legacy lines 1498-1499: compared against the SELECTED list, not the processed one.
        var selectedCodes = selectedEmployees.Select(r => r.Code).ToList();
        var notInList = SplitEmployeeCodes(input.EmployeeCodes).Where(code => !selectedCodes.Contains(code)).ToList();

        if (!notInList.Any())
        {
            return;
        }

        // Not legacy (it had no progress grid): grow the run's total so its counters stay consistent with the
        // extra failed rows recorded below.
        await ProgressWriter.SetTotalEmployeesAsync(loop.EngineRunId, selectedEmployees.Count + notInList.Count);

        foreach (var code in notInList)
        {
            var startedAt = Abp.Timing.Clock.Now;
            var stopwatch = System.Diagnostics.Stopwatch.StartNew();

            // Legacy line 1507.
            var employee = _employeeRepository.GetAll().FirstOrDefault(r => r.Code == code);
            var message = await DescribeUnprocessedEmployeeCodeAsync(input, code, employee, loop.PayInDate);

            stopwatch.Stop();

            // Legacy lines 1562-1570: failed status, NoOfEmployee = 0.
            await AddPayrollLogAsync(employee?.Id, loop.PayInDate, message, 1, 0);

            loop.SequenceNo = loop.SequenceNo + 1;
            await ProgressWriter.RecordEmployeeAsync(new HCMv3.EngineRuns.Services.EngineRunEmployeeProgress
            {
                EngineRunId = loop.EngineRunId,
                SequenceNo = loop.SequenceNo,
                EmployeeId = employee?.Id,
                EmployeeCode = code,
                EmployeeName = employee?.FullNameEn,
                Succeeded = false,
                Message = message,
                StartedAt = startedAt,
                CompletedAt = Abp.Timing.Clock.Now,
                ElapsedMilliseconds = (int)Math.Min(stopwatch.ElapsedMilliseconds, int.MaxValue)
            });

            result.EmployeeResults.Add(new PayrollEmployeeRunResult
            {
                EmployeeId = employee?.Id ?? 0,
                EmployeeCode = code,
                Succeeded = false,
                Message = message
            });
        }
    }

    /// <summary>The message decision tree of legacy Program.cs lines 1505-1559, verbatim.</summary>
    private async Task<string> DescribeUnprocessedEmployeeCodeAsync(
        PayrollEngineRunInput input,
        string code,
        Employee employee,
        DateTime payInDate)
    {
        // Legacy lines 1508-1511.
        if (employee == null)
        {
            return "Employee code : '" + code + "' not found in employee profile.";
        }

        // Legacy lines 1515-1517: the org assignment covering payInDate that carries a payroll area. This port
        // reads the payroll area through IEmployeePayrollAreaResolver (see GetEmployeesInServiceInPayrollAreaAsync).
        var payrollArea = await _payrollAreaResolver.GetEmployeePayrollAreaAsync(employee.Id, payInDate);

        // Legacy lines 1519-1522.
        if (payrollArea == null)
        {
            return "Employee is not in any payroll area. Check OrgAssignment in employee profile.";
        }

        // Legacy lines 1526-1529.
        if (payrollArea.Name != input.PayrollAreaName)
        {
            return "Employee is in payroll area : " + payrollArea.Name + " .Please select correct payroll area.";
        }

        var isEndOfServiceOffCycle = input.PayrollRunType == PayrollRunType.OffCycle
                                     && input.OffCycleReason == PayrollOffCycleReasons.EndOfService;

        // Legacy lines 1533-1546: Regular, or OffCycle that is not End Of Service.
        if (input.PayrollRunType == PayrollRunType.Regular
            || (input.PayrollRunType == PayrollRunType.OffCycle && !isEndOfServiceOffCycle))
        {
            if (employee.Status == EmployeeStatus.Inactive)
            {
                return "Employee is inactive.";
            }

            if (employee.Status == EmployeeStatus.Active && input.PayrollRunType == PayrollRunType.OffCycle)
            {
                return "Off Cycle transaction not found for : '" + input.OffCycleReason + "' for selected period.";
            }

            return "Payroll process ended with some errors.";
        }

        // Legacy lines 1549-1552.
        if (isEndOfServiceOffCycle)
        {
            return "Fnf transaction not found for : '" + input.OffCycleReason + "' for selected period.";
        }

        // Legacy lines 1553-1554.
        return "Payroll process ended with some errors.";
    }

    /// <summary>Legacy <c>Program.GetEmpCodeList</c> (lines 5374-5383): split on ',' and Trim each entry.</summary>
    private static List<string> SplitEmployeeCodes(string employeeCodes)
    {
        return employeeCodes.Split(',').Select(s => s.Trim()).Where(s => s.Length > 0).ToList();
    }
}
