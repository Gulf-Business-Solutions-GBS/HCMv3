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
/// Application service for <see cref="EmployeeWorkExperience"/> (ported from legacy XAF
/// EmployeeWorkExperience business object). Legacy <c>PerformValidation</c> parity: blank checks,
/// EndDate &gt;= StartDate, and an (active, not commented out) overlap check per employee.
///
/// Its one calculation is Total Experience, worked out from the two dates
/// (<see cref="EmployeeWorkExperience.CalculateTotalExperience"/>) and never stored, as in legacy.
/// </summary>
[AbpAuthorize(AppPermissions.Pages_PersonnelAdministration_EmployeeWorkExperiences)]
public class EmployeeWorkExperiencesAppService : HCMv3AppServiceBase, IEmployeeWorkExperiencesAppService
{
    private readonly IRepository<EmployeeWorkExperience> _repository;
    private readonly IRepository<Employee> _employeeRepository;

    public EmployeeWorkExperiencesAppService(
        IRepository<EmployeeWorkExperience> repository,
        IRepository<Employee> employeeRepository)
    {
        _repository = repository;
        _employeeRepository = employeeRepository;
    }

    [HttpPost]
    public async Task<PagedResultDto<EmployeeWorkExperienceDto>> GetAll(GetAllEmployeeWorkExperiencesInput input)
    {
        input.Normalize();
        var filter = input.Filter?.Trim();

        var query = _repository.GetAll()
            .Include(w => w.Employee)
            .WhereIf(input.EmployeeId.HasValue, w => w.EmployeeId == input.EmployeeId.Value)
            .WhereIf(!filter.IsNullOrWhiteSpace(), w =>
                w.Employee.Code.Contains(filter) ||
                w.Employee.FullNameEn.Contains(filter) ||
                w.Employee.FullNameAr.Contains(filter) ||
                w.Company.Contains(filter) ||
                w.Position.Contains(filter) ||
                w.Location.Contains(filter) ||
                w.ReasonForLeaving.Contains(filter));

        var totalCount = await query.CountAsync();

        var items = await query
            .OrderBy(input.Sorting)
            .PageBy(input)
            .ToListAsync();

        return new PagedResultDto<EmployeeWorkExperienceDto>(totalCount, items.Select(ToDto).ToList());
    }

    public async Task<GetEmployeeWorkExperienceForEditOutput> GetEmployeeWorkExperienceForEdit(EntityDto input)
    {
        var entity = await _repository.GetAll()
            .Include(w => w.Employee)
            .FirstOrDefaultAsync(w => w.Id == input.Id)
            ?? throw new EntityNotFoundException(typeof(EmployeeWorkExperience), input.Id);

        return new GetEmployeeWorkExperienceForEditOutput
        {
            EmployeeWorkExperience = new CreateOrEditEmployeeWorkExperienceDto
            {
                Id = entity.Id,
                EmployeeId = entity.EmployeeId,
                StartDate = entity.StartDate,
                EndDate = entity.EndDate,
                Company = entity.Company,
                Position = entity.Position,
                Location = entity.Location,
                ReasonForLeaving = entity.ReasonForLeaving
            },
            EmployeeCode = entity.Employee?.Code,
            EmployeeFullNameEn = entity.Employee?.FullNameEn
        };
    }

    public async Task CreateOrEdit(CreateOrEditEmployeeWorkExperienceDto input)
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

    [AbpAuthorize(AppPermissions.Pages_PersonnelAdministration_EmployeeWorkExperiences_Create)]
    protected virtual async Task CreateAsync(CreateOrEditEmployeeWorkExperienceDto input)
    {
        var entity = MapToEntity(input, new EmployeeWorkExperience());
        entity.TenantId = AbpSession.TenantId ?? 0;

        await ValidateAsync(entity);
        await _repository.InsertAsync(entity);
    }

    [AbpAuthorize(AppPermissions.Pages_PersonnelAdministration_EmployeeWorkExperiences_Edit)]
    protected virtual async Task UpdateAsync(CreateOrEditEmployeeWorkExperienceDto input)
    {
        var entity = await _repository.GetAsync(input.Id.Value);
        MapToEntity(input, entity);

        await ValidateAsync(entity);
        await _repository.UpdateAsync(entity);
    }

    [AbpAuthorize(AppPermissions.Pages_PersonnelAdministration_EmployeeWorkExperiences_Delete)]
    public async Task Delete(EntityDto input)
    {
        await _repository.DeleteAsync(input.Id);
    }

    /// <summary>Legacy's employee lookup has no criteria: every employee of the tenant is offered.</summary>
    [HttpPost]
    public async Task<ListResultDto<SimpleLookupDto>> GetEmployeesForLookup(GetEmployeeWorkExperienceEmployeesInput input)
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

    /// <summary>Legacy <c>EmployeeWorkExperience.PerformValidation</c>, in the same order.</summary>
    private async Task ValidateAsync(EmployeeWorkExperience entity)
    {
        if (entity.EmployeeId <= 0)
        {
            throw new UserFriendlyException(L("EmployeeCannotBeBlank"));
        }

        if (entity.Company.IsNullOrWhiteSpace())
        {
            throw new UserFriendlyException(L("CompanyCannotBeBlank"));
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
            .Where(w => w.Id != entity.Id
                        && w.EmployeeId == entity.EmployeeId
                        && w.StartDate.Date <= entity.EndDate.Date
                        && w.EndDate.Date >= entity.StartDate.Date)
            .OrderBy(w => w.StartDate)
            .Select(w => new
            {
                Employee = w.Employee.Code + " " + w.Employee.FullNameEn,
                w.Company,
                w.StartDate,
                w.EndDate
            })
            .FirstOrDefaultAsync();
        if (overlapping != null)
        {
            // Legacy names the record already there.
            throw new UserFriendlyException(L("EmployeeWorkExperienceOverlapFound",
                overlapping.Employee,
                overlapping.Company,
                overlapping.StartDate.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture),
                overlapping.EndDate.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)));
        }
    }

    private static EmployeeWorkExperience MapToEntity(CreateOrEditEmployeeWorkExperienceDto input, EmployeeWorkExperience entity)
    {
        entity.EmployeeId = input.EmployeeId;
        entity.StartDate = input.StartDate.Date;
        entity.EndDate = input.EndDate.Date;
        entity.Company = input.Company;
        entity.Position = input.Position;
        entity.Location = input.Location;
        entity.ReasonForLeaving = input.ReasonForLeaving;
        return entity;
    }

    private static EmployeeWorkExperienceDto ToDto(EmployeeWorkExperience entity)
    {
        var (years, months) = EmployeeWorkExperience.CalculateTotalExperience(entity.StartDate, entity.EndDate);

        return new EmployeeWorkExperienceDto
        {
            Id = entity.Id,
            EmployeeId = entity.EmployeeId,
            EmployeeCode = entity.Employee?.Code,
            EmployeeFullNameEn = entity.Employee?.FullNameEn,
            StartDate = entity.StartDate,
            EndDate = entity.EndDate,
            TotalExperienceYears = years,
            TotalExperienceMonths = months,
            Company = entity.Company,
            Position = entity.Position,
            Location = entity.Location,
            ReasonForLeaving = entity.ReasonForLeaving
        };
    }
}
