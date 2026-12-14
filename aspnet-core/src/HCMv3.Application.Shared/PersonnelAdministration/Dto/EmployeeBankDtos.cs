using System;
using System.ComponentModel.DataAnnotations;
using Abp.Application.Services.Dto;
using Abp.Extensions;
using Abp.Runtime.Validation;

namespace HCMv3.PersonnelAdministration.Dto;

public class EmployeeBankDto : EntityDto<int>
{
    public int EmployeeId { get; set; }
    public string EmployeeCode { get; set; }
    public string EmployeeFullNameEn { get; set; }
    public int? BankId { get; set; }
    public string BankNameEn { get; set; }
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public int? BankCountryId { get; set; }
    public string BankCountryNameEn { get; set; }
    public PaymentType PaymentType { get; set; }
    public string AccountNum { get; set; }
    public int? PaymentCurrencyId { get; set; }
    public string PaymentCurrencyNameEn { get; set; }
    public string IBAN { get; set; }
    public string BankBranch { get; set; }
    public int? PayerBankId { get; set; }
    public string PayerBankNameEn { get; set; }
}

public class CreateOrEditEmployeeBankDto
{
    public int? Id { get; set; }

    [Required]
    public int EmployeeId { get; set; }

    public int? BankId { get; set; }

    /// <summary>Legacy "Effective Date". The End Date is not entered: each record ends the day before the next.</summary>
    [Required]
    public DateTime StartDate { get; set; }

    public int? BankCountryId { get; set; }

    public PaymentType PaymentType { get; set; }

    [StringLength(256)]
    public string AccountNum { get; set; }

    public int? PaymentCurrencyId { get; set; }

    [StringLength(256)]
    public string IBAN { get; set; }

    [StringLength(256)]
    public string BankBranch { get; set; }

    public int? PayerBankId { get; set; }

    /// <summary>
    /// Record this as final instead of sending it for approval.
    ///
    /// <para>
    /// Offered only to a user holding <c>RecordWithoutApproval</c>, and only on a type whose catalog row
    /// permits a bypass. The server checks both and refuses otherwise, so this being true is a request
    /// rather than a decision.
    /// </para>
    /// </summary>
    public bool RecordDirectly { get; set; }
}

public class GetEmployeeBankForEditOutput
{
    public CreateOrEditEmployeeBankDto EmployeeBank { get; set; }

    /// <summary>The employee the record belongs to, shown in the dialog.</summary>
    public string EmployeeCode { get; set; }
    public string EmployeeFullNameEn { get; set; }
}

/// <summary>The employees the dialog's Employee lookup offers (legacy: every employee).</summary>
public class GetEmployeeBankEmployeesInput
{
    /// <summary>Optional text matched against the employee's code and English and Arabic names.</summary>
    public string Filter { get; set; }
}

public class GetAllEmployeeBanksInput : PagedAndSortedResultRequestDto, IShouldNormalize
{
    public int? EmployeeId { get; set; }

    /// <summary>
    /// Optional text matched against the list columns: employee code and names, bank, country, account number,
    /// currency, IBAN and branch.
    /// </summary>
    public string Filter { get; set; }

    public void Normalize()
    {
        if (Sorting.IsNullOrWhiteSpace())
        {
            Sorting = "StartDate DESC";
        }
    }
}
