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
using HCMv3.GeneralMasterInfo.Dto;
using HCMv3.PersonnelAdministration.Dto;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HCMv3.PersonnelAdministration;

/// <summary>
/// Application service for <see cref="EmployeeBenefitException"/> (ported from legacy XAF
/// EmployeeBenefitException business object). Ports legacy's PerformValidation: required fields,
/// EndDate &gt;= StartDate, and no overlapping StartDate/EndDate window for the same
/// Employee+ExceptionBenefitType.
///
/// The exception itself calculates nothing, as in legacy. Its Amount is what replaces the calculated entitlement
/// elsewhere: the ticket amount (EmployeeTicketCalculationService), the health reimbursement quota
/// (HealthReimburseQuotaService) and the automatic ticket payment (TimeEngineService).
/// </summary>
[AbpAuthorize(AppPermissions.Pages_PersonnelAdministration_EmployeeBenefitExceptions)]
public class EmployeeBenefitExceptionsAppService : HCMv3AppServiceBase, IEmployeeBenefitExceptionsAppService
{
    private readonly IRepository<EmployeeBenefitException> _repository;
    private readonly IRepository<Employee> _employeeRepository;

    public EmployeeBenefitExceptionsAppService(
        IRepository<EmployeeBenefitException> repository,
        IRepository<Employee> employeeRepository)
    {
        _repository = repository;
        _employeeRepository = employeeRepository;
    }

    [HttpPost]
    public async Task<PagedResultDto<EmployeeBenefitExceptionDto>> GetAll(GetAllEmployeeBenefitExceptionsInput input)
    {
        input.Normalize();
        var filter = input.Filter?.Trim();

        var query = _repository.GetAll()
            .Include(e => e.Employee)
            .WhereIf(input.EmployeeId.HasValue, e => e.EmployeeId == input.EmployeeId.Value)
            .WhereIf(!filter.IsNullOrWhiteSpace(), e =>
                e.Employee.Code.Contains(filter) ||
                e.Employee.FullNameEn.Contains(filter) ||
                e.Employee.FullNameAr.Contains(filter) ||
                e.Comments.Contains(filter));

        var totalCount = await query.CountAsync();

        var items = await query
            .OrderBy(input.Sorting)
            .PageBy(input)
            .ToListAsync();

        return new PagedResultDto<EmployeeBenefitExceptionDto>(totalCount, items.Select(ToDto).ToList());
    }

    public async Task<GetEmployeeBenefitExceptionForEditOutput> GetEmployeeBenefitExceptionForEdit(EntityDto input)
    {
        var entity = await _repository.GetAll()
            .Include(e => e.Employee)
            .FirstOrDefaultAsync(e => e.Id == input.Id)
            ?? throw new EntityNotFoundException(typeof(EmployeeBenefitException), input.Id);

        return new GetEmployeeBenefitExceptionForEditOutput
        {
            EmployeeBenefitException = new CreateOrEditEmployeeBenefitExceptionDto
            {
                Id = entity.Id,
                EmployeeId = entity.EmployeeId,
                ExceptionBenefitType = entity.ExceptionBenefitType,
                StartDate = entity.StartDate,
                EndDate = entity.EndDate,
                Amount = entity.Amount,
                Comments = entity.Comments
            },
            EmployeeCode = entity.Employee?.Code,
            EmployeeFullNameEn = entity.Employee?.FullNameEn
        };
    }

    public async Task CreateOrEdit(CreateOrEditEmployeeBenefitExceptionDto input)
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

    [AbpAuthorize(AppPermissions.Pages_PersonnelAdministration_EmployeeBenefitExceptions_Create)]
    protected virtual async Task CreateAsync(CreateOrEditEmployeeBenefitExceptionDto input)
    {
        var entity = MapToEntity(input, new EmployeeBenefitException());
        entity.TenantId = AbpSession.TenantId ?? 0;

        await ValidateEntityAsync(entity);
        await _repository.InsertAsync(entity);
    }

    [AbpAuthorize(AppPermissions.Pages_PersonnelAdministration_EmployeeBenefitExceptions_Edit)]
    protected virtual async Task UpdateAsync(CreateOrEditEmployeeBenefitExceptionDto input)
    {
        var entity = await _repository.GetAsync(input.Id.Value);
        MapToEntity(input, entity);

        await ValidateEntityAsync(entity);
        await _repository.UpdateAsync(entity);
    }

    [AbpAuthorize(AppPermissions.Pages_PersonnelAdministration_EmployeeBenefitExceptions_Delete)]
    public async Task Delete(EntityDto input)
    {
        await _repository.DeleteAsync(input.Id);
    }

    /// <summary>Legacy's employee lookup has no criteria: every employee of the tenant is offered.</summary>
    [HttpPost]
    public async Task<ListResultDto<SimpleLookupDto>> GetEmployeesForLookup(GetEmployeeBenefitExceptionEmployeesInput input)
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

    /// <summary>Legacy <c>EmployeeBenefitException.PerformValidation</c>, in the same order.</summary>
    private async Task ValidateEntityAsync(EmployeeBenefitException entity)
    {
        if (entity.EmployeeId <= 0)
        {
            throw new UserFriendlyException(L("EmployeeCannotBeBlank"));
        }

        if (entity.StartDate == default)
        {
            throw new UserFriendlyException(L("StartDateCannotBeNull"));
        }

        if (entity.EndDate == default)
        {
            throw new UserFriendlyException(L("EndDateCannotBeNull"));
        }

        if (entity.EndDate < entity.StartDate)
        {
            throw new UserFriendlyException(L("EndDateCannotBeEarlierThanStartDate"));
        }

        // Legacy names the record already there, not the one being saved.
        var overlap = await _repository.GetAll()
            .FirstOrDefaultAsync(e => e.Id != entity.Id && e.EmployeeId == entity.EmployeeId && e.ExceptionBenefitType == entity.ExceptionBenefitType
                && e.StartDate.Date <= entity.EndDate.Date && e.EndDate.Date >= entity.StartDate.Date);
        if (overlap != null)
        {
            throw new UserFriendlyException(L(
                "EmployeeBenefitExceptionOverlapFound",
                await GetEmployeeLabelAsync(entity.EmployeeId),
                L(entity.ExceptionBenefitType.ToString()),
                FormatDate(overlap.StartDate),
                FormatDate(overlap.EndDate)));
        }
    }

    /// <summary>Legacy <c>CodeWithFullNameEn</c>: "code name".</summary>
    private async Task<string> GetEmployeeLabelAsync(int employeeId)
    {
        return await _employeeRepository.GetAll()
            .Where(e => e.Id == employeeId)
            .Select(e => e.Code + " " + e.FullNameEn)
            .FirstOrDefaultAsync();
    }

    private static string FormatDate(DateTime date) => date.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);

    private static EmployeeBenefitException MapToEntity(CreateOrEditEmployeeBenefitExceptionDto input, EmployeeBenefitException entity)
    {
        entity.EmployeeId = input.EmployeeId;
        entity.ExceptionBenefitType = input.ExceptionBenefitType;
        entity.StartDate = input.StartDate.Date;
        entity.EndDate = input.EndDate.Date;
        entity.Amount = input.Amount;
        entity.Comments = input.Comments;
        return entity;
    }

    private static EmployeeBenefitExceptionDto ToDto(EmployeeBenefitException entity)
    {
        return new EmployeeBenefitExceptionDto
        {
            Id = entity.Id,
            EmployeeId = entity.EmployeeId,
            EmployeeCode = entity.Employee?.Code,
            EmployeeFullNameEn = entity.Employee?.FullNameEn,
            ExceptionBenefitType = entity.ExceptionBenefitType,
            StartDate = entity.StartDate,
            EndDate = entity.EndDate,
            Amount = entity.Amount,
            Comments = entity.Comments
        };
    }
}
