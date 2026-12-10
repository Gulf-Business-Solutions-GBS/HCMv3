using System;
using System.Globalization;
using System.Linq;
using System.Linq.Dynamic.Core;
using System.Threading.Tasks;
using Abp.Application.Services.Dto;
using Abp.Authorization;
using Abp.Domain.Entities;
using Abp.Domain.Repositories;
using Abp.Extensions;
using Abp.Linq.Extensions;
using Abp.UI;
using HCMv3.Authorization;
using HCMv3.GeneralMasterInfo;
using HCMv3.GeneralMasterInfo.Services;
using HCMv3.PayrollManagement;
using HCMv3.PersonnelAdministration.Dto;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HCMv3.PersonnelAdministration;

/// <summary>
/// Application service for <see cref="EmployeeAssetInvoice"/> (ported from legacy XAF EmployeeAssetInvoice
/// business object).
///
/// <para>
/// Everything legacy calculated is calculated here, on every save, and whatever the client sends for those
/// fields is ignored:
/// </para>
/// <list type="bullet">
/// <item><description><c>EmployeePlanAmount</c>: the asset allowance of the employee's sub group on the invoice
/// date, for the asset type's wage type.</description></item>
/// <item><description><c>DeductionAmount</c>: by the deduction mode of the <see cref="EmployeeAsset"/> covering
/// the invoice date -- None gives 0, Full gives the invoice amount, AboveAllowance gives invoice minus plan
/// (never below 0) -- rounded to 3 decimals.</description></item>
/// <item><description>Legacy <c>AddMobileDeduction</c>/<c>DeleteMobileDeduction</c>: with Deduct From Employee
/// ticked, the deduction is added to the <see cref="EmployeePayment"/> of that employee, the asset type's wage
/// type and the invoice date (created when there is none); an edit first takes the previous deduction back out,
/// and a delete takes it out.</description></item>
/// </list>
///
/// <para>
/// Two deliberate departures from legacy, both legacy defects: its "asset not assigned to employee" check
/// dereferenced the very record it had just found to be null, so the user got a null-reference error instead
/// of the message; and its delete took the deduction out of the payment even when Deduct From Employee was
/// never ticked, i.e. when nothing had been added.
/// </para>
/// </summary>
[AbpAuthorize(AppPermissions.Pages_PersonnelAdministration_EmployeeAssetInvoices)]
public class EmployeeAssetInvoicesAppService : HCMv3AppServiceBase, IEmployeeAssetInvoicesAppService
{
    private const int AmountDecimals = 3;

    private readonly IRepository<EmployeeAssetInvoice> _repository;
    private readonly IRepository<EmployeeAsset> _employeeAssetRepository;
    private readonly IRepository<Asset> _assetRepository;
    private readonly IRepository<Employee> _employeeRepository;
    private readonly IRepository<EmployeeOrgAssignment> _orgAssignmentRepository;
    private readonly IRepository<EmployeeSubGroupAssetAllowance> _assetAllowanceRepository;
    private readonly IRepository<EmployeePayment> _paymentRepository;
    private readonly ICurrencyService _currencyService;

    public EmployeeAssetInvoicesAppService(
        IRepository<EmployeeAssetInvoice> repository,
        IRepository<EmployeeAsset> employeeAssetRepository,
        IRepository<Asset> assetRepository,
        IRepository<Employee> employeeRepository,
        IRepository<EmployeeOrgAssignment> orgAssignmentRepository,
        IRepository<EmployeeSubGroupAssetAllowance> assetAllowanceRepository,
        IRepository<EmployeePayment> paymentRepository,
        ICurrencyService currencyService)
    {
        _repository = repository;
        _employeeAssetRepository = employeeAssetRepository;
        _assetRepository = assetRepository;
        _employeeRepository = employeeRepository;
        _orgAssignmentRepository = orgAssignmentRepository;
        _assetAllowanceRepository = assetAllowanceRepository;
        _paymentRepository = paymentRepository;
        _currencyService = currencyService;
    }

    [HttpPost]
    public async Task<PagedResultDto<EmployeeAssetInvoiceDto>> GetAll(GetAllEmployeeAssetInvoicesInput input)
    {
        input.Normalize();

        var query = _repository.GetAll()
            .Include(e => e.Employee)
            .Include(e => e.Asset)
            .WhereIf(input.EmployeeId.HasValue, e => e.EmployeeId == input.EmployeeId.Value)
            .WhereIf(!input.Filter.IsNullOrWhiteSpace(), e =>
                e.Employee.Code.Contains(input.Filter) ||
                e.Employee.FullNameEn.Contains(input.Filter) ||
                e.Employee.FullNameAr.Contains(input.Filter) ||
                e.Asset.Code.Contains(input.Filter) ||
                e.Asset.NameEn.Contains(input.Filter) ||
                e.Asset.NameAr.Contains(input.Filter));

        var totalCount = await query.CountAsync();

        var items = await query
            .OrderBy(input.Sorting)
            .PageBy(input)
            .ToListAsync();

        return new PagedResultDto<EmployeeAssetInvoiceDto>(totalCount, items.Select(ToDto).ToList());
    }

    public async Task<GetEmployeeAssetInvoiceForEditOutput> GetEmployeeAssetInvoiceForEdit(EntityDto input)
    {
        var entity = await _repository.GetAsync(input.Id);

        return new GetEmployeeAssetInvoiceForEditOutput
        {
            EmployeeAssetInvoice = new CreateOrEditEmployeeAssetInvoiceDto
            {
                Id = entity.Id,
                EmployeeId = entity.EmployeeId,
                AssetId = entity.AssetId,
                InvoiceDate = entity.InvoiceDate,
                InvoiceAmount = entity.InvoiceAmount,
                EmployeePlanAmount = entity.EmployeePlanAmount,
                DeductionAmount = entity.DeductionAmount,
                DeductFromEmployee = entity.DeductFromEmployee,
                Comments = entity.Comments
            }
        };
    }

    /// <summary>
    /// The two calculated amounts for what is on the form right now, so the form can show them as the user
    /// picks the asset, date and amount (legacy recalculated on each of those). Nothing is validated or saved:
    /// while the form is incomplete, or the asset is not assigned to the employee on that date, both are 0.
    /// </summary>
    [HttpPost]
    public async Task<EmployeeAssetInvoiceAmountsDto> CalculateAmounts(CalculateEmployeeAssetInvoiceAmountsInput input)
    {
        var result = new EmployeeAssetInvoiceAmountsDto();
        if (input.EmployeeId <= 0 || input.AssetId <= 0 || input.InvoiceDate == default)
        {
            return result;
        }

        var asset = await _assetRepository.GetAll()
            .Include(a => a.AssetType)
            .FirstOrDefaultAsync(a => a.Id == input.AssetId);
        if (asset?.AssetType == null)
        {
            return result;
        }

        var invoiceDate = input.InvoiceDate.Date;
        var employeeAsset = await FindEmployeeAssetAsync(input.EmployeeId, input.AssetId, invoiceDate);

        result.EmployeePlanAmount = await GetEmployeePlanAmountAsync(input.EmployeeId, asset.AssetType, invoiceDate);
        result.DeductionAmount = employeeAsset == null
            ? 0
            : CalculateDeductionAmount(employeeAsset.AssetDeductionMode, input.InvoiceAmount, result.EmployeePlanAmount);
        return result;
    }

    public async Task CreateOrEdit(CreateOrEditEmployeeAssetInvoiceDto input)
    {
        if (input.Id.HasValue)
        {
            await UpdateAsync(input);
        }
        else
        {
            await CreateAsync(input);
        }
    }

    [AbpAuthorize(AppPermissions.Pages_PersonnelAdministration_EmployeeAssetInvoices_Create)]
    protected virtual async Task CreateAsync(CreateOrEditEmployeeAssetInvoiceDto input)
    {
        var entity = MapToEntity(input, new EmployeeAssetInvoice());
        entity.TenantId = AbpSession.TenantId ?? 0;

        var asset = await ValidateAndCalculateAsync(entity);
        await AddDeductionToPaymentAsync(entity, asset);

        await _repository.InsertAsync(entity);
    }

    [AbpAuthorize(AppPermissions.Pages_PersonnelAdministration_EmployeeAssetInvoices_Edit)]
    protected virtual async Task UpdateAsync(CreateOrEditEmployeeAssetInvoiceDto input)
    {
        var entity = await _repository.GetAsync(input.Id.Value);

        // What the invoice put on the employee's payment last time, before this edit changes any of it.
        var previous = new PostedDeduction(entity);

        MapToEntity(input, entity);

        var asset = await ValidateAndCalculateAsync(entity);
        await RemoveDeductionFromPaymentAsync(previous);
        await AddDeductionToPaymentAsync(entity, asset);

        await _repository.UpdateAsync(entity);
    }

    [AbpAuthorize(AppPermissions.Pages_PersonnelAdministration_EmployeeAssetInvoices_Delete)]
    public async Task Delete(EntityDto input)
    {
        var entity = await _repository.GetAsync(input.Id);

        await RemoveDeductionFromPaymentAsync(new PostedDeduction(entity));
        await _repository.DeleteAsync(entity);
    }

    /// <summary>
    /// Legacy <c>PerformValidation</c>, in its order: the asset must have an asset type, no second invoice for
    /// the same employee and asset in the same month, and the asset must be assigned to the employee on the
    /// invoice date. Then the two calculated amounts are set on <paramref name="entity"/>.
    /// </summary>
    private async Task<Asset> ValidateAndCalculateAsync(EmployeeAssetInvoice entity)
    {
        if (entity.EmployeeId <= 0)
        {
            throw new UserFriendlyException(L("EmployeeCannotBeBlank"));
        }

        if (entity.InvoiceDate == default)
        {
            throw new UserFriendlyException(L("InvoiceDateCannotBeBlank"));
        }

        var asset = await _assetRepository.GetAll()
            .Include(a => a.AssetType)
            .FirstOrDefaultAsync(a => a.Id == entity.AssetId)
            ?? throw new EntityNotFoundException(typeof(Asset), entity.AssetId);

        if (asset.AssetType == null)
        {
            throw new UserFriendlyException(L("AssetTypeNotAssignedToAsset"));
        }

        var duplicate = await _repository.GetAll()
            .Include(e => e.Employee)
            .Where(e => e.Id != entity.Id && e.EmployeeId == entity.EmployeeId && e.AssetId == entity.AssetId
                && e.InvoiceDate.Month == entity.InvoiceDate.Month && e.InvoiceDate.Year == entity.InvoiceDate.Year)
            .OrderBy(e => e.Id)
            .FirstOrDefaultAsync();
        if (duplicate != null)
        {
            throw new UserFriendlyException(L(
                "EmployeeAssetInvoiceAlreadyExists",
                duplicate.InvoiceDate.ToString("MMM-yyyy", CultureInfo.InvariantCulture),
                DisplayName(duplicate.Employee),
                asset.NameEn,
                asset.AssetType.NameEn,
                duplicate.InvoiceDate.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture),
                duplicate.InvoiceAmount));
        }

        var employeeAsset = await FindEmployeeAssetAsync(entity.EmployeeId, entity.AssetId, entity.InvoiceDate);
        if (employeeAsset == null)
        {
            var employee = await _employeeRepository.FirstOrDefaultAsync(entity.EmployeeId);
            throw new UserFriendlyException(L(
                "AssetNotAssignedToEmployee",
                DisplayName(employee),
                asset.NameEn,
                asset.AssetType.NameEn));
        }

        entity.EmployeePlanAmount = await GetEmployeePlanAmountAsync(entity.EmployeeId, asset.AssetType, entity.InvoiceDate);
        entity.DeductionAmount = CalculateDeductionAmount(
            employeeAsset.AssetDeductionMode, entity.InvoiceAmount, entity.EmployeePlanAmount);

        return asset;
    }

    /// <summary>The assignment of this asset to this employee that covers <paramref name="date"/>, if any.</summary>
    private async Task<EmployeeAsset> FindEmployeeAssetAsync(int employeeId, int assetId, DateTime date)
    {
        return await _employeeAssetRepository.GetAll()
            .Where(e => e.EmployeeId == employeeId && e.AssetId == assetId
                && e.StartDate <= date && e.EndDate >= date)
            .OrderBy(e => e.Id)
            .FirstOrDefaultAsync();
    }

    /// <summary>
    /// Legacy <c>EmployeePlanAmount</c>: the employee's org assignment covering the invoice date gives the sub
    /// group; that sub group's asset allowance for the asset type's wage type gives the amount. 0 when the
    /// employee has no sub group on that date or the sub group has no such allowance.
    /// </summary>
    private async Task<double> GetEmployeePlanAmountAsync(int employeeId, AssetType assetType, DateTime date)
    {
        var subGroupId = await _orgAssignmentRepository.GetAll()
            .Where(a => a.EmployeeId == employeeId && a.StartDate <= date && a.EndDate >= date)
            .OrderBy(a => a.Id)
            .Select(a => a.EmployeeSubGroupId)
            .FirstOrDefaultAsync();
        if (!subGroupId.HasValue)
        {
            return 0;
        }

        var wageTypeId = assetType.WageTypeId;
        return await _assetAllowanceRepository.GetAll()
            .Where(a => a.EmployeeSubGroupId == subGroupId.Value && a.WageTypeId == wageTypeId)
            .OrderBy(a => a.Id)
            .Select(a => a.Amount)
            .FirstOrDefaultAsync();
    }

    /// <summary>Legacy <c>DeductionAmount</c>, by the assignment's deduction mode.</summary>
    internal static double CalculateDeductionAmount(AssetDeductionMode mode, double invoiceAmount, double planAmount)
    {
        switch (mode)
        {
            case AssetDeductionMode.Full:
                return Math.Round(invoiceAmount, AmountDecimals);
            case AssetDeductionMode.AboveAllowance:
                return invoiceAmount > planAmount ? Math.Round(invoiceAmount - planAmount, AmountDecimals) : 0;
            default:
                return 0;
        }
    }

    /// <summary>
    /// Legacy <c>AddMobileDeduction</c>, insert half: with Deduct From Employee ticked and something to deduct,
    /// add it to the employee's payment for the asset type's wage type on the invoice date, creating that
    /// payment when there is none.
    /// </summary>
    private async Task AddDeductionToPaymentAsync(EmployeeAssetInvoice entity, Asset asset)
    {
        var wageTypeId = asset.AssetType?.WageTypeId;
        if (!entity.DeductFromEmployee || entity.DeductionAmount == 0 || !wageTypeId.HasValue)
        {
            return;
        }

        var payment = await FindPaymentAsync(entity.EmployeeId, wageTypeId.Value, entity.InvoiceDate);
        if (payment == null)
        {
            payment = new EmployeePayment
            {
                TenantId = entity.TenantId,
                EmployeeId = entity.EmployeeId,
                WageTypeId = wageTypeId.Value,
                PaymentDate = entity.InvoiceDate,
                CurrencyId = (await _currencyService.GetDefaultCurrencyAsync())?.Id,
                Amount = Math.Round(entity.DeductionAmount, AmountDecimals)
            };
            await _paymentRepository.InsertAsync(payment);
            return;
        }

        payment.Amount = Math.Round(payment.Amount + entity.DeductionAmount, AmountDecimals);
        await _paymentRepository.UpdateAsync(payment);
    }

    /// <summary>
    /// Legacy <c>AddMobileDeduction</c> delete-previous half and <c>DeleteMobileDeduction</c>: take a deduction
    /// this invoice posted back out of the payment it went to. The payment row itself is kept, as in legacy,
    /// even when that leaves it at zero.
    /// </summary>
    private async Task RemoveDeductionFromPaymentAsync(PostedDeduction posted)
    {
        if (!posted.DeductFromEmployee || posted.DeductionAmount == 0)
        {
            return;
        }

        var wageTypeId = await _assetRepository.GetAll()
            .Where(a => a.Id == posted.AssetId)
            .Select(a => a.AssetType.WageTypeId)
            .FirstOrDefaultAsync();
        if (!wageTypeId.HasValue)
        {
            return;
        }

        var payment = await FindPaymentAsync(posted.EmployeeId, wageTypeId.Value, posted.InvoiceDate);
        if (payment == null)
        {
            return;
        }

        payment.Amount = Math.Round(payment.Amount - posted.DeductionAmount, AmountDecimals);
        await _paymentRepository.UpdateAsync(payment);
    }

    private async Task<EmployeePayment> FindPaymentAsync(int employeeId, int wageTypeId, DateTime paymentDate)
    {
        return await _paymentRepository.GetAll()
            .Where(p => p.EmployeeId == employeeId && p.WageTypeId == wageTypeId && p.PaymentDate == paymentDate)
            .OrderBy(p => p.Id)
            .FirstOrDefaultAsync();
    }

    /// <summary>Legacy <c>Employee.CodeWithFullNameEn</c>.</summary>
    private static string DisplayName(Employee employee)
    {
        return employee == null ? string.Empty : (employee.Code + " " + employee.FullNameEn).Trim();
    }

    private static EmployeeAssetInvoice MapToEntity(CreateOrEditEmployeeAssetInvoiceDto input, EmployeeAssetInvoice entity)
    {
        // EmployeePlanAmount and DeductionAmount are deliberately not taken from the input: they are calculated.
        entity.EmployeeId = input.EmployeeId;
        entity.AssetId = input.AssetId;
        entity.InvoiceDate = input.InvoiceDate.Date;
        entity.InvoiceAmount = input.InvoiceAmount;
        entity.DeductFromEmployee = input.DeductFromEmployee;
        entity.Comments = input.Comments;
        return entity;
    }

    private static EmployeeAssetInvoiceDto ToDto(EmployeeAssetInvoice entity)
    {
        return new EmployeeAssetInvoiceDto
        {
            Id = entity.Id,
            EmployeeId = entity.EmployeeId,
            EmployeeCode = entity.Employee?.Code,
            EmployeeFullNameEn = entity.Employee?.FullNameEn,
            AssetId = entity.AssetId,
            AssetNameEn = entity.Asset?.NameEn,
            InvoiceDate = entity.InvoiceDate,
            InvoiceAmount = entity.InvoiceAmount,
            EmployeePlanAmount = entity.EmployeePlanAmount,
            DeductionAmount = entity.DeductionAmount,
            DeductFromEmployee = entity.DeductFromEmployee,
            Comments = entity.Comments
        };
    }

    /// <summary>
    /// Legacy's <c>prev*</c> fields: what an invoice posted to the employee's payment as it was last saved.
    /// </summary>
    private sealed class PostedDeduction
    {
        public PostedDeduction(EmployeeAssetInvoice invoice)
        {
            EmployeeId = invoice.EmployeeId;
            AssetId = invoice.AssetId;
            InvoiceDate = invoice.InvoiceDate;
            DeductFromEmployee = invoice.DeductFromEmployee;
            DeductionAmount = invoice.DeductionAmount;
        }

        public int EmployeeId { get; }

        public int AssetId { get; }

        public DateTime InvoiceDate { get; }

        public bool DeductFromEmployee { get; }

        public double DeductionAmount { get; }
    }
}
