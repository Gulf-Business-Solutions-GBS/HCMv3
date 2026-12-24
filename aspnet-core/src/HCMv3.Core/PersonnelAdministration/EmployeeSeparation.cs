using System;
using System.ComponentModel.DataAnnotations;
using Abp.Domain.Entities;
using Abp.Domain.Entities.Auditing;
using HCMv3.GeneralMasterInfo;

namespace HCMv3.PersonnelAdministration;

/// <summary>
/// Employee separation (exit) record, ported from legacy XAF
/// <c>HCM10.Module.BusinessObjects.PersonnelAdministration.EmployeeSeparation</c> ("Employee Exit").
///
/// Legacy's save/delete logic is ported in full, split across:
/// - <c>EmployeeSeparationsAppService</c>: the order of steps, notice period / planned last day / last day
///   defaulting (<c>RecomputeNoticePeriod</c>, <c>RecomputePlannedLastDate</c>, <c>RecomputeLastDayInService</c>);
/// - <see cref="Services.IEmployeeSeparationExitService"/>: the Full &amp; Final and duplicate-exit refusals,
///   contract end date, TimeRegister deletion after LastDayInService, <c>SetRetroDate</c>, and
///   <c>ReactivateAfterExitRemoval</c>;
/// - <see cref="Services.ISeparationOnHoldService"/>: the on-hold row and its two refusals. Payroll reads that
///   row, never these flags;
/// - <c>IEmployeeIndemnityQuotaSyncService</c>: advance end of service.
///
/// Legacy's salary-register refusal was commented out there and is not ported. Attachments use the shared
/// attachment store (owner type "EmployeeSeparation") instead of legacy's <c>DocAttachment</c>.
/// </summary>
public class EmployeeSeparation : FullAuditedEntity, IMustHaveTenant
{
    public int TenantId { get; set; }

    public virtual int EmployeeId { get; set; }

    public virtual Employee Employee { get; set; }

    public virtual DateTime SubmissionDate { get; set; }

    public virtual DateTime LastDayInService { get; set; }

    public virtual int NoticePeriodDays { get; set; }

    public virtual DateTime PlannedLastDayInService { get; set; }

    public virtual SeparationType SeparationType { get; set; }

    public virtual int SeparationReasonId { get; set; }

    public virtual SeparationReason SeparationReason { get; set; }

    /// <summary>
    /// Legacy #6007: the employee exits without returning from a leave whose return date is mandatory
    /// (absconding, resigned while on leave). When ticked, the End Of Service off-cycle payroll is calculated
    /// although the leave has no return date. Checked on save by
    /// <see cref="Services.IEmployeeSeparationExitService.EnsureLeaveReturnHandledAsync"/>.
    /// </summary>
    public virtual bool ExitWithoutLeaveReturn { get; set; }

    /// <summary>
    /// Set when this separation record is revoked; <c>null</c> means still active/effective.
    /// </summary>
    public virtual DateTime? RevokeDate { get; set; }

    /// <summary>
    /// Optional link to the <see cref="EmployeeAction"/> that produced this record.
    /// </summary>
    public virtual int? EmployeeActionId { get; set; }

    public virtual EmployeeAction EmployeeAction { get; set; }

    // ---- On-hold information (legacy region "OnHold Information") ----

    /// <summary>
    /// Start of the pay hold. Normalised to the first of the month on save when any hold flag is ticked, as in
    /// legacy, and that normalised date is what identifies the <see cref="EmployeeOnHold"/> row it created.
    /// </summary>
    public virtual DateTime? OnHoldFromDate { get; set; }

    /// <summary>End of the pay hold. Normalised to the last day of its month on save when any flag is ticked.</summary>
    public virtual DateTime? OnHoldTillDate { get; set; }

    /// <summary>Legacy <c>OnHoldAll</c>; copied to <see cref="EmployeeOnHold.OnHold"/>.</summary>
    public virtual bool OnHoldAll { get; set; }

    public virtual bool OnHoldBasicPay { get; set; }

    public virtual bool OnHoldLeavePay { get; set; }

    public virtual bool OnHoldIndemnityPay { get; set; }

    public virtual bool OnHoldAirTicketPay { get; set; }

    public virtual bool OnHoldLoanDeduction { get; set; }

    public virtual bool OnHoldAllEarnings { get; set; }

    public virtual bool OnHoldAllDeductions { get; set; }

    /// <summary>Legacy <c>BankTransfer</c> (2025.06.11): hold the bank transfer entry as well.</summary>
    public virtual OnHoldStatus BankTransfer { get; set; }

    // ---- Revoke information / comments ----

    /// <summary>Legacy <c>RevokeComments</c>, Size(500).</summary>
    [StringLength(500)]
    public virtual string RevokeComments { get; set; }

    /// <summary>Legacy <c>Comments</c>, Size(500).</summary>
    [StringLength(500)]
    public virtual string Comments { get; set; }
}
