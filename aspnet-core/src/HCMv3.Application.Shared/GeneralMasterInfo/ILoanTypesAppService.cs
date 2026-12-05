using System.Threading.Tasks;
using Abp.Application.Services;
using Abp.Application.Services.Dto;
using HCMv3.GeneralMasterInfo.Dto;

namespace HCMv3.GeneralMasterInfo;

public interface ILoanTypesAppService : IApplicationService
{
    Task<PagedResultDto<LoanTypeDto>> GetAll(GetAllLoanTypesInput input);

    Task<GetLoanTypeForEditOutput> GetLoanTypeForEdit(EntityDto input);

    /// <summary>
    /// Saves the loan type and returns its id, so a loan type just added can have its details (wage type
    /// percentages) recorded under it without closing the dialog.
    /// </summary>
    Task<int> CreateOrEdit(CreateOrEditLoanTypeDto input);

    Task Delete(EntityDto input);

    /// <summary>
    /// The wage types a loan type may recover through: legacy <c>LoanType.LoanDedWageType</c>. The input's id is
    /// the loan type's current wage type, listed even if it no longer passes the filter.
    /// </summary>
    Task<ListResultDto<LoanDeductionWageTypeDto>> GetDeductionWageTypes(NullableIdDto input);

    /// <summary>
    /// Copy Loan Type (legacy <c>ObjectCopyController</c> "Copy LoanType"): a new loan type with the source's
    /// settings and wage-type percentages, linked to the same wage type or to a new copy of it. Returns the new id.
    /// </summary>
    Task<int> Copy(CopyLoanTypeInput input);
}
