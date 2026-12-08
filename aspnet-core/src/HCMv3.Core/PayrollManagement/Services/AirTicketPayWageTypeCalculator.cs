using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Abp.Dependency;
using Abp.Domain.Repositories;
using HCMv3.PersonnelAdministration;
using HCMv3.Workflow;

namespace HCMv3.PayrollManagement.Services;

/// <summary>
/// <b>Air Ticket Pay.</b> Port of legacy <c>HCM10.PayrollEngine/EmployeeCalculatedPayService.cs</c> lines
/// 58-69 (the dispatch region) and 1200-1341 (<c>GetAirTicketPay</c>). The per-ticket rate
/// (<c>GetAirTicketRate</c> / <c>GetTicketFareAmount</c>, legacy lines 1343-1519) is NOT re-implemented here:
/// it is the already-ported <see cref="IAirTicketRateService"/>. The simulation copy,
/// <c>GetAirTicketPay_Simu</c> (legacy lines 4282-4293 and 5210-5341), is the same body against the simulation
/// register and is not ported separately -- <see cref="PayrollRegisterRef.Target"/> and
/// <see cref="PayrollSimulationScope"/> (honoured inside <see cref="IPayrollAdvancePaymentService"/>) cover
/// the difference.
///
/// <para><b>No fixed wage code.</b> Dispatched by master table -- see
/// <see cref="IMasterDataDispatchedWageTypeCalculator"/>. Legacy loads every <see cref="TicketType"/> with a
/// wage type (legacy <c>Program.cs</c> line 2730, <c>Where(r =&gt; r.WageType != null)</c>), adds those wage
/// types to <c>wtCalculatedWageList</c> (<c>Program.cs</c> line 2758) and re-matches per wage type at
/// <c>EmployeeCalculatedPayService.cs</c> line 59.</para>
///
/// <para><b>Legacy formula, per month of the window</b> (legacy lines 1227-1308):</para>
/// <list type="number">
/// <item><description>Every <see cref="EmployeeTicket"/> of this ticket type paid in the month: when
/// <see cref="EmployeeTicket.OverrideAmount"/> is false, <c>Round(rate * Compensate, 3)</c> with
/// <c>rate = GetAirTicketRate(PaymentDate, Compensate, Amount)</c>, and Compensate counts towards Number; when
/// it is true, <see cref="EmployeeTicket.Amount"/> as keyed in, and nothing towards Number.</description></item>
/// <item><description>Plus, for the month's <see cref="AdjustmentType.Encashment"/>
/// <see cref="EmployeeTktAdjustment"/> rows of this ticket type: <c>count = Sum(QuotaAdjusted)</c>; when
/// non-zero, <c>Round(GetAirTicketRate(monthEnd, count, 0) * count, 3)</c>.</description></item>
/// <item><description>Off-cycle and the wage type impacts net pay: the month's amount is posted to 2005
/// Advance Payment Ded, POSITIVE, against the month's first day (legacy lines 1299-1304).</description></item>
/// </list>
/// <para>The register line gets <c>Number</c> = total count, <c>Rate</c> = the FIRST non-zero rate met
/// (legacy's <c>TotalAirTicketRate = (TotalAirTicketRate == 0) ? rate : TotalAirTicketRate</c>, lines 1257 and
/// 1291), <c>Amount</c> = total amount.</para>
///
/// <para><b>Window.</b> The pay month; on an off-cycle run whose register is the current period
/// (<c>InPeriod == ForPeriod</c>) it runs on to <see cref="PayrollCalculationContext.OffCycleEndDate"/>, month
/// by month (legacy lines 1213-1217, 1224), and ONLY <see cref="TicketPaymentType.PayInAdvance"/> tickets and
/// adjustments count (legacy lines 1241-1242, 1277-1278). The rows themselves come from legacy's per-employee
/// preload <c>Program.empTicketList</c> / <c>Program.empTktAdjustmentList</c> (legacy <c>Program.cs</c> lines
/// 1883-1889), bounded to <c>payStartDate .. offCycleEndDate</c> -- so a row dated after the off-cycle end
/// date is never paid even though its month is in the window.</para>
///
/// <para><b>Legacy -&gt; port field map.</b></para>
/// <list type="table">
/// <item><term><c>TicketType.WageType.Oid</c></term><description><see cref="TicketType.WageTypeId"/></description></item>
/// <item><term><c>EmployeeTicket.Employee/TicketType/PaymentDate/Compensate/Amount/OverrideAmount/TicketPaymentType</c></term>
/// <description><see cref="EmployeeTicket.EmployeeId"/> / <see cref="EmployeeTicket.TicketTypeId"/> /
/// <see cref="EmployeeTicket.PaymentDate"/> / <see cref="EmployeeTicket.Compensate"/> /
/// <see cref="EmployeeTicket.Amount"/> / <see cref="EmployeeTicket.OverrideAmount"/> /
/// <see cref="EmployeeTicket.TicketPaymentType"/> (same names)</description></item>
/// <item><term><c>EmployeeTktAdjustment.Employee/TicketType/EffectiveDate/AdjustmentType/QuotaAdjusted/TicketPaymentType</c></term>
/// <description><see cref="EmployeeTktAdjustment"/>, same names, FKs as <c>...Id</c></description></item>
/// <item><term><c>GetAirTicketRate(objectSpace, emp, date, count, actual, ticketType)</c></term>
/// <description><see cref="IAirTicketRateService.GetAirTicketRateAsync"/></description></item>
/// <item><term><c>Program.GetRecoveryPeriods</c> / <c>Program.AdvancePaymentDed</c></term>
/// <description><see cref="IPayrollAdvancePaymentService"/></description></item>
/// <item><term><c>salaryRegister.SalaryRegisterDetail</c></term><description><see cref="IPayrollRegisterStore"/></description></item>
/// <item><term><c>onHold_AirTicketPay</c></term><description><see cref="PayrollOnHoldFlags.AirTicketPay"/></description></item>
/// </list>
///
/// <para><b>Approval.</b> <see cref="EmployeeTicket"/> is workflow-enabled here; legacy only ever had the
/// approved row. The <c>ApprovedOnly</c> rule (status null, Approved or Closed) is the global filter and is
/// spelled out in the query as well, the way <see cref="TravelPerDiemPayWageTypeCalculator"/> does.
/// <see cref="EmployeeTktAdjustment"/> is not workflow-enabled.</para>
///
/// <para><b>Legacy behaviour kept as-is (each pinned by a <c>Legacy_...</c> test):</b></para>
/// <list type="bullet">
/// <item><description>Only the FIRST ticket type linked to the wage type is calculated (legacy line 59,
/// <c>.FirstOrDefault()</c>); "first" is lowest id here.</description></item>
/// <item><description>Hold: ONLY <c>onHold_AirTicketPay</c> (legacy line 62). Legacy does NOT apply the
/// generic <c>IsOnHold</c> all-earnings gate to this region -- see the report note on
/// <see cref="WageTypeCalculatorResolver"/>, which currently applies it to every claimant.</description></item>
/// <item><description>Override-amount tickets add their Amount but nothing to Number and never set Rate.</description></item>
/// <item><description>Rate on the line is the first non-zero rate met, not an average.</description></item>
/// <item><description>Off-cycle current-period runs, End Of Service included, pay only PayInAdvance rows.</description></item>
/// <item><description>An existing register line for the wage type is left untouched (legacy lines 1314-1334:
/// the write is inside <c>if (salaryRegisterDetail == null)</c>).</description></item>
/// <item><description>Nothing is written back to the ticket rows (no "paid" flag); a re-run pays them again.</description></item>
/// </list>
/// </summary>
public class AirTicketPayWageTypeCalculator
    : HCMv3DomainServiceBase, IMasterDataDispatchedWageTypeCalculator, ITransientDependency
{
    private readonly IPayrollRegisterStore _registerStore;
    private readonly IPayrollAdvancePaymentService _advancePaymentService;
    private readonly IAirTicketRateService _airTicketRateService;
    private readonly IRepository<TicketType> _ticketTypeRepository;
    private readonly IRepository<EmployeeTicket> _employeeTicketRepository;
    private readonly IRepository<EmployeeTktAdjustment> _employeeTktAdjustmentRepository;

    public AirTicketPayWageTypeCalculator(
        IPayrollRegisterStore registerStore,
        IPayrollAdvancePaymentService advancePaymentService,
        IAirTicketRateService airTicketRateService,
        IRepository<TicketType> ticketTypeRepository,
        IRepository<EmployeeTicket> employeeTicketRepository,
        IRepository<EmployeeTktAdjustment> employeeTktAdjustmentRepository)
    {
        _registerStore = registerStore;
        _advancePaymentService = advancePaymentService;
        _airTicketRateService = airTicketRateService;
        _ticketTypeRepository = ticketTypeRepository;
        _employeeTicketRepository = employeeTicketRepository;
        _employeeTktAdjustmentRepository = employeeTktAdjustmentRepository;
    }

    /// <summary>Always <c>null</c>: dispatched by <see cref="TicketType.WageTypeId"/>, never by code.</summary>
    public string WageCode => null;

    /// <inheritdoc/>
    public bool ClaimsWageType(int wageTypeId)
    {
        // Legacy Program.cs line 2730 (`Where(r => r.WageType != null)`) + line 2758 + line 59.
        return _ticketTypeRepository.GetAll().Any(t => t.WageTypeId == wageTypeId);
    }

    /// <inheritdoc/>
    public async Task CalculateAsync(PayrollCalculationContext context)
    {
        // Legacy line 59: the FIRST ticket type pointing at this wage type -- not all of them.
        var ticketTypeId = _ticketTypeRepository.GetAll()
            .Where(t => t.WageTypeId == context.WageType.Id)
            .OrderBy(t => t.Id)
            .Select(t => (int?)t.Id)
            .FirstOrDefault();

        if (ticketTypeId == null)
        {
            return;
        }

        // Legacy line 62: the SPECIFIC air-ticket hold only. Legacy does not call IsOnHold here, so the generic
        // all-earnings hold is deliberately NOT tested.
        if (context.OnHold != null && context.OnHold.AirTicketPay)
        {
            return;
        }

        // Legacy lines 1209-1211.
        if (!PayrollRunGates.AllowIncludingAdvanceLeave(context))
        {
            return;
        }

        // Legacy lines 1213-1217.
        var payStartDate = PayrollRunGates.MonthStart(context.PayDate);
        var payEndDate = context.PayDate;

        var isCurrentPeriodOffCycle = context.PayrollRunType == PayrollRunType.OffCycle
                                      && context.Register.InPeriod == context.Register.ForPeriod;

        if (isCurrentPeriodOffCycle)
        {
            payEndDate = context.OffCycleEndDate;
        }

        // Legacy Program.cs lines 1883-1889: the per-employee preload, bounded payStartDate..offCycleEndDate.
        var tickets = LoadTickets(context.EmployeeId, ticketTypeId.Value, payStartDate, context.OffCycleEndDate);
        var adjustments = LoadEncashmentAdjustments(
            context.EmployeeId, ticketTypeId.Value, payStartDate, context.OffCycleEndDate);

        double totalAirTicketRate = 0;
        double totalAirTicketCount = 0;
        double totalAirTicketAmount = 0;

        // Legacy line 1224.
        var recoveryPeriods = _advancePaymentService.GetRecoveryPeriods(payStartDate, payEndDate);

        foreach (var monthStart in recoveryPeriods)
        {
            // Legacy lines 1229-1230.
            var monthEnd = PayrollRunGates.MonthEnd(monthStart);

            double innerAirTicketCount = 0;
            double innerAirTicketAmount = 0;

            // ---- Legacy lines 1237-1268: EmployeeTicket.
            var monthTickets = tickets
                .Where(r => r.PaymentDate >= monthStart && r.PaymentDate <= monthEnd)
                .ToList();

            // Legacy lines 1241-1242.
            if (isCurrentPeriodOffCycle)
            {
                monthTickets = monthTickets.Where(r => r.TicketPaymentType == TicketPaymentType.PayInAdvance).ToList();
            }

            foreach (var ticket in monthTickets)
            {
                if (ticket.OverrideAmount == false)
                {
                    // Legacy lines 1248-1260: priced from the salary profile.
                    var airTicketCount = ticket.Compensate;
                    var airTicketRate = await _airTicketRateService.GetAirTicketRateAsync(
                        context.EmployeeId, ticket.PaymentDate, airTicketCount, ticket.Amount, ticketTypeId.Value);
                    var airTicketAmount = Math.Round(airTicketRate * airTicketCount, 3);

                    totalAirTicketRate = totalAirTicketRate == 0 ? airTicketRate : totalAirTicketRate;

                    innerAirTicketCount += airTicketCount;
                    innerAirTicketAmount += airTicketAmount;
                }
                else
                {
                    // Legacy lines 1263-1267: keyed-in exception amount; no count, no rate.
                    innerAirTicketAmount += ticket.Amount;
                }
            }

            // ---- Legacy lines 1270-1297: EmployeeTktAdjustment (Encashment only).
            var monthAdjustments = adjustments
                .Where(r => r.EffectiveDate >= monthStart && r.EffectiveDate <= monthEnd)
                .ToList();

            // Legacy lines 1277-1278.
            if (isCurrentPeriodOffCycle)
            {
                monthAdjustments = monthAdjustments
                    .Where(r => r.TicketPaymentType == TicketPaymentType.PayInAdvance)
                    .ToList();
            }

            var adjustmentCount = monthAdjustments.Sum(r => r.QuotaAdjusted);
            if (adjustmentCount != 0)
            {
                // Legacy lines 1283-1294: ActualAmount 0 and the rate as of the MONTH END.
                var airTicketRate = await _airTicketRateService.GetAirTicketRateAsync(
                    context.EmployeeId, monthEnd, adjustmentCount, 0, ticketTypeId.Value);
                var airTicketAmount = Math.Round(airTicketRate * adjustmentCount, 3);

                totalAirTicketRate = totalAirTicketRate == 0 ? airTicketRate : totalAirTicketRate;

                innerAirTicketCount += adjustmentCount;
                innerAirTicketAmount += airTicketAmount;
            }

            // Legacy lines 1299-1304: posted as-is (positive), once per month, even when 0 -- the service
            // no-ops on 0 and on End Of Service exactly as legacy Program.AdvancePaymentDed does, and writes
            // nothing in a simulation run.
            if (PayrollRunGates.ShouldPostAdvancePaymentDed(context))
            {
                await _advancePaymentService.AdvancePaymentDedAsync(
                    context.EmployeeId,
                    monthStart,
                    context.OffCyclePaymentDate,
                    innerAirTicketAmount,
                    context.PayrollRunType,
                    context.OffCycleReason,
                    context.AdvancePayComment,
                    context.Settings);
            }

            // Legacy lines 1306-1307.
            totalAirTicketCount += innerAirTicketCount;
            totalAirTicketAmount += innerAirTicketAmount;
        }

        // Legacy lines 1311-1335.
        if (totalAirTicketAmount == 0)
        {
            return;
        }

        var existing = await _registerStore.GetLineByWageTypeIdAsync(context.Register, context.WageType.Id);
        if (existing != null)
        {
            // Legacy writes only when there is no line yet. Kept -- see class remarks.
            return;
        }

        await _registerStore.SaveLineAsync(
            context.Register,
            new PayrollRegisterLine
            {
                WageTypeId = context.WageType.Id,
                WageCode = context.WageType.Code,
                Number = totalAirTicketCount,
                Rate = totalAirTicketRate,
                Amount = totalAirTicketAmount
            },
            deleteWhenAmountIsZero: false);
    }

    /// <summary>
    /// Legacy <c>Program.empTicketList</c> (legacy <c>Program.cs</c> lines 1883-1885) narrowed to this ticket
    /// type, plus the approval rule (see class remarks). Ordered by id to stand in for legacy's load order,
    /// which decides which rate is "first".
    /// </summary>
    private List<TicketRow> LoadTickets(int employeeId, int ticketTypeId, DateTime fromDate, DateTime toDate)
    {
        return _employeeTicketRepository.GetAll()
            .Where(r => r.EmployeeId == employeeId
                        && r.TicketTypeId == ticketTypeId
                        && r.PaymentDate >= fromDate
                        && r.PaymentDate <= toDate
                        && (r.WorkflowStatus == null
                            || r.WorkflowStatus == RequestStatus.Approved
                            || r.WorkflowStatus == RequestStatus.Closed))
            .OrderBy(r => r.Id)
            .Select(r => new TicketRow
            {
                PaymentDate = r.PaymentDate,
                Compensate = r.Compensate,
                Amount = r.Amount,
                OverrideAmount = r.OverrideAmount,
                TicketPaymentType = r.TicketPaymentType
            })
            .ToList();
    }

    /// <summary>
    /// Legacy <c>Program.empTktAdjustmentList</c> (legacy <c>Program.cs</c> lines 1887-1889) narrowed to this
    /// ticket type and to <see cref="AdjustmentType.Encashment"/> (legacy line 1273).
    /// </summary>
    private List<AdjustmentRow> LoadEncashmentAdjustments(
        int employeeId, int ticketTypeId, DateTime fromDate, DateTime toDate)
    {
        return _employeeTktAdjustmentRepository.GetAll()
            .Where(r => r.EmployeeId == employeeId
                        && r.TicketTypeId == ticketTypeId
                        && r.AdjustmentType == AdjustmentType.Encashment
                        && r.EffectiveDate >= fromDate
                        && r.EffectiveDate <= toDate)
            .OrderBy(r => r.Id)
            .Select(r => new AdjustmentRow
            {
                EffectiveDate = r.EffectiveDate,
                QuotaAdjusted = r.QuotaAdjusted,
                TicketPaymentType = r.TicketPaymentType
            })
            .ToList();
    }

    private sealed class TicketRow
    {
        public DateTime PaymentDate { get; set; }

        public double Compensate { get; set; }

        public double Amount { get; set; }

        public bool OverrideAmount { get; set; }

        public TicketPaymentType TicketPaymentType { get; set; }
    }

    private sealed class AdjustmentRow
    {
        public DateTime EffectiveDate { get; set; }

        public double QuotaAdjusted { get; set; }

        public TicketPaymentType TicketPaymentType { get; set; }
    }
}
