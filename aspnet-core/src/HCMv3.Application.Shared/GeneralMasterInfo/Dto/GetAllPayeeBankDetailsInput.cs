using Abp.Application.Services.Dto;
using Abp.Extensions;
using Abp.Runtime.Validation;

namespace HCMv3.GeneralMasterInfo.Dto;

/// <summary>
/// Paged/sorted input for listing payee bank details (pure detail record: no Code/Name filter).
/// </summary>
public class GetAllPayeeBankDetailsInput : PagedAndSortedResultRequestDto, IShouldNormalize
{
    /// <summary>Only this bank's details: the Bank screen lists its own payee banks.</summary>
    public int? BankId { get; set; }

    public void Normalize()
    {
        if (Sorting.IsNullOrWhiteSpace())
        {
            Sorting = "Id ASC";
        }
    }
}
