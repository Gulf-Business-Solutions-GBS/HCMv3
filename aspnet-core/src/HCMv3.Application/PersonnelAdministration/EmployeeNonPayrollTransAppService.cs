using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Dynamic.Core;
using System.Threading.Tasks;
using Abp.Application.Services.Dto;
using Abp.Authorization;
using Abp.Authorization.Users;
using Abp.Domain.Entities;
using Abp.Domain.Repositories;
using Abp.Extensions;
using Abp.Linq.Extensions;
using Abp.Timing;
using Abp.UI;
using HCMv3.Authorization;
using HCMv3.GeneralMasterInfo.Dto;
using HCMv3.GeneralMasterInfo.Services;
using HCMv3.PersonnelAdministration.Dto;
using HCMv3.PersonnelAdministration.Services;
using HCMv3.SystemSecurity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HCMv3.PersonnelAdministration;

/// <summary>
/// Application service for <see cref="EmployeeNonPayrollTrans"/> (ported from legacy XAF
/// EmployeeNonPayrollTrans business object and its NonPayrollLockController). Serves both the Non-Payroll
/// Transactions section of an employee's record and the Personnel Management "NonPayroll Transaction" list.
/// The wage types offered and accepted follow legacy's <c>NonPayrollWageType</c> data-source filter, through
/// <see cref="INonPayrollWageTypeSelector"/>.
/// </summary>
[AbpAuthorize(AppPermissions.Pages_PersonnelAdministration_EmployeeNonPayrollTrans)]
public class EmployeeNonPayrollTransAppService : HCMv3AppServiceBase, IEmployeeNonPayrollTransAppService
{
    private readonly IRepository<EmployeeNonPayrollTrans> _repository;
    private readonly IRepository<Employee> _employeeRepository;
    private readonly INonPayrollWageTypeSelector _wageTypeSelector;
    private readonly IRepository<UserRole, long> _userRoleRepository;
    private readonly IRepository<SysUserOrgUnitData> _roleOrgUnitRepository;
    private readonly ICurrencyService _currencyService;

    public EmployeeNonPayrollTransAppService(
        IRepository<EmployeeNonPayrollTrans> repository,
        IRepository<Employee> employeeRepository,
        INonPayrollWageTypeSelector wageTypeSelector,
        IRepository<UserRole, long> userRoleRepository,
        IRepository<SysUserOrgUnitData> roleOrgUnitRepository,
        ICurrencyService currencyService)
    {
        _repository = repository;
        _employeeRepository = employeeRepository;
        _wageTypeSelector = wageTypeSelector;
        _userRoleRepository = userRoleRepository;
        _roleOrgUnitRepository = roleOrgUnitRepository;
        _currencyService = currencyService;
    }

    /// <summary>The wage types the signed-in user may choose on a non-payroll transaction (legacy NonPayrollWageType).</summary>
    public async Task<ListResultDto<NonPayrollWageTypeDto>> GetNonPayrollWageTypes()
    {
        var roleIds = await GetCurrentUserRoleIdsAsync();
        var items = await _wageTypeSelector.Query(roleIds)
            .OrderBy(w => w.Code)
            .Select(w => new NonPayrollWageTypeDto { Id = w.Id, Code = w.Code, NameEn = w.NameEn, NameAr = w.NameAr })
            .ToListAsync();

        return new ListResultDto<NonPayrollWageTypeDto>(items);
    }

    [HttpPost]
    public async Task<PagedResultDto<EmployeeNonPayrollTransDto>> GetAll(GetAllEmployeeNonPayrollTransInput input)
    {
        input.Normalize();

        var filter = input.Filter?.Trim();

        var query = _repository.GetAll()
            .Include(e => e.Employee)
            .Include(e => e.WageType)
            .Include(e => e.Currency)
            .WhereIf(input.EmployeeId.HasValue, e => e.EmployeeId == input.EmployeeId.Value)
            .WhereIf(!filter.IsNullOrWhiteSpace(), e =>
                e.Employee.Code.Contains(filter) ||
                e.Employee.FullNameEn.Contains(filter) ||
                e.Employee.FullNameAr.Contains(filter) ||
                e.WageType.Code.Contains(filter) ||
                e.WageType.NameEn.Contains(filter) ||
                e.Comments.Contains(filter));

        var totalCount = await query.CountAsync();

        var items = await query
            .OrderBy(input.Sorting)
            .PageBy(input)
            .ToListAsync();

        return new PagedResultDto<EmployeeNonPayrollTransDto>(totalCount, items.Select(ToDto).ToList());
    }

    public async Task<GetEmployeeNonPayrollTransForEditOutput> GetEmployeeNonPayrollTransForEdit(EntityDto input)
    {
        var entity = await _repository.GetAll()
            .Include(e => e.Employee)
            .FirstOrDefaultAsync(e => e.Id == input.Id)
            ?? throw new EntityNotFoundException(typeof(EmployeeNonPayrollTrans), input.Id);

        return new GetEmployeeNonPayrollTransForEditOutput
        {
            EmployeeCode = entity.Employee?.Code,
            EmployeeFullNameEn = entity.Employee?.FullNameEn,
            EmployeeNonPayrollTrans = new CreateOrEditEmployeeNonPayrollTransDto
            {
                Id = entity.Id,
                EmployeeId = entity.EmployeeId,
                WageTypeId = entity.WageTypeId,
                Amount = entity.Amount,
                CurrencyId = entity.CurrencyId,
                PaymentDate = entity.PaymentDate,
                IsLocked = entity.IsLocked,
                Comments = entity.Comments,
                NotificationSent = entity.NotificationSent,
                PayableBy = entity.PayableBy,
                PaymentMethod = entity.PaymentMethod
            }
        };
    }

    /// <summary>
    /// Legacy <c>AfterConstruction</c>: a new transaction starts in the default currency (KWD) and is paid today.
    /// Also says whether the Lock and Unlock actions are offered (legacy NonPayrollLockController).
    /// </summary>
    public async Task<EmployeeNonPayrollTransDefaultsDto> GetDefaults()
    {
        var currency = await _currencyService.GetDefaultCurrencyAsync();

        return new EmployeeNonPayrollTransDefaultsDto
        {
            CurrencyId = currency?.Id,
            PaymentDate = Clock.Now.Date,
            CanLockUnlock = await CanLockUnlockAsync()
        };
    }

    public async Task CreateOrEdit(CreateOrEditEmployeeNonPayrollTransDto input)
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

    [AbpAuthorize(AppPermissions.Pages_PersonnelAdministration_EmployeeNonPayrollTrans_Create)]
    protected virtual async Task CreateAsync(CreateOrEditEmployeeNonPayrollTransDto input)
    {
        await EnsureWageTypeAllowedAsync(input.WageTypeId);

        var entity = MapToEntity(input, new EmployeeNonPayrollTrans());
        entity.TenantId = AbpSession.TenantId ?? 0;

        // Legacy: Is Locked was disabled on the form, so a new transaction always started unlocked.
        entity.IsLocked = false;
        entity.NotificationSent = false;

        await _repository.InsertAsync(entity);
    }

    [AbpAuthorize(AppPermissions.Pages_PersonnelAdministration_EmployeeNonPayrollTrans_Edit)]
    protected virtual async Task UpdateAsync(CreateOrEditEmployeeNonPayrollTransDto input)
    {
        var entity = await _repository.GetAsync(input.Id.Value);

        // Only a changed wage type is checked: legacy filtered the dropdown but never refused a save, so a record
        // already holding a wage type that no longer qualifies can still be edited.
        if (entity.WageTypeId != input.WageTypeId)
        {
            await EnsureWageTypeAllowedAsync(input.WageTypeId);
        }

        // Is Locked and Notification Sent are not the form's to change (see the DTO).
        MapToEntity(input, entity);

        await _repository.UpdateAsync(entity);
    }

    [AbpAuthorize(AppPermissions.Pages_PersonnelAdministration_EmployeeNonPayrollTrans_Delete)]
    public async Task Delete(EntityDto input)
    {
        await _repository.DeleteAsync(input.Id);
    }

    /// <summary>
    /// Legacy NonPayrollLockController "Lock" / "Unlock": sets Is Locked on every selected transaction. Offered only
    /// to a user holding a role whose Row Level Security data has Show Unlocked ticked.
    /// </summary>
    [AbpAuthorize(AppPermissions.Pages_PersonnelAdministration_EmployeeNonPayrollTrans_Edit)]
    public async Task SetLocked(SetEmployeeNonPayrollTransLockedInput input)
    {
        var ids = (input.Ids ?? new List<int>()).Distinct().ToList();
        if (ids.Count == 0)
        {
            throw new UserFriendlyException(L("NonPayrollSelectAtLeastOne"));
        }

        if (!await CanLockUnlockAsync())
        {
            throw new UserFriendlyException(L("NonPayrollLockNotAllowed"));
        }

        var records = await _repository.GetAll().Where(e => ids.Contains(e.Id)).ToListAsync();
        foreach (var record in records)
        {
            record.IsLocked = input.IsLocked;
        }
    }

    /// <summary>
    /// Employees for the dropdown of the Non Payroll Transaction list, where the employee is chosen in the dialog
    /// rather than given by the employee record.
    /// </summary>
    [HttpPost]
    public async Task<ListResultDto<SimpleLookupDto>> GetEmployeesForLookup(GetEmployeeNonPayrollTransEmployeesInput input)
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

    /// <summary>Legacy <c>RLSService.GetShowUnlockedStatus</c>.</summary>
    private async Task<bool> CanLockUnlockAsync()
    {
        var roleIds = await GetCurrentUserRoleIdsAsync();
        if (roleIds.Count == 0)
        {
            return false;
        }

        return await _roleOrgUnitRepository.GetAll().AnyAsync(r => roleIds.Contains(r.RoleId) && r.ShowUnlocked);
    }

    private async Task EnsureWageTypeAllowedAsync(int wageTypeId)
    {
        var roleIds = await GetCurrentUserRoleIdsAsync();
        if (!await _wageTypeSelector.Query(roleIds).AnyAsync(w => w.Id == wageTypeId))
        {
            throw new UserFriendlyException(L("NonPayrollWageTypeNotAllowed"));
        }
    }

    private async Task<List<int>> GetCurrentUserRoleIdsAsync()
    {
        var userId = AbpSession.UserId;
        if (!userId.HasValue)
        {
            return new List<int>();
        }

        return await _userRoleRepository.GetAll().Where(r => r.UserId == userId.Value).Select(r => r.RoleId).ToListAsync();
    }

    private static EmployeeNonPayrollTrans MapToEntity(CreateOrEditEmployeeNonPayrollTransDto input, EmployeeNonPayrollTrans entity)
    {
        entity.EmployeeId = input.EmployeeId;
        entity.WageTypeId = input.WageTypeId;
        entity.Amount = input.Amount;
        entity.CurrencyId = input.CurrencyId;
        entity.PaymentDate = input.PaymentDate.Date;
        entity.Comments = input.Comments;
        entity.PayableBy = input.PayableBy;
        entity.PaymentMethod = input.PaymentMethod;
        return entity;
    }

    private static EmployeeNonPayrollTransDto ToDto(EmployeeNonPayrollTrans entity)
    {
        return new EmployeeNonPayrollTransDto
        {
            Id = entity.Id,
            EmployeeId = entity.EmployeeId,
            EmployeeCode = entity.Employee?.Code,
            EmployeeFullNameEn = entity.Employee?.FullNameEn,
            WageTypeId = entity.WageTypeId,
            WageTypeNameEn = entity.WageType?.NameEn,
            Amount = entity.Amount,
            CurrencyId = entity.CurrencyId,
            CurrencyNameEn = entity.Currency?.NameEn,
            PaymentDate = entity.PaymentDate,
            IsLocked = entity.IsLocked,
            Comments = entity.Comments,
            NotificationSent = entity.NotificationSent,
            PayableBy = entity.PayableBy,
            PaymentMethod = entity.PaymentMethod
        };
    }
}
