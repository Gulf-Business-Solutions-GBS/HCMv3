using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Dynamic.Core;
using System.Threading.Tasks;
using Abp.Application.Services.Dto;
using Abp.Authorization;
using Abp.Domain.Entities;
using Abp.Domain.Repositories;
using Abp.Linq.Extensions;
using Abp.UI;
using HCMv3.Authorization;
using HCMv3.PayrollManagement.PayrollLock;
using HCMv3.PersonnelAdministration.Dto;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HCMv3.PersonnelAdministration;

/// <summary>
/// Application service for <see cref="EmployeeBasicPay"/> (ported from legacy XAF EmployeeBasicPay business
/// object). Ports the required fields (DTO annotations), no duplicate Effective Date per employee, and the
/// legacy end-date cascade: the end date is never entered, each record ends the day before the employee's next
/// one and the latest stays open-ended, recomputed for all the employee's records on every save and delete.
/// The detail lines can be saved together with the header, which then takes their total as its Amount;
/// <see cref="EmployeeBasicPayDetailsAppService"/> does the same for a line saved on its own.
/// </summary>
[AbpAuthorize(AppPermissions.Pages_PersonnelAdministration_EmployeeBasicPays)]
public class EmployeeBasicPaysAppService : HCMv3AppServiceBase, IEmployeeBasicPaysAppService
{
    public static readonly DateTime OpenEnded = new(9999, 12, 31);

    private readonly IRepository<EmployeeBasicPay> _repository;
    private readonly IRepository<EmployeeBasicPayDetail> _detailRepository;

    /// <summary>
    /// Property-injected, as in the other end-date-chaining services: a chained row must be marked before it is
    /// saved. See <see cref="IPayrollRetroTrigger.MarkEndDateAutoChange"/>.
    /// </summary>
    public IPayrollRetroTrigger RetroTrigger { get; set; }

    public EmployeeBasicPaysAppService(
        IRepository<EmployeeBasicPay> repository,
        IRepository<EmployeeBasicPayDetail> detailRepository)
    {
        _repository = repository;
        _detailRepository = detailRepository;
    }

    [HttpPost]
    public async Task<PagedResultDto<EmployeeBasicPayDto>> GetAll(GetAllEmployeeBasicPaysInput input)
    {
        input.Normalize();

        var query = _repository.GetAll()
            .Include(p => p.Employee)
            .WhereIf(input.EmployeeId.HasValue, p => p.EmployeeId == input.EmployeeId.Value);

        var totalCount = await query.CountAsync();

        var items = await query
            .OrderBy(input.Sorting)
            .PageBy(input)
            .ToListAsync();

        return new PagedResultDto<EmployeeBasicPayDto>(totalCount, items.Select(ToDto).ToList());
    }

    public async Task<GetEmployeeBasicPayForEditOutput> GetEmployeeBasicPayForEdit(EntityDto input)
    {
        var entity = await _repository.GetAsync(input.Id);

        return new GetEmployeeBasicPayForEditOutput
        {
            EmployeeBasicPay = new CreateOrEditEmployeeBasicPayDto
            {
                Id = entity.Id,
                EmployeeId = entity.EmployeeId,
                StartDate = entity.StartDate,
                PayType = entity.PayType,
                PayInterval = entity.PayInterval,
                EmployeeActionId = entity.EmployeeActionId,
                Details = await GetDetailsAsync(entity.Id)
            }
        };
    }

    public async Task<int> CreateOrEdit(CreateOrEditEmployeeBasicPayDto input)
    {
        if (input.Id.HasValue)
        {
            return await UpdateAsync(input);
        }

        return await CreateAsync(input);
    }

    [AbpAuthorize(AppPermissions.Pages_PersonnelAdministration_EmployeeBasicPays_Create)]
    protected virtual async Task<int> CreateAsync(CreateOrEditEmployeeBasicPayDto input)
    {
        var entity = MapToEntity(input, new EmployeeBasicPay());
        entity.TenantId = AbpSession.TenantId ?? 0;

        await ValidateAsync(entity);
        ValidateDetails(input.Details, requireLines: true);
        var id = await _repository.InsertAndGetIdAsync(entity);

        await SaveDetailsAsync(entity, input.Details);
        await RecalculateEndDatesAsync(entity.EmployeeId);
        return id;
    }

    [AbpAuthorize(AppPermissions.Pages_PersonnelAdministration_EmployeeBasicPays_Edit)]
    protected virtual async Task<int> UpdateAsync(CreateOrEditEmployeeBasicPayDto input)
    {
        var entity = await _repository.GetAsync(input.Id.Value);
        var previousEmployeeId = entity.EmployeeId;
        MapToEntity(input, entity);

        await ValidateAsync(entity);
        var hasLines = await _detailRepository.GetAll().AnyAsync(d => d.EmployeeBasicPayId == entity.Id);
        ValidateDetails(input.Details, requireLines: hasLines);
        await _repository.UpdateAsync(entity);
        await SaveDetailsAsync(entity, input.Details);
        await CurrentUnitOfWork.SaveChangesAsync();

        await RecalculateEndDatesAsync(entity.EmployeeId);
        if (previousEmployeeId != entity.EmployeeId)
        {
            await RecalculateEndDatesAsync(previousEmployeeId);
        }

        return entity.Id;
    }

    [AbpAuthorize(AppPermissions.Pages_PersonnelAdministration_EmployeeBasicPays_Delete)]
    public async Task Delete(EntityDto input)
    {
        var entity = await _repository.GetAsync(input.Id);
        await _repository.DeleteAsync(entity);
        await CurrentUnitOfWork.SaveChangesAsync();

        await RecalculateEndDatesAsync(entity.EmployeeId);
    }

    /// <summary>The record's lines in the order they were added, or null for a user who may not see them.</summary>
    private async Task<List<EmployeeBasicPayLineDto>> GetDetailsAsync(int basicPayId)
    {
        if (!await PermissionChecker.IsGrantedAsync(AppPermissions.Pages_PersonnelAdministration_EmployeeBasicPayDetails))
        {
            return null;
        }

        return await _detailRepository.GetAll()
            .Where(d => d.EmployeeBasicPayId == basicPayId)
            .OrderBy(d => d.Id)
            .Select(d => new EmployeeBasicPayLineDto
            {
                Id = d.Id,
                WageTypeId = d.WageTypeId,
                WageTypeName = d.WageType.NameEn,
                Amount = d.Amount,
                CurrencyId = d.CurrencyId
            })
            .ToListAsync();
    }

    /// <summary>
    /// Makes the record's lines match <paramref name="lines"/> and sets the header's Amount to their total. Each kind
    /// of change needs the same permission as on the Basic Pay Details screen; an untouched line needs none.
    /// </summary>
    private async Task SaveDetailsAsync(EmployeeBasicPay basicPay, List<EmployeeBasicPayLineDto> lines)
    {
        if (lines == null)
        {
            return;
        }

        var existing = await _detailRepository.GetAllListAsync(d => d.EmployeeBasicPayId == basicPay.Id);

        foreach (var removed in existing.Where(d => lines.All(l => l.Id != d.Id)))
        {
            await PermissionChecker.AuthorizeAsync(AppPermissions.Pages_PersonnelAdministration_EmployeeBasicPayDetails_Delete);
            await _detailRepository.DeleteAsync(removed);
        }

        foreach (var line in lines)
        {
            if (!line.Id.HasValue)
            {
                await PermissionChecker.AuthorizeAsync(AppPermissions.Pages_PersonnelAdministration_EmployeeBasicPayDetails_Create);
                EnsureAmount(line);
                await _detailRepository.InsertAsync(new EmployeeBasicPayDetail
                {
                    TenantId = basicPay.TenantId,
                    EmployeeBasicPayId = basicPay.Id,
                    WageTypeId = line.WageTypeId,
                    Amount = line.Amount,
                    CurrencyId = line.CurrencyId,
                    DependantUnit = DependantUnit.None
                });
                continue;
            }

            // Looked up among this record's own lines, so an id from another basic pay cannot be changed through it.
            var detail = existing.FirstOrDefault(d => d.Id == line.Id.Value)
                         ?? throw new EntityNotFoundException(typeof(EmployeeBasicPayDetail), line.Id.Value);

            if (detail.WageTypeId == line.WageTypeId
                && detail.CurrencyId == line.CurrencyId
                && Math.Round(detail.Amount, 3) == Math.Round(line.Amount, 3))
            {
                continue;
            }

            await PermissionChecker.AuthorizeAsync(AppPermissions.Pages_PersonnelAdministration_EmployeeBasicPayDetails_Edit);
            EnsureAmount(line);
            detail.WageTypeId = line.WageTypeId;
            detail.CurrencyId = line.CurrencyId;
            detail.Amount = line.Amount;
        }

        basicPay.Amount = Math.Round(lines.Sum(l => l.Amount), 3);
    }

    /// <summary>
    /// Checked on the final list, so two lines can swap wage types in one save. With <paramref name="requireLines"/>
    /// a sent list must hold at least one line: the payroll engine pays, and reads the employee's currency, from the
    /// newest basic pay, so a record with no lines leaves the employee with no salary and fails the run with
    /// "WageDetail has blank currency". That is asked of every new record, and of an edit that would remove the lines
    /// an existing record has; an edit of a record that already has none (older data) may still change its header.
    /// A list that is left out (null) is not checked, because that is how a user who may not see the lines saves
    /// the header.
    /// </summary>
    private void ValidateDetails(List<EmployeeBasicPayLineDto> lines, bool requireLines)
    {
        if (lines == null)
        {
            return;
        }

        if (requireLines && lines.Count == 0)
        {
            throw new UserFriendlyException(L("BasicPayRequiresAtLeastOneLine"));
        }

        if (lines.GroupBy(l => l.WageTypeId).Any(g => g.Count() > 1))
        {
            throw new UserFriendlyException(L("WageTypeAlreadyExistsForBasicPay"));
        }
    }

    /// <summary>Legacy rule for a saved line. A line that is not being changed is not re-checked.</summary>
    private void EnsureAmount(EmployeeBasicPayLineDto line)
    {
        if (line.Amount == 0)
        {
            throw new UserFriendlyException(L("BasicPayImportAmountBlankOrZero"));
        }
    }

    /// <summary>
    /// Legacy <c>EmployeeBasicPay.SetEndDate</c>: every record of the employee ends the day before the next
    /// Effective Date, and the latest one is open-ended, so the periods never overlap or leave gaps.
    /// </summary>
    private async Task RecalculateEndDatesAsync(int employeeId)
    {
        var records = await _repository.GetAll()
            .Where(p => p.EmployeeId == employeeId)
            .OrderBy(p => p.StartDate)
            .ToListAsync();

        for (var i = 0; i < records.Count; i++)
        {
            var endDate = i + 1 < records.Count ? records[i + 1].StartDate.Date.AddDays(-1) : OpenEnded;
            if (records[i].EndDate != endDate)
            {
                records[i].EndDate = endDate;

                // Re-closed because a neighbour moved, not a pay change of its own: it must not pull the employee's
                // recalculation back to its own start date (legacy IsEndDateAutoChange).
                RetroTrigger?.MarkEndDateAutoChange(records[i]);
            }
        }

        await CurrentUnitOfWork.SaveChangesAsync();
    }

    private async Task ValidateAsync(EmployeeBasicPay entity)
    {
        var duplicateStartDate = await _repository.GetAll()
            .AnyAsync(p => p.Id != entity.Id
                           && p.EmployeeId == entity.EmployeeId
                           && p.StartDate.Date == entity.StartDate.Date);
        if (duplicateStartDate)
        {
            throw new UserFriendlyException(L("StartDateAlreadyExists", entity.StartDate.ToString("dd/MM/yyyy")));
        }
    }

    private static EmployeeBasicPay MapToEntity(CreateOrEditEmployeeBasicPayDto input, EmployeeBasicPay entity)
    {
        entity.EmployeeId = input.EmployeeId;
        entity.StartDate = input.StartDate.Date;
        if (entity.EndDate == default)
        {
            // Placeholder until RecalculateEndDatesAsync runs after the save.
            entity.EndDate = OpenEnded;
        }
        entity.PayType = input.PayType;
        entity.PayInterval = input.PayInterval;
        entity.EmployeeActionId = input.EmployeeActionId;
        return entity;
    }

    private static EmployeeBasicPayDto ToDto(EmployeeBasicPay entity)
    {
        return new EmployeeBasicPayDto
        {
            Id = entity.Id,
            EmployeeId = entity.EmployeeId,
            EmployeeCode = entity.Employee?.Code,
            EmployeeFullNameEn = entity.Employee?.FullNameEn,
            StartDate = entity.StartDate,
            EndDate = entity.EndDate,
            Amount = entity.Amount,
            PayType = entity.PayType,
            PayInterval = entity.PayInterval,
            EmployeeActionId = entity.EmployeeActionId
        };
    }
}
