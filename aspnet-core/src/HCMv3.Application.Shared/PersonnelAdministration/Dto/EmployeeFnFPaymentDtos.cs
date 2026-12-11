using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using Abp.Application.Services.Dto;
using Abp.Extensions;
using Abp.Runtime.Validation;

namespace HCMv3.PersonnelAdministration.Dto;

public class EmployeeFnFPaymentDto : EntityDto<int>
{
    public int EmployeeId { get; set; }
    public string EmployeeCode { get; set; }
    public string EmployeeFullNameEn { get; set; }

    /// <summary>Legacy list column "Joining Date".</summary>
    public DateTime? JoiningDate { get; set; }

    /// <summary>Legacy list column "Last Day In Service": the latest un-revoked exit.</summary>
    public DateTime? LastDayInService { get; set; }

    public int? EmployeeActionId { get; set; }
    public int? EmployeeBasicPayDetailId { get; set; }
    public DateTime CompensationDate { get; set; }
    public double LeaveCompensateDays { get; set; }
    public double GratuityCompensateDays { get; set; }
    public double IndemnityCompensateAmount { get; set; }
    public double IndemnityPayAdjustment { get; set; }
    public double TicketCompensateCount { get; set; }
    public double Dependant1TicketCompensateCount { get; set; }
    public double Dependant2TicketCompensateCount { get; set; }
    public double Dependant3TicketCompensateCount { get; set; }
    public double CompensateLoanAmount { get; set; }
    public double CompensateBonusPay { get; set; }
    public string Comments { get; set; }
}

public class CreateOrEditEmployeeFnFPaymentDto
{
    public int? Id { get; set; }

    [Required]
    public int EmployeeId { get; set; }

    public int? EmployeeActionId { get; set; }

    public int? EmployeeBasicPayDetailId { get; set; }

    [Required]
    public DateTime CompensationDate { get; set; }

    public double LeaveCompensateDays { get; set; }

    public double GratuityCompensateDays { get; set; }

    public double IndemnityCompensateAmount { get; set; }

    public double IndemnityPayAdjustment { get; set; }

    public double TicketCompensateCount { get; set; }

    public double Dependant1TicketCompensateCount { get; set; }

    public double Dependant2TicketCompensateCount { get; set; }

    public double Dependant3TicketCompensateCount { get; set; }

    public double CompensateLoanAmount { get; set; }

    public double CompensateBonusPay { get; set; }

    /// <summary>
    /// Recover every open loan in full on the compensation date. Not stored -- as in legacy, it only decides
    /// what the save does. Without it, an employee with an open loan cannot be settled.
    /// </summary>
    public bool SettleLoanInEndOfService { get; set; }

    [StringLength(4000)]
    public string Comments { get; set; }
}

public class GetEmployeeFnFPaymentForEditOutput
{
    public CreateOrEditEmployeeFnFPaymentDto EmployeeFnFPayment { get; set; }

    /// <summary>The employee's code, so the dialog shows whose entry this is without a second call.</summary>
    public string EmployeeCode { get; set; }

    public string EmployeeFullNameEn { get; set; }
}

/// <summary>Input for the employee dropdown of the Personnel Administration "End of Service" list.</summary>
public class GetEmployeeFnFPaymentEmployeesInput
{
    /// <summary>Optional text matched against the employee's code and English and Arabic names.</summary>
    public string Filter { get; set; }
}

/// <summary>What the F&amp;F dialog sends whenever the compensation date or a day count changes.</summary>
public class GetFullAndFinalAmountsInput
{
    [Range(1, int.MaxValue)]
    public int EmployeeId { get; set; }

    public DateTime? CompensationDate { get; set; }

    public double LeaveCompensateDays { get; set; }

    public double GratuityCompensateDays { get; set; }

    public double IndemnityPayAdjustment { get; set; }
}

/// <summary>Legacy's calculated amounts for the entered compensation date and days.</summary>
public class FullAndFinalAmountsDto
{
    /// <summary>Legacy "Expected Leave Amount": the leave compensate days at the annual-leave pay rate.</summary>
    public double ExpectedLeaveAmount { get; set; }

    /// <summary>Legacy "Suggested Compensate Days".</summary>
    public double SuggestedCompensateDays { get; set; }

    /// <summary>Legacy "Suggested Compensate Amount": the suggested indemnity days priced.</summary>
    public double SuggestedCompensateAmount { get; set; }

    /// <summary>Legacy "Indemnity Compensate Amount": the indemnity compensate days priced (read-only).</summary>
    public double IndemnityCompensateAmount { get; set; }

    /// <summary>Legacy "Total Indemnity Pay": indemnity compensate amount + indemnity pay adjustment.</summary>
    public double TotalIndemnityPay { get; set; }
}

/// <summary>One row of legacy's "Basic Info" grid: the current basic pay's components.</summary>
public class FullAndFinalBasicPayDetailDto
{
    public string WageTypeName { get; set; }

    public double Amount { get; set; }

    public string CurrencyName { get; set; }
}

/// <summary>One row of legacy's "Sponsor Info" grid: a sponsor assignment current today.</summary>
public class FullAndFinalSponsorDto
{
    public string SponsorName { get; set; }

    public DateTime StartDate { get; set; }

    public DateTime EndDate { get; set; }

    public string GovtJobTitleName { get; set; }

    public string EmpSponsorRelation { get; set; }

    public double ContractSalary { get; set; }

    public string SalaryCurrencyName { get; set; }

    public ResidencyType ResidencyType { get; set; }

    public string WorkVisaTypeName { get; set; }
}

/// <summary>One open loan, for legacy's "settle all loans" confirmation.</summary>
public class FullAndFinalPendingLoanDto
{
    public string LoanTypeName { get; set; }

    public double BalanceDueAmount { get; set; }
}

public class GetAllEmployeeFnFPaymentsInput : PagedAndSortedResultRequestDto, IShouldNormalize
{
    public int? EmployeeId { get; set; }

    /// <summary>Optional text matched against the employee's code and English and Arabic names.</summary>
    public string Filter { get; set; }

    public void Normalize()
    {
        if (Sorting.IsNullOrWhiteSpace())
        {
            Sorting = "CompensationDate DESC";
        }
    }
}

/// <summary>
/// What a Full &amp; Final entry may compensate for one employee, the suggested indemnity days (reduced for a
/// resignation by the indemnity pay rule), and the values a NEW entry is pre-filled with.
/// </summary>
public class FullAndFinalBalancesDto
{
    public double LeaveAccrualDays { get; set; }

    public double LeaveRemainingDays { get; set; }

    /// <summary>The full indemnity accrued (the provision) -- the same for resignation and termination.</summary>
    public double GratuityAccrualDays { get; set; }

    public double GratuityRemainingDays { get; set; }

    /// <summary>The indemnity days to pay: accrued days x the rule's percentage for the separation type and service band.</summary>
    public double SuggestedIndemnityDays { get; set; }

    public double TicketAccrualCount { get; set; }

    public double TicketRemainingCount { get; set; }

    public double Dependant1TicketCount { get; set; }

    public double Dependant1TicketRemainingCount { get; set; }

    public double Dependant2TicketCount { get; set; }

    public double Dependant2TicketRemainingCount { get; set; }

    public double Dependant3TicketCount { get; set; }

    public double Dependant3TicketRemainingCount { get; set; }

    public double AutoFillLeaveCompensateDays { get; set; }

    public double AutoFillGratuityCompensateDays { get; set; }

    /// <summary>Total amount due across all of the employee's loans.</summary>
    public double LoanDueAmount { get; set; }

    /// <summary>What is still owed on open loans. Above zero, the entry must settle them.</summary>
    public double LoanBalanceDueAmount { get; set; }

    /// <summary>The most that may be settled as bonus: the average of the employee's past bonus payments.</summary>
    public double SuggestedBonusPay { get; set; }

    /// <summary>
    /// Legacy: with <c>AutoFillFnFCompensation</c> on, the leave and indemnity compensate days are editable only
    /// when <c>EditableAutoFillFnFCompensation</c> is also on. Always editable when auto-fill is off.
    /// </summary>
    public bool CompensateDaysEditable { get; set; }

    /// <summary>Legacy "Joining Date".</summary>
    public DateTime? JoiningDate { get; set; }

    /// <summary>Legacy "Last Day In Service": the latest un-revoked exit.</summary>
    public DateTime? LastDayInService { get; set; }

    /// <summary>Legacy "Total Unpaid Days": unpaid days over the whole service.</summary>
    public double TotalUnpaidDays { get; set; }

    /// <summary>Legacy "Basic Pay Start": of the basic pay current TODAY.</summary>
    public DateTime? BasicPayStart { get; set; }

    /// <summary>Legacy "Basic Pay End".</summary>
    public DateTime? BasicPayEnd { get; set; }

    /// <summary>Legacy "Basic Total".</summary>
    public double BasicTotal { get; set; }

    /// <summary>Legacy "Basic Pay" grid.</summary>
    public List<FullAndFinalBasicPayDetailDto> BasicPayDetails { get; set; } = new();

    /// <summary>Legacy "Sponsor Info" grid.</summary>
    public List<FullAndFinalSponsorDto> Sponsors { get; set; } = new();

    /// <summary>The open loans legacy's confirmation lists before settling them all.</summary>
    public List<FullAndFinalPendingLoanDto> PendingLoans { get; set; } = new();
}
