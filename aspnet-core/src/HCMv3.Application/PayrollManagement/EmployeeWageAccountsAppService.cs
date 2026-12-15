using System;
using System.Collections.Generic;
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
using HCMv3.GeneralMasterInfo.Dto;
using HCMv3.PayrollManagement.Dto;
using HCMv3.PersonnelAdministration;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HCMv3.PayrollManagement;

/// <summary>
/// "WageAccount Assignment" (legacy XAF <c>EmployeeWageAccount</c>): the Finance Posting Management list of every
/// employee, and the Wage Accounts section of each employee's record. Validation and EndDate chaining are in
/// <see cref="EmployeeWageAccountManager"/>; the Copy action is legacy <c>ObjectCopyController</c>'s
/// "Copy WageAccount Assignment".
/// </summary>
[AbpAuthorize(AppPermissions.Pages_PayrollManagement_EmployeeWageAccounts)]
public class EmployeeWageAccountsAppService : HCMv3AppServiceBase, IEmployeeWageAccountsAppService
{
    private static readonly DateTime InfiniteEndDate = EmployeeWageAccountManager.InfiniteEndDate;

    private readonly IRepository<EmployeeWageAccount> _repository;
    private readonly IRepository<Employee> _employeeRepository;
    private readonly IRepository<WageType> _wageTypeRepository;
    private readonly EmployeeWageAccountManager _manager;

    public EmployeeWageAccountsAppService(
        IRepository<EmployeeWageAccount> repository,
        IRepository<Employee> employeeRepository,
        IRepository<WageType> wageTypeRepository,
        EmployeeWageAccountManager manager)
    {
        _repository = repository;
        _employeeRepository = employeeRepository;
        _wageTypeRepository = wageTypeRepository;
        _manager = manager;
    }

    [HttpPost]
    public async Task<PagedResultDto<EmployeeWageAccountDto>> GetAll(GetAllEmployeeWageAccountsInput input)
    {
        input.Normalize();
        var filter = input.Filter?.Trim();

        var query = _repository.GetAll()
            .Include(a => a.Employee)
            .Include(a => a.WageType)
            .Include(a => a.AccountInfo)
            .Include(a => a.OffsetAccountInfo)
            .WhereIf(input.EmployeeId.HasValue, a => a.EmployeeId == input.EmployeeId)
            .WhereIf(input.WageTypeId.HasValue, a => a.WageTypeId == input.WageTypeId)
            .WhereIf(!filter.IsNullOrWhiteSpace(), a =>
                a.Employee.Code.Contains(filter) ||
                a.Employee.FullNameEn.Contains(filter) ||
                a.Employee.FullNameAr.Contains(filter) ||
                a.WageType.Code.Contains(filter) ||
                a.WageType.NameEn.Contains(filter) ||
                a.AccountInfo.Code.Contains(filter) ||
                a.AccountInfo.NameEn.Contains(filter));

        var totalCount = await query.CountAsync();

        var items = await query
            .OrderBy(input.Sorting)
            .PageBy(input)
            .ToListAsync();

        return new PagedResultDto<EmployeeWageAccountDto>(totalCount, items.Select(ToDto).ToList());
    }

    public async Task<GetEmployeeWageAccountForEditOutput> GetEmployeeWageAccountForEdit(EntityDto input)
    {
        var entity = await _repository.GetAll()
                         .Include(a => a.Employee)
                         .FirstOrDefaultAsync(a => a.Id == input.Id)
                     ?? throw new EntityNotFoundException(typeof(EmployeeWageAccount), input.Id);

        return new GetEmployeeWageAccountForEditOutput
        {
            EmployeeWageAccount = ToCreateOrEditDto(entity),
            EmployeeCode = entity.Employee?.Code,
            EmployeeFullNameEn = entity.Employee?.FullNameEn
        };
    }

    public async Task CreateOrEdit(CreateOrEditEmployeeWageAccountDto input)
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

    [AbpAuthorize(AppPermissions.Pages_PayrollManagement_EmployeeWageAccounts_Create)]
    protected virtual async Task CreateAsync(CreateOrEditEmployeeWageAccountDto input)
    {
        var entity = MapToEntity(input, new EmployeeWageAccount());
        entity.TenantId = AbpSession.TenantId ?? 0;
        entity.EndDate = InfiniteEndDate;

        await _manager.ValidateAsync(entity);

        await _repository.InsertAsync(entity);
        await CurrentUnitOfWork.SaveChangesAsync();

        await _manager.SetEndDatesAsync(entity.EmployeeId, entity.WageTypeId);
    }

    [AbpAuthorize(AppPermissions.Pages_PayrollManagement_EmployeeWageAccounts_Edit)]
    protected virtual async Task UpdateAsync(CreateOrEditEmployeeWageAccountDto input)
    {
        var entity = await _repository.GetAsync(input.Id.Value);
        var previousEmployeeId = entity.EmployeeId;
        var previousWageTypeId = entity.WageTypeId;

        entity = MapToEntity(input, entity);

        await _manager.ValidateAsync(entity);
        await _repository.UpdateAsync(entity);
        await CurrentUnitOfWork.SaveChangesAsync();

        await _manager.SetEndDatesAsync(entity.EmployeeId, entity.WageTypeId);

        // Moved to another employee or wage type: the rows it left behind close up again (legacy prevEmployee /
        // prevWageType).
        if (previousEmployeeId != entity.EmployeeId || previousWageTypeId != entity.WageTypeId)
        {
            await _manager.SetEndDatesAsync(previousEmployeeId, previousWageTypeId);
        }
    }

    [AbpAuthorize(AppPermissions.Pages_PayrollManagement_EmployeeWageAccounts_Delete)]
    public async Task Delete(EntityDto input)
    {
        var entity = await _repository.GetAsync(input.Id);
        var employeeId = entity.EmployeeId;
        var wageTypeId = entity.WageTypeId;

        await _repository.DeleteAsync(entity);
        await CurrentUnitOfWork.SaveChangesAsync();

        await _manager.SetEndDatesAsync(employeeId, wageTypeId);
    }

    /// <summary>Legacy's employee lookup has no criteria: every employee of the tenant is offered.</summary>
    [HttpPost]
    public async Task<ListResultDto<SimpleLookupDto>> GetEmployeesForLookup(GetEmployeeWageAccountEmployeesInput input)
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

    /// <summary>
    /// Legacy <c>EmployeeWageAccountCopy</c> lookups. From Wage Type: wage types already on a wage account row,
    /// arrear wage types left out. To Wage Type: not arrear, not a time type, and included in FI posting.
    /// </summary>
    public async Task<GetEmployeeWageAccountCopyLookupsOutput> GetCopyLookups()
    {
        var usedWageTypeIds = _repository.GetAll().Select(a => a.WageTypeId);

        var from = await _wageTypeRepository.GetAll()
            .Where(w => !w.IncludeInArrearPay && usedWageTypeIds.Contains(w.Id))
            .OrderBy(w => w.PayrollOrder)
            .Select(w => new SimpleLookupDto { Id = w.Id, Code = w.Code, NameEn = w.NameEn, NameAr = w.NameAr })
            .ToListAsync();

        var to = await _wageTypeRepository.GetAll()
            .Where(w => !w.IncludeInArrearPay && w.BillingType != BillingType.TimeType && w.IncludeInFIPosting)
            .OrderBy(w => w.PayrollOrder)
            .Select(w => new SimpleLookupDto { Id = w.Id, Code = w.Code, NameEn = w.NameEn, NameAr = w.NameAr })
            .ToListAsync();

        return new GetEmployeeWageAccountCopyLookupsOutput { FromWageTypes = from, ToWageTypes = to };
    }

    /// <summary>
    /// Legacy "Copy WageAccount Assignment". Only open rows (ending 31/12/9999) are copied, and a row the target
    /// already has open is skipped.
    /// <list type="bullet">
    /// <item><description>By Employee: From Employee's rows, in payroll order, go to To Employee from To Effective
    /// Date. "Already has" means same wage type, account and cost elements.</description></item>
    /// <item><description>By Wage Type: every employee's From Wage Type rows go to To Wage Type, keeping their
    /// effective date, and also to the arrear wage type whose source is To Wage Type, when there is one. "Already
    /// has" means same wage type and cost elements.</description></item>
    /// </list>
    /// Every new row goes through the screen's own checks and EndDate chaining; one failure undoes the whole copy.
    /// </summary>
    [AbpAuthorize(AppPermissions.Pages_PayrollManagement_EmployeeWageAccounts_Create)]
    public async Task<CopyEmployeeWageAccountsOutput> Copy(CopyEmployeeWageAccountsInput input)
    {
        var created = input.CopyType == EmployeeWageAccountCopyType.Employee
            ? await CopyByEmployeeAsync(input)
            : await CopyByWageTypeAsync(input);

        return new CopyEmployeeWageAccountsOutput { CreatedCount = created };
    }

    private async Task<int> CopyByEmployeeAsync(CopyEmployeeWageAccountsInput input)
    {
        if (!input.FromEmployeeId.HasValue || input.FromEmployeeId <= 0)
        {
            throw new UserFriendlyException(L("FromEmployeeCannotBeBlank"));
        }

        if (!input.ToEmployeeId.HasValue || input.ToEmployeeId <= 0)
        {
            throw new UserFriendlyException(L("ToEmployeeCannotBeBlank"));
        }

        if (!input.ToEffectiveDate.HasValue || input.ToEffectiveDate.Value == default)
        {
            throw new UserFriendlyException(L("ToEffectiveDateCannotBeBlank"));
        }

        var sources = await _repository.GetAll()
            .Where(a => a.EndDate == InfiniteEndDate && a.EmployeeId == input.FromEmployeeId.Value)
            .OrderBy(a => a.WageType.PayrollOrder)
            .ToListAsync();

        var created = 0;
        foreach (var source in sources)
        {
            var copy = CopyOf(source, input.ToEmployeeId.Value, source.WageTypeId, input.ToEffectiveDate.Value.Date);
            if (await AddIfNotOpenAsync(copy, matchAccount: true))
            {
                created++;
            }
        }

        return created;
    }

    private async Task<int> CopyByWageTypeAsync(CopyEmployeeWageAccountsInput input)
    {
        if (!input.FromWageTypeId.HasValue || input.FromWageTypeId <= 0)
        {
            throw new UserFriendlyException(L("FromWageTypeCannotBeBlank"));
        }

        if (!input.ToWageTypeId.HasValue || input.ToWageTypeId <= 0)
        {
            throw new UserFriendlyException(L("ToWageTypeCannotBeBlank"));
        }

        var toWageTypeId = input.ToWageTypeId.Value;
        var arrearWageTypeId = await _wageTypeRepository.GetAll()
            .Where(w => w.ArrearSourceWageTypeId == toWageTypeId)
            .OrderBy(w => w.Id)
            .Select(w => (int?)w.Id)
            .FirstOrDefaultAsync();

        var sources = await _repository.GetAll()
            .Where(a => a.EndDate == InfiniteEndDate && a.WageTypeId == input.FromWageTypeId.Value)
            .ToListAsync();

        var created = 0;
        foreach (var source in sources)
        {
            if (await AddIfNotOpenAsync(CopyOf(source, source.EmployeeId, toWageTypeId, source.StartDate), matchAccount: false))
            {
                created++;
            }

            if (arrearWageTypeId.HasValue &&
                await AddIfNotOpenAsync(CopyOf(source, source.EmployeeId, arrearWageTypeId.Value, source.StartDate), matchAccount: false))
            {
                created++;
            }
        }

        return created;
    }

    private EmployeeWageAccount CopyOf(EmployeeWageAccount source, int employeeId, int wageTypeId, DateTime startDate)
    {
        return new EmployeeWageAccount
        {
            TenantId = AbpSession.TenantId ?? source.TenantId,
            EmployeeId = employeeId,
            WageTypeId = wageTypeId,
            StartDate = startDate,
            EndDate = InfiniteEndDate,
            AccountInfoId = source.AccountInfoId,
            OffsetAccountInfoId = source.OffsetAccountInfoId,
            CostElement1Id = source.CostElement1Id,
            CostElement2Id = source.CostElement2Id,
            CostElement3Id = source.CostElement3Id,
            CostElement4Id = source.CostElement4Id,
            CostElement5Id = source.CostElement5Id,
            CostElement6Id = source.CostElement6Id,
            CostElement7Id = source.CostElement7Id,
            CostPercentage = source.CostPercentage,
            MergeOffsetAccount = source.MergeOffsetAccount
        };
    }

    /// <summary>Adds the row unless the employee already has an open one like it; true when added.</summary>
    private async Task<bool> AddIfNotOpenAsync(EmployeeWageAccount row, bool matchAccount)
    {
        var exists = await _repository.GetAll()
            .AnyAsync(a => a.EndDate == InfiniteEndDate &&
                           a.EmployeeId == row.EmployeeId &&
                           a.WageTypeId == row.WageTypeId &&
                           (!matchAccount || a.AccountInfoId == row.AccountInfoId) &&
                           a.CostElement1Id == row.CostElement1Id &&
                           a.CostElement2Id == row.CostElement2Id &&
                           a.CostElement3Id == row.CostElement3Id &&
                           a.CostElement4Id == row.CostElement4Id &&
                           a.CostElement5Id == row.CostElement5Id &&
                           a.CostElement6Id == row.CostElement6Id &&
                           a.CostElement7Id == row.CostElement7Id);
        if (exists)
        {
            return false;
        }

        await _manager.ValidateAsync(row);
        await _repository.InsertAsync(row);
        await CurrentUnitOfWork.SaveChangesAsync();
        await _manager.SetEndDatesAsync(row.EmployeeId, row.WageTypeId);
        await CurrentUnitOfWork.SaveChangesAsync();
        return true;
    }

    private static EmployeeWageAccount MapToEntity(CreateOrEditEmployeeWageAccountDto input, EmployeeWageAccount entity)
    {
        entity.EmployeeId = input.EmployeeId;
        entity.WageTypeId = input.WageTypeId;
        entity.StartDate = input.StartDate.Date;
        entity.AccountInfoId = input.AccountInfoId;
        entity.OffsetAccountInfoId = input.OffsetAccountInfoId;
        entity.CostElement1Id = input.CostElement1Id;
        entity.CostElement2Id = input.CostElement2Id;
        entity.CostElement3Id = input.CostElement3Id;
        entity.CostElement4Id = input.CostElement4Id;
        entity.CostElement5Id = input.CostElement5Id;
        entity.CostElement6Id = input.CostElement6Id;
        entity.CostElement7Id = input.CostElement7Id;
        entity.CostPercentage = input.CostPercentage;
        entity.MergeOffsetAccount = input.MergeOffsetAccount;

        return entity;
    }

    private static EmployeeWageAccountDto ToDto(EmployeeWageAccount entity)
    {
        return new EmployeeWageAccountDto
        {
            Id = entity.Id,
            EmployeeId = entity.EmployeeId,
            EmployeeCode = entity.Employee?.Code,
            EmployeeName = entity.Employee?.FullNameEn,
            WageTypeId = entity.WageTypeId,
            WageTypeName = entity.WageType?.NameEn,
            StartDate = entity.StartDate,
            EndDate = entity.EndDate,
            AccountInfoId = entity.AccountInfoId,
            AccountInfoCode = entity.AccountInfo?.Code,
            AccountInfoName = entity.AccountInfo?.NameEn,
            OffsetAccountInfoId = entity.OffsetAccountInfoId,
            OffsetAccountInfoCode = entity.OffsetAccountInfo?.Code,
            OffsetAccountInfoName = entity.OffsetAccountInfo?.NameEn,
            CostElement1Id = entity.CostElement1Id,
            CostElement2Id = entity.CostElement2Id,
            CostElement3Id = entity.CostElement3Id,
            CostElement4Id = entity.CostElement4Id,
            CostElement5Id = entity.CostElement5Id,
            CostElement6Id = entity.CostElement6Id,
            CostElement7Id = entity.CostElement7Id,
            CostPercentage = entity.CostPercentage,
            MergeOffsetAccount = entity.MergeOffsetAccount
        };
    }

    private static CreateOrEditEmployeeWageAccountDto ToCreateOrEditDto(EmployeeWageAccount entity)
    {
        return new CreateOrEditEmployeeWageAccountDto
        {
            Id = entity.Id,
            EmployeeId = entity.EmployeeId,
            WageTypeId = entity.WageTypeId,
            StartDate = entity.StartDate,
            AccountInfoId = entity.AccountInfoId,
            OffsetAccountInfoId = entity.OffsetAccountInfoId,
            CostElement1Id = entity.CostElement1Id,
            CostElement2Id = entity.CostElement2Id,
            CostElement3Id = entity.CostElement3Id,
            CostElement4Id = entity.CostElement4Id,
            CostElement5Id = entity.CostElement5Id,
            CostElement6Id = entity.CostElement6Id,
            CostElement7Id = entity.CostElement7Id,
            CostPercentage = entity.CostPercentage,
            MergeOffsetAccount = entity.MergeOffsetAccount
        };
    }
}
