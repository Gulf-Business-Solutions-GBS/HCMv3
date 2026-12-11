using System;

namespace HCMv3.PersonnelAdministration.Services;

/// <summary>
/// The compensation figures on one Full &amp; Final (F&amp;F) entry -- the part of legacy
/// <c>EmployeeFnFPayment</c> that drives the quota side effects.
///
/// <para><b>Two of these travel together on every save.</b> Legacy captured the values it had LOADED
/// (<c>OnLoaded</c>, the <c>prev*</c> fields) and compared them against the values being SAVED, because an edit
/// must first undo what the previous save wrote -- otherwise changing the compensation date or the days would
/// leave the old gratuity row in place next to the new one, and the end-of-service off-cycle would pay both.
/// <see cref="IFullAndFinalSettlementService"/> takes the saved values as <c>current</c> and the loaded ones as
/// <c>previous</c>; <c>previous</c> is <c>null</c> on a new entry (legacy's <c>Oid == -1</c>).</para>
/// </summary>
public class FullAndFinalValues
{
    public int EmployeeId { get; set; }

    public DateTime CompensationDate { get; set; }

    /// <summary>Annual leave paid out -- written as an Encashment <c>EmployeeAbsAdjustment</c>.</summary>
    public double LeaveCompensateDays { get; set; }

    /// <summary>
    /// Indemnity days paid out -- written as an <c>EmployeeGratuity</c> row, which is what the end-of-service
    /// off-cycle's wage code 4005 reads. <b>This is the bridge from F&amp;F to payroll.</b>
    /// </summary>
    public double GratuityCompensateDays { get; set; }

    /// <summary>A manual indemnity amount, written as an "Indemnity Pay Adjust" <c>EmployeePayment</c>.</summary>
    public double IndemnityPayAdjustment { get; set; }

    public double TicketCompensateCount { get; set; }

    public double Dependant1TicketCompensateCount { get; set; }

    public double Dependant2TicketCompensateCount { get; set; }

    public double Dependant3TicketCompensateCount { get; set; }

    /// <summary>Bonus pay settled -- legacy writes it as a wage code 1053 <c>EmployeePayment</c>.</summary>
    public double CompensateBonusPay { get; set; }

    /// <summary>
    /// Legacy's non-persisted <c>SettleLoanInEndOfService</c> tick box: recover every open loan in full on the
    /// compensation date. Without it, an employee with an open loan cannot be settled at all.
    /// </summary>
    public bool SettleLoanInEndOfService { get; set; }
}

/// <summary>
/// What an F&amp;F entry offers the operator: the balances available to compensate, and the SUGGESTED indemnity
/// days. Legacy computed these as non-persisted properties on the business object; here they are served
/// separately so the screen can show them before anything is saved.
/// </summary>
public class FullAndFinalBalances
{
    /// <summary>Legacy <c>LeaveAccrualDays</c>: annual-leave quota accrued.</summary>
    public double LeaveAccrualDays { get; set; }

    /// <summary>Legacy <c>LeaveRemainingDays</c>: annual-leave quota balance -- the most leave that can be paid.</summary>
    public double LeaveRemainingDays { get; set; }

    /// <summary>
    /// Legacy <c>GratuityAccrualDays</c> ("Indemnity Accrual Days"): the FULL indemnity accrued, capped. This is
    /// the PROVISION figure and is the SAME for resignation and termination.
    /// </summary>
    public double GratuityAccrualDays { get; set; }

    /// <summary>Legacy <c>GratuityRemDays</c> ("Indemnity Remaining Days"): the indemnity quota balance.</summary>
    public double GratuityRemainingDays { get; set; }

    /// <summary>
    /// Legacy <c>SuggestedCompensateDays</c>: the indemnity days to PAY. Accrued days times the
    /// <c>IndemnityPayRule</c> percentage for the employee's separation type and service band -- so it is where
    /// a resignation is paid less than a termination. <b>Zero when no rule matches</b>, by legacy's own design.
    /// </summary>
    public double SuggestedIndemnityDays { get; set; }

    public double TicketAccrualCount { get; set; }

    public double TicketRemainingCount { get; set; }

    public double Dependant1TicketCount { get; set; }

    public double Dependant1TicketRemainingCount { get; set; }

    public double Dependant2TicketCount { get; set; }

    public double Dependant2TicketRemainingCount { get; set; }

    public double Dependant3TicketCount { get; set; }

    public double Dependant3TicketRemainingCount { get; set; }

    /// <summary>
    /// Legacy <c>LeaveCompensateDays</c> auto-fill on a new entry: the whole leave balance, when
    /// <c>AutoFillFnFCompensation</c> is on. Zero otherwise.
    /// </summary>
    public double AutoFillLeaveCompensateDays { get; set; }

    /// <summary>
    /// Legacy <c>GratuityCompensateDays</c> auto-fill on a new entry: the SMALLER of the suggested days and the
    /// remaining balance, when <c>AutoFillFnFCompensation</c> is on. Zero otherwise. Tickets are never
    /// auto-filled -- that is legacy's, not an omission.
    /// </summary>
    public double AutoFillGratuityCompensateDays { get; set; }

    /// <summary>Legacy <c>LoanDueAmount</c>: the total <c>DueAmount</c> of every loan the employee has had.</summary>
    public double LoanDueAmount { get; set; }

    /// <summary>
    /// What is still owed on open loans -- legacy's live <c>BalanceDueAmount</c> (due less recovered), summed.
    /// Greater than zero means the entry needs <c>SettleLoanInEndOfService</c>.
    /// </summary>
    public double LoanBalanceDueAmount { get; set; }

    /// <summary>
    /// Legacy <c>SuggestedBonusPay</c>: the average of the employee's wage code 1053 non-payroll payments made
    /// between joining and the last day in service. The most that may be settled as bonus.
    /// </summary>
    public double SuggestedBonusPay { get; set; }
}

/// <summary>
/// The money an F&amp;F entry works out (legacy's non-persisted amount getters): what the leave days and the
/// indemnity days are worth on the compensation date. They follow the entered days, so the screen asks again
/// whenever the date or a day count changes; the save recomputes <see cref="IndemnityCompensateAmount"/> itself.
/// </summary>
public class FullAndFinalAmounts
{
    /// <summary>Legacy <c>ExpectedLeaveAmount</c>: the leave compensate days at the annual-leave pay rate.</summary>
    public double ExpectedLeaveAmount { get; set; }

    /// <summary>Legacy <c>SuggestedCompensateDays</c>.</summary>
    public double SuggestedCompensateDays { get; set; }

    /// <summary>Legacy <c>SuggestedCompensateAmount</c>: the suggested indemnity days priced.</summary>
    public double SuggestedCompensateAmount { get; set; }

    /// <summary>Legacy <c>IndemnityCompensateAmount</c>: the indemnity compensate days priced.</summary>
    public double IndemnityCompensateAmount { get; set; }

    /// <summary>Legacy <c>TotalIndemnityPay</c>: the indemnity compensate amount plus the indemnity pay adjustment.</summary>
    public double TotalIndemnityPay { get; set; }
}

/// <summary>One open loan, as legacy's pending-loan confirmation lists it ("Loan type : balance due").</summary>
public class FullAndFinalPendingLoan
{
    public string LoanTypeName { get; set; }

    public double BalanceDueAmount { get; set; }
}
