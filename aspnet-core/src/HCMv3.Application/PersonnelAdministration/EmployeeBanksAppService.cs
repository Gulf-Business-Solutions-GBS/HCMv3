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
using HCMv3.GeneralMasterInfo.Dto;
using HCMv3.PersonnelAdministration.Dto;
using HCMv3.PersonnelAdministration.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using HCMv3.Workflow.Services;
using HCMv3.PersonnelAdministration.Workflow;

namespace HCMv3.PersonnelAdministration;

/// <summary>
/// Application service for <see cref="EmployeeBank"/> (ported from legacy XAF EmployeeBank business
/// object, Wave 4 deferred bucket). Ports the validation (Employee/StartDate required, Bank required when
/// PaymentType == Bank, no duplicate StartDate per employee) and the legacy end-date cascade: the End Date is
/// never entered, <see cref="EmployeeBankEndDateChain"/> recomputes it for all the employee's records on every
/// save and delete.
/// </summary>
[AbpAuthorize(AppPermissions.Pages_PersonnelAdministration_EmployeeBanks)]
public class EmployeeBanksAppService : HCMv3AppServiceBase, IEmployeeBanksAppService
{
    private readonly IRepository<EmployeeBank> _repository;
    private readonly IRepository<Employee> _employeeRepository;
    private readonly IAdminTransactionSubmitter _transactionSubmitter;
    private readonly EmployeeBankEndDateChain _endDateChain;

    public EmployeeBanksAppService(IRepository<EmployeeBank> repository,
        IRepository<Employee> employeeRepository,
        IAdminTransactionSubmitter transactionSubmitter,
        EmployeeBankEndDateChain endDateChain)
    {
        _transactionSubmitter = transactionSubmitter;
        _repository = repository;
        _employeeRepository = employeeRepository;
        _endDateChain = endDateChain;
    }

    [HttpPost]
    public async Task<PagedResultDto<EmployeeBankDto>> GetAll(GetAllEmployeeBanksInput input)
    {
        input.Normalize();
        var filter = input.Filter?.Trim();

        var query = _repository.GetAll()
            .Include(e => e.Employee)
            .Include(e => e.Bank)
            .Include(e => e.BankCountry)
            .Include(e => e.PaymentCurrency)
            .Include(e => e.PayerBank)
            .WhereIf(input.EmployeeId.HasValue, e => e.EmployeeId == input.EmployeeId.Value)
            .WhereIf(!filter.IsNullOrWhiteSpace(), e =>
                e.Employee.Code.Contains(filter) ||
                e.Employee.FullNameEn.Contains(filter) ||
                e.Employee.FullNameAr.Contains(filter) ||
                e.Bank.NameEn.Contains(filter) ||
                e.BankCountry.NameEn.Contains(filter) ||
                e.PaymentCurrency.NameEn.Contains(filter) ||
                e.AccountNum.Contains(filter) ||
                e.IBAN.Contains(filter) ||
                e.BankBranch.Contains(filter));

        var totalCount = await query.CountAsync();

        var items = await query
            .OrderBy(input.Sorting)
            .PageBy(input)
            .ToListAsync();

        return new PagedResultDto<EmployeeBankDto>(totalCount, items.Select(ToDto).ToList());
    }

    public async Task<GetEmployeeBankForEditOutput> GetEmployeeBankForEdit(EntityDto input)
    {
        var entity = await _repository.GetAll()
            .Include(e => e.Employee)
            .FirstOrDefaultAsync(e => e.Id == input.Id)
            ?? throw new EntityNotFoundException(typeof(EmployeeBank), input.Id);

        return new GetEmployeeBankForEditOutput
        {
            EmployeeBank = new CreateOrEditEmployeeBankDto
            {
                Id = entity.Id,
                EmployeeId = entity.EmployeeId,
                BankId = entity.BankId,
                StartDate = entity.StartDate,
                BankCountryId = entity.BankCountryId,
                PaymentType = entity.PaymentType,
                AccountNum = entity.AccountNum,
                PaymentCurrencyId = entity.PaymentCurrencyId,
                IBAN = entity.IBAN,
                BankBranch = entity.BankBranch,
                PayerBankId = entity.PayerBankId
            },
            EmployeeCode = entity.Employee?.Code,
            EmployeeFullNameEn = entity.Employee?.FullNameEn
        };
    }

    public async Task CreateOrEdit(CreateOrEditEmployeeBankDto input)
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

    [AbpAuthorize(AppPermissions.Pages_PersonnelAdministration_EmployeeBanks_Create)]
    protected virtual async Task CreateAsync(CreateOrEditEmployeeBankDto input)
    {
        var entity = MapToEntity(input, new EmployeeBank());
        entity.TenantId = AbpSession.TenantId ?? 0;

        await ValidateEntityAsync(entity);
        // Routed for approval when the catalog says so, and simply filed when it does not -- the same
        // question the self-service form asks, so the answer no longer depends on which screen was used.
        // recordDirectly is refused unless the type permits a bypass AND the user holds the permission.
        await _transactionSubmitter.CreateAndSubmitAsync(
            _repository,
            entity,
            BankWorkflowTransactionHandler.BankRequestType,
            "BANK",
            null,
            input.RecordDirectly);

        await _endDateChain.RecalculateAsync(entity.EmployeeId);
    }

    [AbpAuthorize(AppPermissions.Pages_PersonnelAdministration_EmployeeBanks_Edit)]
    protected virtual async Task UpdateAsync(CreateOrEditEmployeeBankDto input)
    {
        var entity = await _repository.GetAsync(input.Id.Value);
        var previousEmployeeId = entity.EmployeeId;
        MapToEntity(input, entity);

        await ValidateEntityAsync(entity);
        await _repository.UpdateAsync(entity);

        await _endDateChain.RecalculateAsync(entity.EmployeeId);
        if (previousEmployeeId != entity.EmployeeId)
        {
            await _endDateChain.RecalculateAsync(previousEmployeeId);
        }
    }

    [AbpAuthorize(AppPermissions.Pages_PersonnelAdministration_EmployeeBanks_Delete)]
    public async Task Delete(EntityDto input)
    {
        var entity = await _repository.GetAsync(input.Id);
        await _repository.DeleteAsync(entity);

        await _endDateChain.RecalculateAsync(entity.EmployeeId);
    }

    /// <summary>Legacy's Employee lookup has no criteria: every employee of the tenant is offered.</summary>
    [HttpPost]
    public async Task<ListResultDto<SimpleLookupDto>> GetEmployeesForLookup(GetEmployeeBankEmployeesInput input)
    {
        var filter = input?.Filter?.Trim();

        var items = await _employeeRepository.GetAll()
            .WhereIf(!filter.IsNullOrWhiteSpace(), e =>
                e.Code.Contains(filter) ||
                e.FullNameEn.Contains(filter) ||
                e.FullNameAr.Contains(filter))
            .OrderBy(e => e.Code.Length)
            .ThenBy(e => e.Code)
            .Select(e => new SimpleLookupDto
            {
                Id = e.Id,
                Code = e.Code,
                NameEn = e.FullNameEn,
                NameAr = e.FullNameAr
            })
            .ToListAsync();

        return new ListResultDto<SimpleLookupDto>(items);
    }

    private async Task ValidateEntityAsync(EmployeeBank entity)
    {
        if (entity.EmployeeId <= 0)
        {
            throw new UserFriendlyException(L("EmployeeCannotBeBlank"));
        }

        if (entity.PaymentType == PaymentType.Bank && entity.BankId == null)
        {
            throw new UserFriendlyException(L("EmployeeBankBankRequiredForBankPaymentType"));
        }

        var hasDuplicate = await _repository.GetAll()
            .AnyAsync(e => e.Id != entity.Id && e.EmployeeId == entity.EmployeeId && e.StartDate == entity.StartDate);
        if (hasDuplicate)
        {
            throw new UserFriendlyException(L("DuplicateRecordFound"));
        }
    }

    private static EmployeeBank MapToEntity(CreateOrEditEmployeeBankDto input, EmployeeBank entity)
    {
        entity.EmployeeId = input.EmployeeId;
        entity.BankId = input.BankId;
        entity.StartDate = input.StartDate.Date;
        if (entity.EndDate == default)
        {
            // Placeholder until the end-date chain runs after the save.
            entity.EndDate = EmployeeBankEndDateChain.OpenEnded;
        }
        entity.BankCountryId = input.BankCountryId;
        entity.PaymentType = input.PaymentType;
        entity.AccountNum = input.AccountNum;
        entity.PaymentCurrencyId = input.PaymentCurrencyId;
        entity.IBAN = input.IBAN;
        entity.BankBranch = input.BankBranch;
        entity.PayerBankId = input.PayerBankId;
        return entity;
    }

    private static EmployeeBankDto ToDto(EmployeeBank entity)
    {
        return new EmployeeBankDto
        {
            Id = entity.Id,
            EmployeeId = entity.EmployeeId,
            EmployeeCode = entity.Employee?.Code,
            EmployeeFullNameEn = entity.Employee?.FullNameEn,
            BankId = entity.BankId,
            BankNameEn = entity.Bank?.NameEn,
            StartDate = entity.StartDate,
            EndDate = entity.EndDate,
            BankCountryId = entity.BankCountryId,
            BankCountryNameEn = entity.BankCountry?.NameEn,
            PaymentType = entity.PaymentType,
            AccountNum = entity.AccountNum,
            PaymentCurrencyId = entity.PaymentCurrencyId,
            PaymentCurrencyNameEn = entity.PaymentCurrency?.NameEn,
            IBAN = entity.IBAN,
            BankBranch = entity.BankBranch,
            PayerBankId = entity.PayerBankId,
            PayerBankNameEn = entity.PayerBank?.NameEn
        };
    }
}
