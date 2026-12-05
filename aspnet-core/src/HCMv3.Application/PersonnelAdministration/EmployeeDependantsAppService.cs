using System.Linq;
using System.Linq.Dynamic.Core;
using System.Threading.Tasks;
using Abp.Application.Services.Dto;
using Abp.Authorization;
using Abp.Domain.Repositories;
using Abp.Extensions;
using Abp.Linq.Extensions;
using Abp.UI;
using HCMv3.Authorization;
using HCMv3.GeneralMasterInfo.Dto;
using HCMv3.PayrollManagement;
using HCMv3.PersonnelAdministration.Dto;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HCMv3.PersonnelAdministration;

/// <summary>
/// Application service for <see cref="EmployeeDependant"/> (ported from legacy XAF EmployeeDependant
/// business object). Legacy <c>PerformValidation</c> parity:
/// <list type="bullet">
/// <item><description>A start date after the end date moves the end date up to the start date (legacy did not
/// refuse it).</description></item>
/// <item><description>No two dependants of one employee with the same ticket type may overlap in time.</description></item>
/// <item><description>The dependant's exceptions must stay inside its start and end dates.</description></item>
/// </list>
/// Deleting a dependant deletes its exceptions, as legacy's aggregated collection did. The legacy auto-end-dating
/// cascade was commented out in legacy itself and is not ported.
/// </summary>
[AbpAuthorize(AppPermissions.Pages_PersonnelAdministration_EmployeeDependants)]
public class EmployeeDependantsAppService : HCMv3AppServiceBase, IEmployeeDependantsAppService
{
    /// <summary>Legacy <c>TicketType.Code == "1"</c>: the employee's own ticket, never a dependant's.</summary>
    private const string EmployeeOwnTicketTypeCode = "1";

    private readonly IRepository<EmployeeDependant> _repository;
    private readonly IRepository<EmployeeDependantException> _exceptionRepository;
    private readonly IRepository<Employee> _employeeRepository;
    private readonly IRepository<TicketType> _ticketTypeRepository;

    public EmployeeDependantsAppService(
        IRepository<EmployeeDependant> repository,
        IRepository<EmployeeDependantException> exceptionRepository,
        IRepository<Employee> employeeRepository,
        IRepository<TicketType> ticketTypeRepository)
    {
        _repository = repository;
        _exceptionRepository = exceptionRepository;
        _employeeRepository = employeeRepository;
        _ticketTypeRepository = ticketTypeRepository;
    }

    [HttpPost]
    public async Task<PagedResultDto<EmployeeDependantDto>> GetAll(GetAllEmployeeDependantsInput input)
    {
        input.Normalize();
        var filter = input.Filter?.Trim();

        var query = _repository.GetAll()
            .Include(d => d.Employee)
            .Include(d => d.DependantType)
            .Include(d => d.TicketType)
            .WhereIf(input.EmployeeId.HasValue, d => d.EmployeeId == input.EmployeeId.Value)
            .WhereIf(!filter.IsNullOrWhiteSpace(), d =>
                d.Employee.Code.Contains(filter) ||
                d.Employee.FullNameEn.Contains(filter) ||
                d.Employee.FullNameAr.Contains(filter) ||
                d.NameEn.Contains(filter) ||
                d.NameAr.Contains(filter));

        var totalCount = await query.CountAsync();

        var items = await query
            .OrderBy(input.Sorting)
            .PageBy(input)
            .ToListAsync();

        return new PagedResultDto<EmployeeDependantDto>(totalCount, items.Select(ToDto).ToList());
    }

    public async Task<GetEmployeeDependantForEditOutput> GetEmployeeDependantForEdit(EntityDto input)
    {
        var entity = await _repository.GetAll()
            .Include(d => d.Employee)
            .FirstOrDefaultAsync(d => d.Id == input.Id)
            ?? throw new Abp.Domain.Entities.EntityNotFoundException(typeof(EmployeeDependant), input.Id);

        return new GetEmployeeDependantForEditOutput
        {
            EmployeeDependant = ToCreateOrEditDto(entity),
            EmployeeCode = entity.Employee?.Code,
            EmployeeFullNameEn = entity.Employee?.FullNameEn
        };
    }

    public async Task<int> CreateOrEdit(CreateOrEditEmployeeDependantDto input)
    {
        if (input.Id.HasValue)
        {
            return await UpdateAsync(input);
        }

        return await CreateAsync(input);
    }

    [AbpAuthorize(AppPermissions.Pages_PersonnelAdministration_EmployeeDependants_Delete)]
    public async Task Delete(EntityDto input)
    {
        // Legacy's Exception collection was [Aggregated]: its rows went with the dependant.
        await _exceptionRepository.DeleteAsync(e => e.EmployeeDependantId == input.Id);
        await _repository.DeleteAsync(input.Id);
    }

    public async Task<ListResultDto<SimpleLookupDto>> GetEmployeesForLookup(GetEmployeeDependantEmployeesInput input)
    {
        var filter = input.Filter?.Trim();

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

    public async Task<ListResultDto<SimpleLookupDto>> GetTicketTypesForLookup()
    {
        var items = await _ticketTypeRepository.GetAll()
            .Where(t => t.Code != EmployeeOwnTicketTypeCode)
            .OrderBy(t => t.Code.Length)
            .ThenBy(t => t.Code)
            .Select(t => new SimpleLookupDto
            {
                Id = t.Id,
                Code = t.Code,
                NameEn = t.NameEn,
                NameAr = t.NameAr
            })
            .ToListAsync();

        return new ListResultDto<SimpleLookupDto>(items);
    }

    [AbpAuthorize(AppPermissions.Pages_PersonnelAdministration_EmployeeDependants_Create)]
    protected virtual async Task<int> CreateAsync(CreateOrEditEmployeeDependantDto input)
    {
        var entity = MapToEntity(input, new EmployeeDependant());
        entity.TenantId = AbpSession.TenantId ?? 0;

        await ValidateAsync(entity);

        return await _repository.InsertAndGetIdAsync(entity);
    }

    [AbpAuthorize(AppPermissions.Pages_PersonnelAdministration_EmployeeDependants_Edit)]
    protected virtual async Task<int> UpdateAsync(CreateOrEditEmployeeDependantDto input)
    {
        var entity = await _repository.GetAsync(input.Id.Value);
        MapToEntity(input, entity);

        await ValidateAsync(entity);

        await _repository.UpdateAsync(entity);
        return entity.Id;
    }

    /// <summary>Legacy <c>EmployeeDependant.PerformValidation</c>.</summary>
    private async Task ValidateAsync(EmployeeDependant entity)
    {
        // Legacy: "if (StartDate > EndDate) EndDate = StartDate" -- corrected, not refused.
        if (entity.StartDate > entity.EndDate)
        {
            entity.EndDate = entity.StartDate;
        }

        var overlap = await _repository.GetAll()
            .AnyAsync(d => d.Id != entity.Id &&
                           d.EmployeeId == entity.EmployeeId &&
                           d.TicketTypeId == entity.TicketTypeId &&
                           d.StartDate <= entity.EndDate &&
                           d.EndDate >= entity.StartDate);
        if (overlap)
        {
            throw new UserFriendlyException(L("DependantOverlapForTicketType"));
        }

        if (entity.Id != 0)
        {
            var exceptionOutside = await _exceptionRepository.GetAll()
                .AnyAsync(e => e.EmployeeDependantId == entity.Id &&
                               (e.StartDate < entity.StartDate || e.EndDate > entity.EndDate));
            if (exceptionOutside)
            {
                throw new UserFriendlyException(L("DependantExceptionsMustFallWithinDependantPeriod"));
            }
        }
    }

    private static EmployeeDependant MapToEntity(CreateOrEditEmployeeDependantDto input, EmployeeDependant entity)
    {
        entity.EmployeeId = input.EmployeeId;
        entity.NameEn = input.NameEn;
        entity.NameAr = input.NameAr;
        entity.DependantTypeId = input.DependantTypeId;
        entity.BirthDate = input.BirthDate.Date;
        entity.TicketTypeId = input.TicketTypeId;
        entity.StartDate = input.StartDate.Date;
        entity.EndDate = input.EndDate.Date;
        entity.SpecialNeed = input.SpecialNeed;
        entity.IncludeInSocialSecurity = input.IncludeInSocialSecurity;
        entity.IncludeInHealthInsurance = input.IncludeInHealthInsurance;
        return entity;
    }

    private static EmployeeDependantDto ToDto(EmployeeDependant entity)
    {
        return new EmployeeDependantDto
        {
            Id = entity.Id,
            EmployeeId = entity.EmployeeId,
            EmployeeCode = entity.Employee?.Code,
            EmployeeFullNameEn = entity.Employee?.FullNameEn,
            NameEn = entity.NameEn,
            NameAr = entity.NameAr,
            DependantTypeId = entity.DependantTypeId,
            DependantTypeName = entity.DependantType?.NameEn,
            BirthDate = entity.BirthDate,
            TicketTypeId = entity.TicketTypeId,
            TicketTypeName = entity.TicketType?.NameEn,
            StartDate = entity.StartDate,
            EndDate = entity.EndDate,
            SpecialNeed = entity.SpecialNeed,
            IncludeInSocialSecurity = entity.IncludeInSocialSecurity,
            IncludeInHealthInsurance = entity.IncludeInHealthInsurance
        };
    }

    private static CreateOrEditEmployeeDependantDto ToCreateOrEditDto(EmployeeDependant entity)
    {
        return new CreateOrEditEmployeeDependantDto
        {
            Id = entity.Id,
            EmployeeId = entity.EmployeeId,
            NameEn = entity.NameEn,
            NameAr = entity.NameAr,
            DependantTypeId = entity.DependantTypeId,
            BirthDate = entity.BirthDate,
            TicketTypeId = entity.TicketTypeId,
            StartDate = entity.StartDate,
            EndDate = entity.EndDate,
            SpecialNeed = entity.SpecialNeed,
            IncludeInSocialSecurity = entity.IncludeInSocialSecurity,
            IncludeInHealthInsurance = entity.IncludeInHealthInsurance
        };
    }
}
