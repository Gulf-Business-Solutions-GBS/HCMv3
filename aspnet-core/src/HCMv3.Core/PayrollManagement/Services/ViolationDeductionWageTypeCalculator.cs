using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Abp.Dependency;
using Abp.Domain.Repositories;
using HCMv3.GeneralMasterInfo;
using HCMv3.PersonnelAdministration;
using HCMv3.PersonnelAdministration.Services;
using HCMv3.TimeManagement;
using HCMv3.Workflow;

namespace HCMv3.PayrollManagement.Services;

/// <summary>
/// <b>Violation Deduction.</b> Port of legacy <c>HCM10.PayrollEngine/EmployeeCalculatedPayService.cs</c>
/// lines 44-56 (the dispatch region), 2005-2083 (<c>GetViolationDeduction</c>) and 2084-2158
/// (<c>CalculateViolationDays</c>). The simulation copy -- dispatch at lines 4271-4280,
/// <c>GetViolationDeduction_Simu</c> at 5523-5595 and <c>CalculateViolationDays_Simu</c> at 5596-5670 -- is the
/// same body against the simulation register (it omits only the SysCreator/SysCreatedOn stamp); it is not
/// ported separately: <see cref="PayrollRegisterRef.Target"/> sends the line to the simulation register, and
/// this rule writes nothing else, so <see cref="PayrollSimulationScope"/> needs no branch here.
/// <c>GetViolationDeduction2</c>/<c>CalculateViolationDays2</c> (lines 2159-2266) and their <c>_Simu2</c>
/// twins are dead code (never called) and are NOT ported.
///
/// <para><b>No fixed wage code.</b> Dispatched by master table -- see
/// <see cref="IMasterDataDispatchedWageTypeCalculator"/>. Legacy loads every <see cref="DisciplinaryType"/>
/// with a wage type (<c>Program.cs</c> line 2727, <c>Where(r =&gt; r.WageType != null)</c>), adds their wage
/// types to <c>wtCalculatedWageList</c> (<c>Program.cs</c> line 2757) and re-matches them per wage type at
/// <c>EmployeeCalculatedPayService.cs</c> line 45.</para>
///
/// <para><b>Gates.</b> Legacy line 48 applies ONLY the generic <c>IsOnHold</c> earnings/deductions hold, which
/// <see cref="WageTypeCalculatorResolver"/> already applies -- no specific <c>onHold_*</c> flag is tested, so
/// this rule tests none. Legacy line 50 is the two-arm run-type gate
/// <see cref="PayrollRunGates.AllowEndOfServiceOnly"/>: Regular, or OffCycle for End Of Service. Advance
/// Leave and Leave Encashment off-cycles deduct nothing, whatever the wage type's <c>IncludeInAdvancePay</c>.</para>
///
/// <para><b>Legacy -&gt; port field map.</b></para>
/// <list type="table">
/// <item><term><c>Program.DisciplinaryTypeList ... r.WageType.Oid == currWageType.Oid</c> (lines 45, 2094)</term>
/// <description><see cref="DisciplinaryType.WageTypeId"/> == <c>context.WageType.Id</c>. ALL matching types,
/// not just the first (line 2094 has no FirstOrDefault).</description></item>
/// <item><term><c>Program.empDisciplinaryList</c> (<c>Program.cs</c> lines 1891-1894)</term>
/// <description><see cref="EmployeeDisciplinary"/> rows of <c>context.EmployeeId</c>.</description></item>
/// <item><term><c>r.DisciplinaryDate</c></term><description><see cref="EmployeeDisciplinary.DisciplinaryDate"/></description></item>
/// <item><term><c>r.DisciplinaryType.Oid</c></term><description><see cref="EmployeeDisciplinary.DisciplinaryTypeId"/></description></item>
/// <item><term><c>r.ViolationDeductionType</c> (legacy non-persistent getter,
/// <c>EmployeeDisciplinary.cs</c> lines 249-275)</term>
/// <description>NOT STORED in either system (migration
/// <c>20261205090400_Dropped_EmployeeDisciplinary_DisciplinaryDeductionTypeId</c>). Worked out through
/// <see cref="IDisciplinaryEscalationService.ResolvePenaltiesAsync"/>, which returns the
/// <see cref="DisciplinaryPenalty.DisciplinaryDeductionTypeId"/> -- the same service every screen and report
/// uses, so payroll cannot deduct a penalty the employee's record does not show.</description></item>
/// <item><term><c>ViolationDeductionType.DisciplinaryDeductionUnit</c> / <c>.DeductionValue</c></term>
/// <description><see cref="DisciplinaryDeductionType.DisciplinaryDeductionUnit"/> /
/// <see cref="DisciplinaryDeductionType.DeductionValue"/></description></item>
/// <item><term><c>TimeRegister.PlannedWorkingMins</c> by <c>Employee</c> + <c>DayDate</c> (line 2128)</term>
/// <description><see cref="TimeRegister.PlannedWorkingMins"/> by <see cref="TimeRegister.EmployeeId"/> +
/// <see cref="TimeRegister.DayDate"/>, read from the table directly as legacy's <c>objectSpace</c> query
/// does.</description></item>
/// <item><term><c>Program.WageTypeList ... IncludeInDisciplinary</c> (line 2023; list unfiltered,
/// <c>Program.cs</c> line 2722)</term><description><see cref="WageType.IncludeInDisciplinary"/></description></item>
/// <item><term><c>salaryRegister.SalaryRegisterDetail ... .Rate</c> (line 2024)</term>
/// <description><see cref="PayrollRegisterLine.Rate"/> via <see cref="IPayrollRegisterStore.GetLinesAsync"/></description></item>
/// <item><term>wage type <c>"4008"</c> line's <c>Number</c> (line 2036)</term>
/// <description><see cref="IPayrollRegisterStore.GetLineAsync"/> for "4008", <see cref="PayrollRegisterLine.Number"/></description></item>
/// <item><term><c>currWageType.BillingMethod</c> / <c>.FixedDays</c></term>
/// <description><see cref="WageType.BillingMethod"/> / <see cref="WageType.FixedDays"/></description></item>
/// <item><term><c>SalaryRegisterDetail.Rate/Number/Amount/IsSystemGenerated</c> (lines 2065-2068)</term>
/// <description><see cref="PayrollRegisterLine"/> Rate/Number/Amount; the store stamps IsSystemGenerated.
/// <c>SysCreator</c>/<c>SysCreatedOn</c> (2071-2072) are ABP auditing.</description></item>
/// </list>
///
/// <para><b>Legacy formula</b> (lines 2010-2067), with <c>payStartDate = 1st of payDate's month</c> and
/// <c>payEndDate = payDate</c>:</para>
/// <code>
/// days    = Σ DeductionValue (unit Days) + Σ DeductionValue / (PlannedWorkingMins/60) (unit Hours; 0 when no planned minutes)
/// fixed   = Σ DeductionValue (unit FixedAmount)
/// percent = Σ DeductionValue (unit Percentage)
/// rate    = Σ register Rate of lines whose wage type IncludeInDisciplinary
/// basis   = CalendarDays: days in month | WorkingDays: days in month - 4008.Number | FixedDays: WageType.FixedDays | otherwise 0
/// amount  = (days != 0 ? rate / basis * days : 0) + fixed + (percent != 0 ? rate * percent / 100 : 0)
/// line    = Rate: rate, Number: days, Amount: amount   (written only when amount != 0)
/// </code>
///
/// <para><b>Legacy behaviour kept as-is (each pinned by a <c>Legacy_...</c> test):</b></para>
/// <list type="bullet">
/// <item><description>The line is OVERWRITTEN (Rate, Number and Amount all assigned, lines 2065-2067), not
/// added to. When the amount is 0 nothing is written and an existing line is left alone -- no
/// "zero means delete" here.</description></item>
/// <item><description>Hours are converted with the planned minutes of the violation's own day; a violation on
/// a day with no time-register row (or 0 planned minutes) deducts nothing (line 2134-2136).</description></item>
/// <item><description>The day lookup is an exact equality of <c>DayDate</c> and <c>DisciplinaryDate</c>
/// (line 2130).</description></item>
/// <item><description>The window is ALSO capped at <see cref="PayrollCalculationContext.OffCycleEndDate"/>,
/// because legacy's preloaded <c>empDisciplinaryList</c> is (<c>Program.cs</c> lines 1891-1894). On a regular
/// run that is the pay-in date and changes nothing; on an End Of Service run it is the later of the
/// compensation date and the last day in service, so violations dated after it are not deducted.</description></item>
/// <item><description>No rounding.</description></item>
/// <item><description>No 2005 Advance Payment Ded posting (legacy <c>GetViolationDeduction</c> has none) and no
/// write-back to the disciplinary record: legacy marks nothing as deducted, so a re-run deducts the same
/// violations again (by overwriting the line, so it does not double up).</description></item>
/// </list>
///
/// <para><b>One deliberate difference in FORM, not outcome.</b> When a Days or Hours penalty is due but the
/// salary basis is 0 (BillingMethod <c>FixedAmountPerMonth</c>, a <c>FixedDays</c> of 0, or a 4008 line equal
/// to the month's days), legacy divides by zero and gets Infinity/NaN, which it cannot store: the save fails
/// and the employee's calculation errors out. This rule throws a readable
/// <see cref="InvalidOperationException"/> at that point instead, so the employee fails the same way with a
/// message that says why.</para>
///
/// <para><b>Approval.</b> A legacy <c>EmployeeDisciplinary</c> only existed once its request was approved and
/// copied across. Here the request and the record are one row, so the equivalent is the <c>ApprovedOnly</c>
/// rule (status null, Approved or Closed), spelled out in the query as well as applied by the global filter --
/// the same convention as <see cref="TravelPerDiemPayWageTypeCalculator"/>.</para>
/// </summary>
public class ViolationDeductionWageTypeCalculator
    : HCMv3DomainServiceBase, IMasterDataDispatchedWageTypeCalculator, ITransientDependency
{
    /// <summary>Legacy's literal "4008" (Weekly Off Days), line 2036.</summary>
    public const string WeeklyOffWageCode = "4008";

    private readonly IPayrollRegisterStore _registerStore;
    private readonly IDisciplinaryEscalationService _disciplinaryEscalationService;
    private readonly IRepository<DisciplinaryType> _disciplinaryTypeRepository;
    private readonly IRepository<DisciplinaryDeductionType> _disciplinaryDeductionTypeRepository;
    private readonly IRepository<EmployeeDisciplinary> _employeeDisciplinaryRepository;
    private readonly IRepository<WageType> _wageTypeRepository;
    private readonly IRepository<TimeRegister> _timeRegisterRepository;

    public ViolationDeductionWageTypeCalculator(
        IPayrollRegisterStore registerStore,
        IDisciplinaryEscalationService disciplinaryEscalationService,
        IRepository<DisciplinaryType> disciplinaryTypeRepository,
        IRepository<DisciplinaryDeductionType> disciplinaryDeductionTypeRepository,
        IRepository<EmployeeDisciplinary> employeeDisciplinaryRepository,
        IRepository<WageType> wageTypeRepository,
        IRepository<TimeRegister> timeRegisterRepository)
    {
        _registerStore = registerStore;
        _disciplinaryEscalationService = disciplinaryEscalationService;
        _disciplinaryTypeRepository = disciplinaryTypeRepository;
        _disciplinaryDeductionTypeRepository = disciplinaryDeductionTypeRepository;
        _employeeDisciplinaryRepository = employeeDisciplinaryRepository;
        _wageTypeRepository = wageTypeRepository;
        _timeRegisterRepository = timeRegisterRepository;
    }

    /// <summary>Always <c>null</c>: dispatched by <see cref="DisciplinaryType.WageTypeId"/>, never by code.</summary>
    public string WageCode => null;

    /// <inheritdoc/>
    public bool ClaimsWageType(int wageTypeId)
    {
        // Legacy Program.cs line 2727 (`Where(r => r.WageType != null)`) + line 2757 + line 45.
        return _disciplinaryTypeRepository.GetAll().Any(t => t.WageTypeId == wageTypeId);
    }

    /// <inheritdoc/>
    public async Task CalculateAsync(PayrollCalculationContext context)
    {
        // Legacy line 48 (IsOnHold) is applied by WageTypeCalculatorResolver; legacy tests no other hold here.

        // Legacy line 50.
        if (!PayrollRunGates.AllowEndOfServiceOnly(context))
        {
            return;
        }

        // Legacy lines 2010-2011.
        var payStartDate = PayrollRunGates.MonthStart(context.PayDate);
        var payEndDate = context.PayDate;

        // Legacy line 2014.
        var violation = await CalculateViolationDaysAsync(context, payStartDate, payEndDate);

        // Legacy line 2020.
        if (violation.Days == 0 && violation.FixedAmount == 0 && violation.Percentage == 0)
        {
            return;
        }

        // Legacy lines 2023-2024: Σ Rate of the register lines whose wage type is IncludeInDisciplinary.
        var includeInDiscWageTypeIds = _wageTypeRepository.GetAll()
            .Where(w => w.IncludeInDisciplinary)
            .Select(w => w.Id)
            .ToList();

        var lines = await _registerStore.GetLinesAsync(context.Register) ?? new List<PayrollRegisterLine>();
        var totalBasicPay = lines
            .Where(l => includeInDiscWageTypeIds.Contains(l.WageTypeId))
            .Sum(l => l.Rate);

        // Legacy lines 2029-2042.
        var salaryBasisDays = await GetSalaryBasisDaysAsync(context);

        // Legacy lines 2045-2053.
        double amount = 0;

        if (violation.Days != 0)
        {
            if (salaryBasisDays == 0)
            {
                // See class remarks: legacy reaches Infinity/NaN here and fails to save it.
                throw new InvalidOperationException(string.Format(
                    "Violation Deduction for wage type '{0}' needs a salary basis of days, but it is 0 for {1:yyyy-MM} "
                    + "(BillingMethod {2}). Set the wage type's BillingMethod to calendar, working or fixed days.",
                    context.WageType.Code,
                    context.PayDate,
                    context.WageType.BillingMethod));
            }

            amount = amount + ((totalBasicPay / salaryBasisDays) * violation.Days);
        }

        if (violation.FixedAmount != 0)
        {
            amount = amount + violation.FixedAmount;
        }

        if (violation.Percentage != 0)
        {
            amount = amount + ((totalBasicPay * violation.Percentage) / 100);
        }

        // Legacy line 2056: nothing written (and nothing deleted) when the amount is 0.
        if (amount == 0)
        {
            return;
        }

        // Legacy lines 2058-2075: find-or-create the line and OVERWRITE Rate, Number and Amount.
        var existing = await _registerStore.GetLineByWageTypeIdAsync(context.Register, context.WageType.Id);

        await _registerStore.SaveLineAsync(
            context.Register,
            new PayrollRegisterLine
            {
                Id = existing?.Id ?? 0,
                WageTypeId = context.WageType.Id,
                WageCode = context.WageType.Code,
                Rate = totalBasicPay,
                Number = violation.Days,
                Amount = amount
            },
            deleteWhenAmountIsZero: false);
    }

    /// <summary>Legacy lines 2029-2042. Any other BillingMethod leaves the basis at 0.</summary>
    private async Task<double> GetSalaryBasisDaysAsync(PayrollCalculationContext context)
    {
        var payDate = context.PayDate;

        switch (context.WageType.BillingMethod)
        {
            case BillingMethod.CalendarDaysPerMonth:
                return DateTime.DaysInMonth(payDate.Year, payDate.Month);

            case BillingMethod.WorkingDaysPerMonth:
            {
                double calendarDays = DateTime.DaysInMonth(payDate.Year, payDate.Month);
                var weeklyOff = await _registerStore.GetLineAsync(context.Register, WeeklyOffWageCode);
                var weeklyOffDays = weeklyOff?.Number ?? 0;
                return calendarDays - weeklyOffDays;
            }

            case BillingMethod.FixedDaysPerMonth:
                return context.WageType.FixedDays;

            default:
                return 0;
        }
    }

    /// <summary>
    /// Legacy <c>CalculateViolationDays</c> (lines 2084-2158): [0] days (Days + Hours converted), [1] fixed
    /// amount, [2] percentage.
    /// </summary>
    private async Task<ViolationTotals> CalculateViolationDaysAsync(
        PayrollCalculationContext context, DateTime payStartDate, DateTime payEndDate)
    {
        var result = new ViolationTotals();

        // Legacy lines 2094-2098: EVERY disciplinary type linked to this wage type.
        var violationTypeIds = _disciplinaryTypeRepository.GetAll()
            .Where(t => t.WageTypeId == context.WageType.Id)
            .Select(t => t.Id)
            .ToList();

        if (violationTypeIds.Count == 0)
        {
            return result;
        }

        // Legacy Program.cs lines 1891-1894 preload the list up to offCycleEndDate; lines 2101-2104 then take
        // payStartDate..payEndDate out of it. Both compare DisciplinaryDate.Date, so the end is inclusive of
        // the whole day. default(DateTime) never occurs from the engine; treated as "no extra cap".
        var lastDate = payEndDate.Date;
        if (context.OffCycleEndDate != default(DateTime) && context.OffCycleEndDate.Date < lastDate)
        {
            lastDate = context.OffCycleEndDate.Date;
        }

        var startDate = payStartDate.Date;
        var endExclusive = lastDate.AddDays(1);

        var records = _employeeDisciplinaryRepository.GetAll()
            .Where(r => r.EmployeeId == context.EmployeeId
                        && r.DisciplinaryDate >= startDate
                        && r.DisciplinaryDate < endExclusive
                        && violationTypeIds.Contains(r.DisciplinaryTypeId)
                        && (r.WorkflowStatus == null
                            || r.WorkflowStatus == RequestStatus.Approved
                            || r.WorkflowStatus == RequestStatus.Closed))
            .OrderBy(r => r.Id)
            .Select(r => new { r.Id, r.EmployeeId, r.DisciplinaryTypeId, r.DisciplinaryDate })
            .ToList();

        if (records.Count == 0)
        {
            return result;
        }

        // Legacy r.ViolationDeductionType (EmployeeDisciplinary.cs lines 249-275), worked out -- never stored.
        var penalties = await _disciplinaryEscalationService.ResolvePenaltiesAsync(records
            .Select(r => new DisciplinaryPenaltyQuery(r.Id, r.EmployeeId, r.DisciplinaryTypeId, r.DisciplinaryDate))
            .ToList());

        var deductionTypeIdByRecord = new Dictionary<int, int>();
        foreach (var record in records)
        {
            if (penalties != null
                && penalties.TryGetValue(record.Id, out var penalty)
                && penalty?.DisciplinaryDeductionTypeId != null)
            {
                deductionTypeIdByRecord[record.Id] = penalty.DisciplinaryDeductionTypeId.Value;
            }
        }

        if (deductionTypeIdByRecord.Count == 0)
        {
            return result;
        }

        var deductionTypeIds = deductionTypeIdByRecord.Values.Distinct().ToList();
        var deductionTypes = _disciplinaryDeductionTypeRepository.GetAll()
            .Where(d => deductionTypeIds.Contains(d.Id))
            .Select(d => new { d.Id, d.DisciplinaryDeductionUnit, d.DeductionValue })
            .ToList()
            .ToDictionary(d => d.Id);

        // Legacy lines 2100-2111: `r.ViolationDeductionType != null`, projected to (date, unit, value).
        var violationDedTypeList = records
            .Where(r => deductionTypeIdByRecord.ContainsKey(r.Id)
                        && deductionTypes.ContainsKey(deductionTypeIdByRecord[r.Id]))
            .Select(r =>
            {
                var deductionType = deductionTypes[deductionTypeIdByRecord[r.Id]];
                return new ViolationPenaltyRow(
                    r.DisciplinaryDate, deductionType.DisciplinaryDeductionUnit, deductionType.DeductionValue);
            })
            .ToList();

        if (violationDedTypeList.Count == 0)
        {
            return result;
        }

        // Legacy lines 2115-2119: [0] Days.
        result.Days = violationDedTypeList
            .Where(r => r.Unit == DisciplinaryDeductionUnit.Days)
            .Sum(r => r.Value);

        // Legacy lines 2121-2138: Hours converted to days with that day's planned working minutes.
        foreach (var recViolation in violationDedTypeList.Where(r => r.Unit == DisciplinaryDeductionUnit.Hours))
        {
            var violationDate = recViolation.Date;
            double recPlannedMin = _timeRegisterRepository.GetAll()
                .Where(t => t.EmployeeId == context.EmployeeId && t.DayDate == violationDate)
                .Select(t => t.PlannedWorkingMins)
                .FirstOrDefault();

            result.Days += (recPlannedMin != 0)
                ? (recViolation.Value / (recPlannedMin / 60))
                : 0;
        }

        // Legacy lines 2140-2143: [1] FixedAmount.
        result.FixedAmount = violationDedTypeList
            .Where(r => r.Unit == DisciplinaryDeductionUnit.FixedAmount)
            .Sum(r => r.Value);

        // Legacy lines 2145-2148: [2] Percentage.
        result.Percentage = violationDedTypeList
            .Where(r => r.Unit == DisciplinaryDeductionUnit.Percentage)
            .Sum(r => r.Value);

        return result;
    }

    /// <summary>Legacy's <c>double[3]</c> result of <c>CalculateViolationDays</c>.</summary>
    private sealed class ViolationTotals
    {
        /// <summary>Legacy <c>result[0]</c>.</summary>
        public double Days { get; set; }

        /// <summary>Legacy <c>result[1]</c>.</summary>
        public double FixedAmount { get; set; }

        /// <summary>Legacy <c>result[2]</c>.</summary>
        public double Percentage { get; set; }
    }

    /// <summary>Legacy's anonymous <c>{ DisciplinaryDate, DisciplinaryDeductionUnit, DeductionValue }</c>.</summary>
    private sealed class ViolationPenaltyRow
    {
        public ViolationPenaltyRow(DateTime date, DisciplinaryDeductionUnit unit, double value)
        {
            Date = date;
            Unit = unit;
            Value = value;
        }

        public DateTime Date { get; }

        public DisciplinaryDeductionUnit Unit { get; }

        public double Value { get; }
    }
}
