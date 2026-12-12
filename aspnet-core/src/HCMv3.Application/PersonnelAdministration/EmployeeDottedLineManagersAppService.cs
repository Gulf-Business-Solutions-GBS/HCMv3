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
/// Application service for the date-bound Employee-DottedLineManager assignment (ported from legacy
/// XAF EmployeeDottedLineManager business object). Unlike <see cref="EmployeeManager"/>, there is no
/// EndDate auto-chaining -- only an overlap/duplicate check (legacy <c>PerformValidation</c> parity).
///
/// The record calculates nothing, as in legacy: its only derived values are the two dates, which start as
/// today in the dialog (legacy <c>AfterConstruction</c>).
/// </summary>
[AbpAuthorize(AppPermissions.Pages_PersonnelAdministration_EmployeeDottedLineManagers)]
public class EmployeeDottedLineManagersAppService : HCMv3AppServiceBase, IEmployeeDottedLineManagersAppService
{
    private readonly IRepository<EmployeeDottedLineManager> _repository;
    private readonly IRepository<Employee> _employeeRepository;

    public EmployeeDottedLineManagersAppService(
        IRepository<EmployeeDottedLineManager> repository,
        IRepository<Employee> employeeRepository)
    {
        _repository = repository;
        _employeeRepository = employeeRepository;
    }

    [HttpPost]
    public async Task<PagedResultDto<EmployeeDottedLineManagerDto>> GetAll(GetAllEmployeeDottedLineManagersInput input)
    {
        input.Normalize();
        var filter = input.Filter?.Trim();

        var query = _repository.GetAll()
            .Include(m => m.Employee)
            .Include(m => m.Manager)
            .WhereIf(input.EmployeeId.HasValue, m => m.EmployeeId == input.EmployeeId.Value)
            .WhereIf(!filter.IsNullOrWhiteSpace(), m =>
                m.Employee.Code.Contains(filter) ||
                m.Employee.FullNameEn.Contains(filter) ||
                m.Employee.FullNameAr.Contains(filter) ||
                m.Manager.Code.Contains(filter) ||
                m.Manager.FullNameEn.Contains(filter) ||
                m.Manager.FullNameAr.Contains(filter));

        var totalCount = await query.CountAsync();

        var items = await query
            .OrderBy(input.Sorting)
            .PageBy(input)
            .ToListAsync();

        return new PagedResultDto<EmployeeDottedLineManagerDto>(totalCount, items.Select(ToDto).ToList());
    }

    public async Task<GetEmployeeDottedLineManagerForEditOutput> GetEmployeeDottedLineManagerForEdit(EntityDto input)
    {
        var entity = await _repository.GetAll()
            .Include(m => m.Employee)
            .Include(m => m.Manager)
            .FirstOrDefaultAsync(m => m.Id == input.Id)
            ?? throw new EntityNotFoundException(typeof(EmployeeDottedLineManager), input.Id);

        return new GetEmployeeDottedLineManagerForEditOutput
        {
            EmployeeDottedLineManager = new CreateOrEditEmployeeDottedLineManagerDto
            {
                Id = entity.Id,
                EmployeeId = entity.EmployeeId,
                ManagerId = entity.ManagerId,
                StartDate = entity.StartDate,
                EndDate = entity.EndDate
            },
            EmployeeCode = entity.Employee?.Code,
            EmployeeFullNameEn = entity.Employee?.FullNameEn,
            ManagerCode = entity.Manager?.Code,
            ManagerFullNameEn = entity.Manager?.FullNameEn
        };
    }

    public async Task CreateOrEdit(CreateOrEditEmployeeDottedLineManagerDto input)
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

    [AbpAuthorize(AppPermissions.Pages_PersonnelAdministration_EmployeeDottedLineManagers_Create)]
    protected virtual async Task CreateAsync(CreateOrEditEmployeeDottedLineManagerDto input)
    {
        var entity = new EmployeeDottedLineManager
        {
            TenantId = AbpSession.TenantId ?? 0,
            EmployeeId = input.EmployeeId,
            ManagerId = input.ManagerId,
            StartDate = input.StartDate.Date,
            EndDate = input.EndDate.Date
        };

        await ValidateAsync(entity);
        await _repository.InsertAsync(entity);
    }

    [AbpAuthorize(AppPermissions.Pages_PersonnelAdministration_EmployeeDottedLineManagers_Edit)]
    protected virtual async Task UpdateAsync(CreateOrEditEmployeeDottedLineManagerDto input)
    {
        var entity = await _repository.GetAsync(input.Id.Value);
        entity.EmployeeId = input.EmployeeId;
        entity.ManagerId = input.ManagerId;
        entity.StartDate = input.StartDate.Date;
        entity.EndDate = input.EndDate.Date;

        await ValidateAsync(entity);
        await _repository.UpdateAsync(entity);
    }

    [AbpAuthorize(AppPermissions.Pages_PersonnelAdministration_EmployeeDottedLineManagers_Delete)]
    public async Task Delete(EntityDto input)
    {
        await _repository.DeleteAsync(input.Id);
    }

    /// <summary>Legacy's employee lookups have no criteria: every employee of the tenant is offered.</summary>
    [HttpPost]
    public async Task<ListResultDto<SimpleLookupDto>> GetEmployeesForLookup(GetEmployeeDottedLineManagerEmployeesInput input)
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

    /// <summary>Legacy <c>EmployeeDottedLineManager.PerformValidation</c>, in the same order.</summary>
    private async Task ValidateAsync(EmployeeDottedLineManager entity)
    {
        if (entity.EmployeeId <= 0)
        {
            throw new UserFriendlyException(L("EmployeeCannotBeBlank"));
        }

        // Legacy's message here says "DelegateTo", copied from the delegation form; the field is Manager.
        if (entity.ManagerId <= 0)
        {
            throw new UserFriendlyException(L("ManagerCannotBeBlank"));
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

        var overlapping = await _repository.GetAll()
            .AnyAsync(m => m.Id != entity.Id
                           && m.EmployeeId == entity.EmployeeId
                           && m.StartDate.Date <= entity.EndDate.Date
                           && m.EndDate.Date >= entity.StartDate.Date);
        if (overlapping)
        {
            throw new UserFriendlyException(L("EmployeeDottedLineManagerConflictFound",
                await GetEmployeeLabelAsync(entity.EmployeeId)));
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

    private static EmployeeDottedLineManagerDto ToDto(EmployeeDottedLineManager entity)
    {
        return new EmployeeDottedLineManagerDto
        {
            Id = entity.Id,
            EmployeeId = entity.EmployeeId,
            EmployeeCode = entity.Employee?.Code,
            EmployeeFullNameEn = entity.Employee?.FullNameEn,
            ManagerId = entity.ManagerId,
            ManagerCode = entity.Manager?.Code,
            ManagerFullNameEn = entity.Manager?.FullNameEn,
            StartDate = entity.StartDate,
            EndDate = entity.EndDate
        };
    }
}
