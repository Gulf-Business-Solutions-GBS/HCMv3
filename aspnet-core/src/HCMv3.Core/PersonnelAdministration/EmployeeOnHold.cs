using System;
using System.ComponentModel.DataAnnotations;
using Abp.Domain.Entities;
using Abp.Domain.Entities.Auditing;

namespace HCMv3.PersonnelAdministration;

/// <summary>
/// Employee payroll-hold record (ported from legacy XAF
/// <c>HCM10.Module.BusinessObjects.PersonnelAdministration.EmployeeOnHold</c>).
///
/// <para>Every rule of the legacy <c>OnSaving</c>/<c>PerformValidations</c> (required fields, month
/// normalization of StartDate/EndDate, no overlap for the same employee, payroll-control-record date) runs in
/// <c>Services.EmployeeOnHoldService.ValidateAsync</c>, which every writer of this table calls.</para>
/// </summary>
public class EmployeeOnHold : FullAuditedEntity, IMustHaveTenant
{
    public int TenantId { get; set; }

    public virtual int EmployeeId { get; set; }

    public virtual Employee Employee { get; set; }

    public virtual DateTime StartDate { get; set; }

    public virtual DateTime EndDate { get; set; }

    /// <summary>Used to hold all record types for the employee.</summary>
    public virtual bool OnHold { get; set; }

    public virtual bool OnHoldBasicPay { get; set; }

    public virtual bool OnHoldLeavePay { get; set; }

    public virtual bool OnHoldIndemnityPay { get; set; }

    public virtual bool OnHoldAirTicketPay { get; set; }

    public virtual bool OnHoldLoanDeduction { get; set; }

    public virtual bool OnHoldAllEarnings { get; set; }

    public virtual bool OnHoldAllDeductions { get; set; }

    public virtual OnHoldStatus BankTransfer { get; set; }

    [StringLength(500)]
    public virtual string Comments { get; set; }

    public virtual int? EmployeeActionId { get; set; }

    public virtual EmployeeAction EmployeeAction { get; set; }
}
