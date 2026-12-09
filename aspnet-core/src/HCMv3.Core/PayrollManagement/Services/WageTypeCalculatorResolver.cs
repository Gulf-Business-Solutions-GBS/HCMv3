using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Abp.Domain.Repositories;
using Abp.Domain.Uow;
using HCMv3.PersonnelAdministration;
using HCMv3.SystemSettings;

namespace HCMv3.PayrollManagement.Services;

/// <inheritdoc cref="IWageTypeCalculatorResolver"/>
/// <remarks>
/// Same strategy+resolver shape as the sibling TimeEngine wave's
/// <c>HCMv3.TimeManagement.Services.PunchResolutionStrategyResolver</c>: implementations are injected as
/// <c>IEnumerable&lt;IWageTypeCalculator&gt;</c> (ABP/Castle conventional registration resolves all of them)
/// and matched on <see cref="IWageTypeCalculator.WageCode"/>, so adding a rule requires no change here.
///
/// <para><b>Unclaimed wage codes are normal.</b> Legacy iterated every active non-TimeType wage type ordered
/// by <c>PayrollOrder</c> (legacy <c>Program.cs</c> line 2524) and fell straight through its <c>else if</c>
/// chain for codes it had no branch for. <see cref="Resolve"/> therefore returns <c>null</c> rather than
/// throwing. What it DOES throw on is two calculators claiming the same code -- an ambiguity legacy could not
/// even express.</para>
///
/// <para><b>Three gates live here.</b> Allow_CalcWageType, IsNotReturnFromLeave and the generic
/// <c>IsOnHold</c>. The generic hold is applied per calculator, only where legacy calls it (Violation
/// Deduction and Travel Per Diem included): Air Ticket Pay tests <c>onHold_AirTicketPay</c> INSTEAD, Loan
/// Recovery tests <c>onHold_LoanDeduction</c> instead,
/// Indemnity Pay tests <c>onHold_IndemnityPay</c> instead, and 27/29/31/9000 and the 3000-3005 provisions
/// test nothing (see <see cref="IsSubjectToGenericHold"/>). Those specific holds remain the individual
/// rule's business via <see cref="PayrollCalculationContext.OnHold"/>, exactly as legacy has them. Legacy
/// <c>AllowToCalculate</c> is NOT a dispatcher gate: its only caller is the social security deduction (see
/// <see cref="EmployeeServiceEndGate"/>).</para>
/// </remarks>
[UnitOfWork]
public class WageTypeCalculatorResolver : HCMv3DomainServiceBase, IWageTypeCalculatorResolver
{
    private readonly List<IWageTypeCalculator> _calculators;
    private readonly IRepository<WageTypeException> _wageTypeExceptionRepository;
    private readonly IRepository<SalaryRegisterDetail> _salaryRegisterDetailRepository;

    /// <remarks>
    /// <paramref name="employeeSeparationRepository"/> and <paramref name="employeeRejoinRepository"/> are no
    /// longer used here (legacy AllowToCalculate moved to <see cref="EmployeeServiceEndGate"/>, applied only by
    /// <see cref="SocialSecurityDeductionCalculatorBase"/>). They are kept so the existing hand-built resolvers
    /// in the test suite keep compiling.
    /// </remarks>
    public WageTypeCalculatorResolver(
        IEnumerable<IWageTypeCalculator> calculators,
        IRepository<WageTypeException> wageTypeExceptionRepository,
        IRepository<SalaryRegisterDetail> salaryRegisterDetailRepository,
        IRepository<EmployeeSeparation> employeeSeparationRepository,
        IRepository<EmployeeRejoin> employeeRejoinRepository)
    {
        _calculators = calculators?.ToList() ?? new List<IWageTypeCalculator>();
        _wageTypeExceptionRepository = wageTypeExceptionRepository;
        _salaryRegisterDetailRepository = salaryRegisterDetailRepository;
    }

    /// <inheritdoc/>
    public IWageTypeCalculator Resolve(string wageCode)
    {
        if (string.IsNullOrEmpty(wageCode))
        {
            return null;
        }

        // IMasterDataDispatchedWageTypeCalculator implementations declare WageCode == null on purpose: they
        // are dispatched by master-table reference, never by code. The null never equals a real code, so
        // they are naturally excluded here; the OfType filter is kept explicit so it stays that way.
        var matches = _calculators
            .Where(c => c is not IMasterDataDispatchedWageTypeCalculator && c.WageCode == wageCode)
            .ToList();

        if (matches.Count > 1)
        {
            throw new InvalidOperationException(
                $"More than one IWageTypeCalculator is registered for WageType code '{wageCode}': "
                + string.Join(", ", matches.Select(m => m.GetType().FullName))
                + ". Wage codes must be unique -- the legacy engine expressed each as a single 'else if' branch, "
                + "so there is no defined precedence to fall back on.");
        }

        return matches.FirstOrDefault();
    }

    /// <inheritdoc/>
    public bool HasCalculatorFor(WageType wageType)
    {
        if (wageType == null)
        {
            return false;
        }

        return Resolve(wageType.Code) != null || MasterDataClaimants(wageType.Id).Any();
    }

    /// <summary>
    /// Legacy's four master-table membership tests (<c>Program.cs</c> lines 2698-2701, re-applied inside
    /// <c>EmployeeCalculatedPayService.Main</c> at lines 45, 59, 73, 119). ALL claimants run -- legacy's
    /// regions are sequential blocks, not an else-if chain.
    /// </summary>
    private IEnumerable<IMasterDataDispatchedWageTypeCalculator> MasterDataClaimants(int wageTypeId)
    {
        return _calculators
            .OfType<IMasterDataDispatchedWageTypeCalculator>()
            .Where(c => c.ClaimsWageType(wageTypeId));
    }

    /// <inheritdoc/>
    public async Task<bool> TryCalculateAsync(PayrollCalculationContext context)
    {
        if (context?.WageType == null)
        {
            throw new ArgumentException("PayrollCalculationContext.WageType must be set before dispatching.", nameof(context));
        }

        // Gate 1 -- legacy Program.Allow_CalcWageType (Program.cs lines 2752-2770).
        if (!AllowCalcWageType(context))
        {
            return false;
        }

        // Gate 2 -- legacy EmployeeCalculatedPayService.cs line 35.
        if (!AllowWhenNotReturnFromLeave(context))
        {
            return false;
        }

        // Gate 3 -- legacy EmployeeCalculatedPayService.IsOnHold (line 1160). NOT a blanket gate: legacy calls
        // it per branch, and several branches do not call it at all (see IsSubjectToGenericHold). It is
        // therefore applied per calculator below.
        //
        // (There is deliberately no "Gate 4" any more. Legacy AllowToCalculate (lines 1164-1197) has exactly
        // one live caller -- GetSocialSecurityDed, lines 3025-3030, End Of Service off-cycle only -- so it
        // lives in SocialSecurityDeductionCalculatorBase via EmployeeServiceEndGate.)
        var genericHold = IsOnHold(context.WageType, context.OnHold);

        var ranSomething = false;

        // Legacy EmployeeCalculatedPayService.Main runs its master-table regions FIRST (lines 44-130), then
        // its by-code branches (line 131 onward). Order preserved: a by-code rule that reads register lines
        // must see what the master-table rules already posted, exactly as legacy did.
        // ToList() because a rule may write rows the claim predicate itself queries.
        foreach (var claimant in MasterDataClaimants(context.WageType.Id).ToList())
        {
            if (genericHold && IsSubjectToGenericHold(claimant))
            {
                continue;
            }

            await claimant.CalculateAsync(context);
            ranSomething = true;
        }

        var calculator = Resolve(context.WageType.Code);
        if (calculator != null && !(genericHold && IsSubjectToGenericHold(calculator)))
        {
            await calculator.CalculateAsync(context);
            ranSomething = true;
        }

        return ranSomething;
    }

    /// <summary>
    /// By-code branches of legacy <c>EmployeeCalculatedPayService.Main</c> that do NOT call the generic
    /// <c>IsOnHold</c>:
    /// <list type="bullet">
    /// <item><description>1010 Indemnity Pay -- tests <c>onHold_IndemnityPay</c> instead (legacy line 177);
    /// <see cref="IndemnityPayWageTypeCalculator"/> applies that flag itself.</description></item>
    /// <item><description>27 / 29 / 31 averages -- the call is commented out (legacy lines 853-856, 899-902,
    /// 945-948).</description></item>
    /// <item><description>9000 Net Pay -- no hold test (legacy lines 1058-1148).</description></item>
    /// </list>
    /// The 3000-3005 provisions have no hold test either, but they are <c>BillingType.Provision</c>, which
    /// <see cref="IsOnHold"/> never holds anyway. Every other ported code (1, 3, 5, 7, 9, 11, 13, 23, 25, 33,
    /// 35, 1006, 2000, 2007, 2010) does call <c>IsOnHold</c> in legacy and stays subject to it.
    /// </summary>
    private static readonly HashSet<string> CodesExemptFromGenericHold = new HashSet<string>(StringComparer.Ordinal)
    {
        "1010",
        "27",
        "29",
        "31",
        // Provisions 3000-3005: legacy ECPS 188-395 never call IsOnHold for them, whatever their BillingType.
        "3000",
        "3001",
        "3002",
        "3003",
        "3004",
        "3005",
        PayrollEngineWageCodes.NetPay
    };

    /// <summary>
    /// Whether legacy wraps this calculator's branch in the generic <c>IsOnHold</c>.
    ///
    /// <para><b>Master-table rules</b> (legacy lines 44-129): Violation Deduction (line 48) and Travel Per Diem
    /// (line 122) use the generic hold, and their ports rely on this dispatcher for it. Air Ticket Pay
    /// (line 62, <c>onHold_AirTicketPay</c>) and Loan Recovery (line 76, <c>onHold_LoanDeduction</c>) test ONLY
    /// their own flag, which <see cref="AirTicketPayWageTypeCalculator"/> and
    /// <see cref="LoanRecoveryDeductionWageTypeCalculator"/> apply themselves -- so they are opted out here by
    /// type.</para>
    ///
    /// <para><b>By-code rules</b>: every code except <see cref="CodesExemptFromGenericHold"/>.</para>
    /// </summary>
    public static bool IsSubjectToGenericHold(IWageTypeCalculator calculator)
    {
        if (calculator == null)
        {
            return false;
        }

        if (calculator is AirTicketPayWageTypeCalculator || calculator is LoanRecoveryDeductionWageTypeCalculator)
        {
            return false;
        }

        if (calculator is IMasterDataDispatchedWageTypeCalculator)
        {
            return true;
        }

        return calculator.WageCode != null && !CodesExemptFromGenericHold.Contains(calculator.WageCode);
    }

    /// <summary>
    /// Legacy <c>EmployeeCalculatedPayService.IsOnHold</c> (legacy
    /// <c>HCM10.PayrollEngine/EmployeeCalculatedPayService.cs</c> lines 1160-1163), verbatim:
    /// <c>(BillingType == Earning &amp;&amp; onHold_AllEarnings) || (BillingType == Deduction &amp;&amp;
    /// onHold_AllDeductions)</c>. Note it deliberately says NOTHING about Provision/TimeType wage types --
    /// those are never gated by it.
    /// </summary>
    public static bool IsOnHold(WageType wageType, PayrollOnHoldFlags onHold)
    {
        if (wageType == null || onHold == null)
        {
            return false;
        }

        return (wageType.BillingType == BillingType.Earning && onHold.AllEarnings)
               || (wageType.BillingType == BillingType.Deduction && onHold.AllDeductions);
    }

    /// <summary>
    /// Legacy <c>EmployeeCalculatedPayService.Main</c>'s outermost gate (legacy line 35): when the employee
    /// has an unresolved "not returned from leave" record, the entire calculated-pay body is skipped for every
    /// wage type EXCEPT <c>BillingType.Provision</c> ones and 9000 Net Pay.
    /// </summary>
    private static bool AllowWhenNotReturnFromLeave(PayrollCalculationContext context)
    {
        if (!context.IsNotReturnFromLeave)
        {
            return true;
        }

        return context.WageType.BillingType == BillingType.Provision
               || context.WageType.Code == PayrollEngineWageCodes.NetPay;
    }

    /// <summary>
    /// Legacy <c>Program.Allow_CalcWageType</c> (legacy <c>Program.cs</c> lines 2752-2770): if this wage type
    /// has <see cref="WageTypeException"/> rows, skip it when ANY of the excepted wage types already has a
    /// line on this register with a non-zero Rate, Number OR Amount.
    /// </summary>
    private bool AllowCalcWageType(PayrollCalculationContext context)
    {
        var exceptWageTypeIds = _wageTypeExceptionRepository.GetAll()
            .Where(e => e.WageTypeId == context.WageType.Id)
            .Select(e => e.ExceptWageTypeId)
            .ToList();

        if (!exceptWageTypeIds.Any())
        {
            return true;
        }

        if (context.Register == null)
        {
            return true;
        }

        if (context.Register.Target == PayrollRegisterTarget.Simulation)
        {
            // Legacy SimulationPayrollHelper.Allow_CalcWageType (line 2258): the same test on the simulation
            // register's lines.
            var simulation = SimulationRows ?? throw new InvalidOperationException(
                "WageTypeCalculatorResolver needs ISimulationRegisterRows to read a simulation register.");

            return !simulation.Details
                .Any(d => d.SimulationSalaryRegisterId == context.Register.RegisterId
                          && exceptWageTypeIds.Contains(d.WageTypeId)
                          && (d.Rate != 0 || d.Number != 0 || d.Amount != 0));
        }

        var blocked = _salaryRegisterDetailRepository.GetAll()
            .Any(d => d.SalaryRegisterId == context.Register.RegisterId
                      && exceptWageTypeIds.Contains(d.WageTypeId)
                      && (d.Rate != 0 || d.Number != 0 || d.Amount != 0));

        return !blocked;
    }

    /// <summary>The simulation tables. Property-injected so the hand-built test resolvers keep compiling.</summary>
    public ISimulationRegisterRows SimulationRows { get; set; }
}
