using System.Linq;
using System.Linq.Dynamic.Core;
using System.Threading.Tasks;
using Abp.Application.Services.Dto;
using Abp.Authorization;
using Abp.Domain.Repositories;
using Abp.Linq.Extensions;
using Abp.UI;
using HCMv3.Authorization;
using HCMv3.PayrollManagement.Dto;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HCMv3.PayrollManagement;

/// <summary>
/// Application service for the fixed pay-component wage type entry of an <see cref="EmployeeSubGroup"/>
/// (ported from legacy XAF EmployeeSubGroupPayment business object), listed separately and linked back via
/// <see cref="EmployeeSubGroupPayment.EmployeeSubGroupId"/>. Save applies the legacy <c>PerformValidation</c>
/// rules: wage type required, amount not zero, one entry per wage type per grade, and End-of-Service/Yearly
/// payments need an IncludeInCalculatedPay wage type while all other intervals need IncludeInBasicPay.
/// </summary>
[AbpAuthorize(AppPermissions.Pages_PayrollManagement_EmployeeSubGroupPayments)]
public class EmployeeSubGroupPaymentsAppService : HCMv3AppServiceBase, IEmployeeSubGroupPaymentsAppService
{
    private readonly IRepository<EmployeeSubGroupPayment> _employeeSubGroupPaymentRepository;
    private readonly IRepository<WageType> _wageTypeRepository;

    public EmployeeSubGroupPaymentsAppService(
        IRepository<EmployeeSubGroupPayment> employeeSubGroupPaymentRepository,
        IRepository<WageType> wageTypeRepository)
    {
        _employeeSubGroupPaymentRepository = employeeSubGroupPaymentRepository;
        _wageTypeRepository = wageTypeRepository;
    }

    [HttpPost]
    public async Task<PagedResultDto<EmployeeSubGroupPaymentDto>> GetAll(GetAllEmployeeSubGroupPaymentsInput input)
    {
        input.Normalize();

        var query = _employeeSubGroupPaymentRepository.GetAll()
            .Include(p => p.EmployeeSubGroup)
            .WhereIf(input.EmployeeSubGroupId.HasValue, p => p.EmployeeSubGroupId == input.EmployeeSubGroupId);

        var totalCount = await query.CountAsync();

        var items = await query
            .OrderBy(input.Sorting)
            .PageBy(input)
            .ToListAsync();

        var wageTypeNames = await WageTypeNameLookup.GetNamesAsync(_wageTypeRepository, items.Select(p => p.WageTypeId));

        return new PagedResultDto<EmployeeSubGroupPaymentDto>(
            totalCount,
            items.Select(p =>
            {
                var dto = ToDto(p);
                dto.WageTypeName = WageTypeNameLookup.NameOf(wageTypeNames, p.WageTypeId);
                return dto;
            }).ToList());
    }

    public async Task<GetEmployeeSubGroupPaymentForEditOutput> GetEmployeeSubGroupPaymentForEdit(EntityDto input)
    {
        var entity = await _employeeSubGroupPaymentRepository.GetAsync(input.Id);

        return new GetEmployeeSubGroupPaymentForEditOutput
        {
            EmployeeSubGroupPayment = ToCreateOrEditDto(entity)
        };
    }

    public async Task CreateOrEdit(CreateOrEditEmployeeSubGroupPaymentDto input)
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

    [AbpAuthorize(AppPermissions.Pages_PayrollManagement_EmployeeSubGroupPayments_Delete)]
    public async Task Delete(EntityDto input)
    {
        await _employeeSubGroupPaymentRepository.DeleteAsync(input.Id);
    }

    [AbpAuthorize(AppPermissions.Pages_PayrollManagement_EmployeeSubGroupPayments_Create)]
    protected virtual async Task CreateAsync(CreateOrEditEmployeeSubGroupPaymentDto input)
    {
        var entity = MapToEntity(input, new EmployeeSubGroupPayment());
        entity.TenantId = AbpSession.TenantId ?? 0;

        await ValidateAsync(entity);

        await _employeeSubGroupPaymentRepository.InsertAsync(entity);
    }

    [AbpAuthorize(AppPermissions.Pages_PayrollManagement_EmployeeSubGroupPayments_Edit)]
    protected virtual async Task UpdateAsync(CreateOrEditEmployeeSubGroupPaymentDto input)
    {
        var entity = await _employeeSubGroupPaymentRepository.GetAsync(input.Id.Value);
        entity = MapToEntity(input, entity);

        await ValidateAsync(entity);

        await _employeeSubGroupPaymentRepository.UpdateAsync(entity);
    }

    /// <summary>
    /// Legacy <c>EmployeeSubGroupPayment.PerformValidation</c> parity.
    /// </summary>
    private async Task ValidateAsync(EmployeeSubGroupPayment entity)
    {
        if (!entity.WageTypeId.HasValue)
        {
            throw new UserFriendlyException(L("RequiredField", L("WageType")));
        }

        if (entity.Amount == 0)
        {
            throw new UserFriendlyException(L("AmountCannotBeZero"));
        }

        var duplicate = await _employeeSubGroupPaymentRepository.GetAll()
            .AnyAsync(p => p.Id != entity.Id &&
                           p.EmployeeSubGroupId == entity.EmployeeSubGroupId &&
                           p.WageTypeId == entity.WageTypeId);
        if (duplicate)
        {
            throw new UserFriendlyException(L("WageTypeAlreadyExists"));
        }

        var wageType = await _wageTypeRepository.FirstOrDefaultAsync(entity.WageTypeId.Value);
        if (wageType == null)
        {
            throw new UserFriendlyException(L("RequiredField", L("WageType")));
        }

        var isCalculatedPayInterval = entity.PayInterval == PayInterval.EndOfService ||
                                      entity.PayInterval == PayInterval.Yearly;
        if (isCalculatedPayInterval && !wageType.IncludeInCalculatedPay)
        {
            throw new UserFriendlyException(L("SubGroupPaymentWageTypeMustBeIncludeInCalculatedPay"));
        }

        if (!isCalculatedPayInterval && !wageType.IncludeInBasicPay)
        {
            throw new UserFriendlyException(L("SubGroupPaymentWageTypeMustBeIncludeInBasicPay"));
        }
    }

    private static EmployeeSubGroupPayment MapToEntity(CreateOrEditEmployeeSubGroupPaymentDto input, EmployeeSubGroupPayment entity)
    {
        entity.EmployeeSubGroupId = input.EmployeeSubGroupId;
        entity.WageTypeId = input.WageTypeId;
        entity.Amount = input.Amount;
        entity.PayInterval = input.PayInterval;
        entity.PayMonth = input.PayMonth;

        return entity;
    }

    private static EmployeeSubGroupPaymentDto ToDto(EmployeeSubGroupPayment entity)
    {
        return new EmployeeSubGroupPaymentDto
        {
            Id = entity.Id,
            EmployeeSubGroupId = entity.EmployeeSubGroupId,
            EmployeeSubGroupName = entity.EmployeeSubGroup?.NameEn,
            WageTypeId = entity.WageTypeId,
            Amount = entity.Amount,
            PayInterval = entity.PayInterval,
            PayMonth = entity.PayMonth
        };
    }

    private static CreateOrEditEmployeeSubGroupPaymentDto ToCreateOrEditDto(EmployeeSubGroupPayment entity)
    {
        return new CreateOrEditEmployeeSubGroupPaymentDto
        {
            Id = entity.Id,
            EmployeeSubGroupId = entity.EmployeeSubGroupId,
            WageTypeId = entity.WageTypeId,
            Amount = entity.Amount,
            PayInterval = entity.PayInterval,
            PayMonth = entity.PayMonth
        };
    }
}
