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
using HCMv3.OrganizationManagement;
using HCMv3.PersonnelAdministration.Dto;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HCMv3.PersonnelAdministration;

/// <summary>
/// Application service for <see cref="EmployeeExtdWorkLocation"/> (ported from legacy XAF
/// EmployeeExtdWorkLocation business object). Ports legacy's PerformValidation: required fields,
/// EndDate &gt;= StartDate, no overlapping StartDate/EndDate window for the same Employee+WorkLocation, and no
/// overlap with an org assignment that already gives the employee that work location.
///
/// The record itself calculates nothing, as in legacy. What reads it is the geo punch
/// (<c>MyGeoPunchAppService</c>): while it is in force, its work location is one the employee may punch from when
/// their time policy allows punching from extended work locations.
/// </summary>
[AbpAuthorize(AppPermissions.Pages_PersonnelAdministration_EmployeeExtdWorkLocations)]
public class EmployeeExtdWorkLocationsAppService : HCMv3AppServiceBase, IEmployeeExtdWorkLocationsAppService
{
    private readonly IRepository<EmployeeExtdWorkLocation> _repository;
    private readonly IRepository<Employee> _employeeRepository;
    private readonly IRepository<WorkLocation> _workLocationRepository;
    private readonly IRepository<EmployeeOrgAssignment> _orgAssignmentRepository;

    public EmployeeExtdWorkLocationsAppService(
        IRepository<EmployeeExtdWorkLocation> repository,
        IRepository<Employee> employeeRepository,
        IRepository<WorkLocation> workLocationRepository,
        IRepository<EmployeeOrgAssignment> orgAssignmentRepository)
    {
        _repository = repository;
        _employeeRepository = employeeRepository;
        _workLocationRepository = workLocationRepository;
        _orgAssignmentRepository = orgAssignmentRepository;
    }

    [HttpPost]
    public async Task<PagedResultDto<EmployeeExtdWorkLocationDto>> GetAll(GetAllEmployeeExtdWorkLocationsInput input)
    {
        input.Normalize();
        var filter = input.Filter?.Trim();

        var query = _repository.GetAll()
            .Include(e => e.Employee)
            .Include(e => e.WorkLocation)
            .WhereIf(input.EmployeeId.HasValue, e => e.EmployeeId == input.EmployeeId.Value)
            .WhereIf(!filter.IsNullOrWhiteSpace(), e =>
                e.Employee.Code.Contains(filter) ||
                e.Employee.FullNameEn.Contains(filter) ||
                e.Employee.FullNameAr.Contains(filter) ||
                e.WorkLocation.NameEn.Contains(filter) ||
                e.WorkLocation.NameAr.Contains(filter));

        var totalCount = await query.CountAsync();

        var items = await query
            .OrderBy(input.Sorting)
            .PageBy(input)
            .ToListAsync();

        return new PagedResultDto<EmployeeExtdWorkLocationDto>(totalCount, items.Select(ToDto).ToList());
    }

    public async Task<GetEmployeeExtdWorkLocationForEditOutput> GetEmployeeExtdWorkLocationForEdit(EntityDto input)
    {
        var entity = await _repository.GetAll()
            .Include(e => e.Employee)
            .FirstOrDefaultAsync(e => e.Id == input.Id)
            ?? throw new EntityNotFoundException(typeof(EmployeeExtdWorkLocation), input.Id);

        return new GetEmployeeExtdWorkLocationForEditOutput
        {
            EmployeeExtdWorkLocation = new CreateOrEditEmployeeExtdWorkLocationDto
            {
                Id = entity.Id,
                EmployeeId = entity.EmployeeId,
                WorkLocationId = entity.WorkLocationId,
                StartDate = entity.StartDate,
                EndDate = entity.EndDate
            },
            EmployeeCode = entity.Employee?.Code,
            EmployeeFullNameEn = entity.Employee?.FullNameEn
        };
    }

    public async Task CreateOrEdit(CreateOrEditEmployeeExtdWorkLocationDto input)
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

    [AbpAuthorize(AppPermissions.Pages_PersonnelAdministration_EmployeeExtdWorkLocations_Create)]
    protected virtual async Task CreateAsync(CreateOrEditEmployeeExtdWorkLocationDto input)
    {
        var entity = MapToEntity(input, new EmployeeExtdWorkLocation());
        entity.TenantId = AbpSession.TenantId ?? 0;

        await ValidateEntityAsync(entity);
        await _repository.InsertAsync(entity);
    }

    [AbpAuthorize(AppPermissions.Pages_PersonnelAdministration_EmployeeExtdWorkLocations_Edit)]
    protected virtual async Task UpdateAsync(CreateOrEditEmployeeExtdWorkLocationDto input)
    {
        var entity = await _repository.GetAsync(input.Id.Value);
        MapToEntity(input, entity);

        await ValidateEntityAsync(entity);
        await _repository.UpdateAsync(entity);
    }

    [AbpAuthorize(AppPermissions.Pages_PersonnelAdministration_EmployeeExtdWorkLocations_Delete)]
    public async Task Delete(EntityDto input)
    {
        await _repository.DeleteAsync(input.Id);
    }

    /// <summary>Legacy's employee lookup has no criteria: every employee of the tenant is offered.</summary>
    [HttpPost]
    public async Task<ListResultDto<SimpleLookupDto>> GetEmployeesForLookup(GetEmployeeExtdWorkLocationEmployeesInput input)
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
    /// Every work location, as legacy's lookup. Offered here so that the dialog does not also need the
    /// permission for the Work Locations master screen.
    /// </summary>
    public async Task<ListResultDto<SimpleLookupDto>> GetWorkLocationsForLookup()
    {
        var items = await _workLocationRepository.GetAll()
            .OrderBy(w => w.NameEn)
            .Select(w => new SimpleLookupDto
            {
                Id = w.Id,
                Code = w.Code,
                NameEn = w.NameEn,
                NameAr = w.NameAr
            })
            .ToListAsync();

        return new ListResultDto<SimpleLookupDto>(items);
    }

    /// <summary>Legacy <c>EmployeeExtdWorkLocation.PerformValidation</c>, in the same order.</summary>
    private async Task ValidateEntityAsync(EmployeeExtdWorkLocation entity)
    {
        if (entity.EmployeeId <= 0)
        {
            throw new UserFriendlyException(L("EmployeeCannotBeBlank"));
        }

        if (entity.WorkLocationId <= 0)
        {
            throw new UserFriendlyException(L("WorkLocationCannotBeBlank"));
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
            .FirstOrDefaultAsync(e => e.Id != entity.Id && e.EmployeeId == entity.EmployeeId && e.WorkLocationId == entity.WorkLocationId
                && e.StartDate.Date <= entity.EndDate.Date && e.EndDate.Date >= entity.StartDate.Date);
        if (overlap != null)
        {
            throw new UserFriendlyException(L("EmployeeExtdWorkLocationOverlapFound",
                await GetEmployeeLabelAsync(entity.EmployeeId),
                await GetWorkLocationNameAsync(entity.WorkLocationId),
                FormatDate(overlap.StartDate),
                FormatDate(overlap.EndDate)));
        }

        // The employee already works there by default over those dates, so it is not an additional location.
        var assignment = await _orgAssignmentRepository.GetAll()
            .FirstOrDefaultAsync(a => a.EmployeeId == entity.EmployeeId && a.WorkLocationId == entity.WorkLocationId
                && a.StartDate.Date <= entity.EndDate.Date && a.EndDate.Date >= entity.StartDate.Date);
        if (assignment != null)
        {
            throw new UserFriendlyException(L("DefaultWorkLocationExistsInOrgAssignment",
                await GetEmployeeLabelAsync(entity.EmployeeId),
                await GetWorkLocationNameAsync(entity.WorkLocationId),
                FormatDate(assignment.StartDate),
                FormatDate(assignment.EndDate)));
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

    private async Task<string> GetWorkLocationNameAsync(int workLocationId)
    {
        return await _workLocationRepository.GetAll()
            .Where(w => w.Id == workLocationId)
            .Select(w => w.NameEn)
            .FirstOrDefaultAsync();
    }

    private static string FormatDate(DateTime date) => date.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);

    private static EmployeeExtdWorkLocation MapToEntity(CreateOrEditEmployeeExtdWorkLocationDto input, EmployeeExtdWorkLocation entity)
    {
        entity.EmployeeId = input.EmployeeId;
        entity.WorkLocationId = input.WorkLocationId;
        entity.StartDate = input.StartDate.Date;
        entity.EndDate = input.EndDate.Date;
        return entity;
    }

    private static EmployeeExtdWorkLocationDto ToDto(EmployeeExtdWorkLocation entity)
    {
        return new EmployeeExtdWorkLocationDto
        {
            Id = entity.Id,
            EmployeeId = entity.EmployeeId,
            EmployeeCode = entity.Employee?.Code,
            EmployeeFullNameEn = entity.Employee?.FullNameEn,
            WorkLocationId = entity.WorkLocationId,
            WorkLocationNameEn = entity.WorkLocation?.NameEn,
            StartDate = entity.StartDate,
            EndDate = entity.EndDate
        };
    }
}
