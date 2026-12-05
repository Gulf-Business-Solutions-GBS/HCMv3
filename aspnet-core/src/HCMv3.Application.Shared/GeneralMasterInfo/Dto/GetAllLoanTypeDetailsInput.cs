using Abp.Application.Services.Dto;
using Abp.Extensions;
using Abp.Runtime.Validation;

namespace HCMv3.GeneralMasterInfo.Dto;

/// <summary>
/// Paged/sorted input for listing loan type details (pure detail record: no Code/Name filter).
/// </summary>
public class GetAllLoanTypeDetailsInput : PagedAndSortedResultRequestDto, IShouldNormalize
{
    /// <summary>Only the details of this loan type, as listed under it on the Loan Type form. Null lists all.</summary>
    public int? LoanTypeId { get; set; }

    public void Normalize()
    {
        if (Sorting.IsNullOrWhiteSpace())
        {
            Sorting = "Id ASC";
        }
    }
}
