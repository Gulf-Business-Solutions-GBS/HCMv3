using System;
using System.Linq;
using System.Linq.Dynamic.Core;
using System.Threading.Tasks;
using Abp.Application.Services.Dto;
using Abp.Authorization;
using Abp.Domain.Repositories;
using Abp.Linq.Extensions;
using Abp.UI;
using HCMv3.Authorization;
using HCMv3.PersonnelAdministration.Dto;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HCMv3.PersonnelAdministration;

/// <summary>
/// Application service for <see cref="EmployeeSocialSecurity"/> (ported from legacy XAF
/// EmployeeSocialSecurity business object).
///
/// <para>
/// As in legacy, the End Date is never entered: legacy <c>SetEndDate</c> makes each of an employee's records end
/// the day before the next Effective Date and leaves the latest open-ended (31/12/9999). It is recalculated for
/// all the employee's records on every save and delete, so on any day at most one record says whether the
/// employee contributes -- which is what the payroll Social Security wage types read.
/// </para>
/// </summary>
[AbpAuthorize(AppPermissions.Pages_PersonnelAdministration_EmployeeSocialSecurities)]
public class EmployeeSocialSecuritiesAppService : HCMv3AppServiceBase, IEmployeeSocialSecuritiesAppService
{
    /// <summary>Legacy's "no end": the End Date of an employee's latest record.</summary>
    public static readonly DateTime OpenEnded = new(9999, 12, 31);

    private readonly IRepository<EmployeeSocialSecurity> _repository;

    public EmployeeSocialSecuritiesAppService(IRepository<EmployeeSocialSecurity> repository)
    {
        _repository = repository;
    }

    [HttpPost]
    public async Task<PagedResultDto<EmployeeSocialSecurityDto>> GetAll(GetAllEmployeeSocialSecuritiesInput input)
    {
        input.Normalize();

        var query = _repository.GetAll()
            .Include(s => s.Employee)
            .WhereIf(input.EmployeeId.HasValue, s => s.EmployeeId == input.EmployeeId.Value);

        var totalCount = await query.CountAsync();

        var items = await query
            .OrderBy(input.Sorting)
            .PageBy(input)
            .ToListAsync();

        return new PagedResultDto<EmployeeSocialSecurityDto>(totalCount, items.Select(ToDto).ToList());
    }

    public async Task<GetEmployeeSocialSecurityForEditOutput> GetEmployeeSocialSecurityForEdit(EntityDto input)
    {
        var entity = await _repository.GetAsync(input.Id);

        return new GetEmployeeSocialSecurityForEditOutput
        {
            EmployeeSocialSecurity = ToCreateOrEditDto(entity)
        };
    }

    public async Task CreateOrEdit(CreateOrEditEmployeeSocialSecurityDto input)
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

    [AbpAuthorize(AppPermissions.Pages_PersonnelAdministration_EmployeeSocialSecurities_Delete)]
    public async Task Delete(EntityDto input)
    {
        var entity = await _repository.GetAsync(input.Id);

        await _repository.DeleteAsync(entity);

        // Legacy OnDeleting: the record before the deleted one runs on to the next Effective Date again.
        await RecalculateEndDatesAsync(entity.EmployeeId);
    }

    [AbpAuthorize(AppPermissions.Pages_PersonnelAdministration_EmployeeSocialSecurities_Create)]
    protected virtual async Task CreateAsync(CreateOrEditEmployeeSocialSecurityDto input)
    {
        var entity = MapToEntity(input, new EmployeeSocialSecurity());
        entity.TenantId = AbpSession.TenantId ?? 0;
        entity.EndDate = OpenEnded;

        await ValidateAsync(entity);

        await _repository.InsertAsync(entity);

        await RecalculateEndDatesAsync(entity.EmployeeId);
    }

    [AbpAuthorize(AppPermissions.Pages_PersonnelAdministration_EmployeeSocialSecurities_Edit)]
    protected virtual async Task UpdateAsync(CreateOrEditEmployeeSocialSecurityDto input)
    {
        var entity = await _repository.GetAsync(input.Id.Value);
        var previousEmployeeId = entity.EmployeeId;
        MapToEntity(input, entity);

        await ValidateAsync(entity);

        await _repository.UpdateAsync(entity);

        await RecalculateEndDatesAsync(entity.EmployeeId);
        if (previousEmployeeId != entity.EmployeeId)
        {
            await RecalculateEndDatesAsync(previousEmployeeId);
        }
    }

    /// <summary>
    /// Legacy <c>PerformValidations</c>: an employee is required, and an employee cannot have two records with the
    /// same Effective Date.
    /// </summary>
    private async Task ValidateAsync(EmployeeSocialSecurity entity)
    {
        if (entity.EmployeeId == 0)
        {
            throw new UserFriendlyException(L("EmployeeCannotBeBlank"));
        }

        var duplicate = await _repository.GetAll()
            .AnyAsync(s => s.Id != entity.Id && s.EmployeeId == entity.EmployeeId && s.StartDate == entity.StartDate);
        if (duplicate)
        {
            throw new UserFriendlyException(L("StartDateAlreadyExists", entity.StartDate.ToString("dd/MM/yyyy")));
        }
    }

    /// <summary>
    /// Legacy <c>SetEndDate</c>: each of the employee's records ends the day before the next Effective Date; the
    /// latest stays open-ended.
    /// </summary>
    private async Task RecalculateEndDatesAsync(int employeeId)
    {
        // The row just saved, moved or deleted has to be visible to the query below.
        await CurrentUnitOfWork.SaveChangesAsync();

        var records = (await _repository.GetAllListAsync(s => s.EmployeeId == employeeId))
            .OrderBy(s => s.StartDate)
            .ToList();

        for (var i = 0; i < records.Count; i++)
        {
            var endDate = i + 1 < records.Count ? records[i + 1].StartDate.Date.AddDays(-1) : OpenEnded;
            if (records[i].EndDate != endDate)
            {
                records[i].EndDate = endDate;
            }
        }

        await CurrentUnitOfWork.SaveChangesAsync();
    }

    private static EmployeeSocialSecurity MapToEntity(CreateOrEditEmployeeSocialSecurityDto input, EmployeeSocialSecurity entity)
    {
        entity.EmployeeId = input.EmployeeId;
        entity.SocialSecurityNum = input.SocialSecurityNum;
        entity.StartDate = input.StartDate.Date;
        // EndDate is not taken from the screen: RecalculateEndDatesAsync sets it.
        entity.SocialSecurityContrib = input.SocialSecurityContrib;
        return entity;
    }

    private static EmployeeSocialSecurityDto ToDto(EmployeeSocialSecurity entity)
    {
        return new EmployeeSocialSecurityDto
        {
            Id = entity.Id,
            EmployeeId = entity.EmployeeId,
            EmployeeCode = entity.Employee?.Code,
            EmployeeFullNameEn = entity.Employee?.FullNameEn,
            SocialSecurityNum = entity.SocialSecurityNum,
            StartDate = entity.StartDate,
            EndDate = entity.EndDate,
            SocialSecurityContrib = entity.SocialSecurityContrib
        };
    }

    private static CreateOrEditEmployeeSocialSecurityDto ToCreateOrEditDto(EmployeeSocialSecurity entity)
    {
        return new CreateOrEditEmployeeSocialSecurityDto
        {
            Id = entity.Id,
            EmployeeId = entity.EmployeeId,
            SocialSecurityNum = entity.SocialSecurityNum,
            StartDate = entity.StartDate,
            EndDate = entity.EndDate,
            SocialSecurityContrib = entity.SocialSecurityContrib
        };
    }
}
