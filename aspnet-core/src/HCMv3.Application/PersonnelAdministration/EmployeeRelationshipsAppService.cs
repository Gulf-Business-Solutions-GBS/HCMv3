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
using HCMv3.GeneralMasterInfo;
using HCMv3.GeneralMasterInfo.Dto;
using HCMv3.PersonnelAdministration.Dto;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HCMv3.PersonnelAdministration;

/// <summary>
/// Application service for <see cref="EmployeeRelationship"/> (ported from legacy XAF
/// EmployeeRelationship business object). Legacy <c>PerformValidation</c> parity: blank checks,
/// EndDate &gt;= StartDate, and an overlap/duplicate check per employee + relationship type.
///
/// The record calculates nothing, as in legacy: its only derived values are the two dates, which start as
/// today in the dialog (legacy <c>AfterConstruction</c>). Performance appraisals read it to add reviewers.
/// </summary>
[AbpAuthorize(AppPermissions.Pages_PersonnelAdministration_EmployeeRelationships)]
public class EmployeeRelationshipsAppService : HCMv3AppServiceBase, IEmployeeRelationshipsAppService
{
    private readonly IRepository<EmployeeRelationship> _repository;
    private readonly IRepository<Employee> _employeeRepository;
    private readonly IRepository<RelationshipType> _relationshipTypeRepository;

    public EmployeeRelationshipsAppService(
        IRepository<EmployeeRelationship> repository,
        IRepository<Employee> employeeRepository,
        IRepository<RelationshipType> relationshipTypeRepository)
    {
        _repository = repository;
        _employeeRepository = employeeRepository;
        _relationshipTypeRepository = relationshipTypeRepository;
    }

    [HttpPost]
    public async Task<PagedResultDto<EmployeeRelationshipDto>> GetAll(GetAllEmployeeRelationshipsInput input)
    {
        input.Normalize();
        var filter = input.Filter?.Trim();

        var query = _repository.GetAll()
            .Include(r => r.Employee)
            .Include(r => r.RelatedEmployee)
            .Include(r => r.RelationshipType)
            .WhereIf(input.EmployeeId.HasValue, r => r.EmployeeId == input.EmployeeId.Value)
            .WhereIf(!filter.IsNullOrWhiteSpace(), r =>
                r.Employee.Code.Contains(filter) ||
                r.Employee.FullNameEn.Contains(filter) ||
                r.Employee.FullNameAr.Contains(filter) ||
                r.RelatedEmployee.Code.Contains(filter) ||
                r.RelatedEmployee.FullNameEn.Contains(filter) ||
                r.RelatedEmployee.FullNameAr.Contains(filter) ||
                r.RelationshipType.NameEn.Contains(filter) ||
                r.RelationshipType.NameAr.Contains(filter));

        var totalCount = await query.CountAsync();

        var items = await query
            .OrderBy(input.Sorting)
            .PageBy(input)
            .ToListAsync();

        return new PagedResultDto<EmployeeRelationshipDto>(totalCount, items.Select(ToDto).ToList());
    }

    public async Task<GetEmployeeRelationshipForEditOutput> GetEmployeeRelationshipForEdit(EntityDto input)
    {
        var entity = await _repository.GetAll()
            .Include(r => r.Employee)
            .Include(r => r.RelatedEmployee)
            .Include(r => r.RelationshipType)
            .FirstOrDefaultAsync(r => r.Id == input.Id)
            ?? throw new EntityNotFoundException(typeof(EmployeeRelationship), input.Id);

        return new GetEmployeeRelationshipForEditOutput
        {
            EmployeeRelationship = new CreateOrEditEmployeeRelationshipDto
            {
                Id = entity.Id,
                EmployeeId = entity.EmployeeId,
                RelationshipTypeId = entity.RelationshipTypeId,
                RelatedEmployeeId = entity.RelatedEmployeeId,
                StartDate = entity.StartDate,
                EndDate = entity.EndDate
            },
            EmployeeCode = entity.Employee?.Code,
            EmployeeFullNameEn = entity.Employee?.FullNameEn,
            RelationshipTypeName = entity.RelationshipType?.NameEn,
            RelatedEmployeeCode = entity.RelatedEmployee?.Code,
            RelatedEmployeeFullNameEn = entity.RelatedEmployee?.FullNameEn
        };
    }

    public async Task CreateOrEdit(CreateOrEditEmployeeRelationshipDto input)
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

    [AbpAuthorize(AppPermissions.Pages_PersonnelAdministration_EmployeeRelationships_Create)]
    protected virtual async Task CreateAsync(CreateOrEditEmployeeRelationshipDto input)
    {
        var entity = new EmployeeRelationship
        {
            TenantId = AbpSession.TenantId ?? 0,
            EmployeeId = input.EmployeeId,
            RelationshipTypeId = input.RelationshipTypeId,
            RelatedEmployeeId = input.RelatedEmployeeId,
            StartDate = input.StartDate.Date,
            EndDate = input.EndDate.Date
        };

        await ValidateAsync(entity);
        await _repository.InsertAsync(entity);
    }

    [AbpAuthorize(AppPermissions.Pages_PersonnelAdministration_EmployeeRelationships_Edit)]
    protected virtual async Task UpdateAsync(CreateOrEditEmployeeRelationshipDto input)
    {
        var entity = await _repository.GetAsync(input.Id.Value);
        entity.EmployeeId = input.EmployeeId;
        entity.RelationshipTypeId = input.RelationshipTypeId;
        entity.RelatedEmployeeId = input.RelatedEmployeeId;
        entity.StartDate = input.StartDate.Date;
        entity.EndDate = input.EndDate.Date;

        await ValidateAsync(entity);
        await _repository.UpdateAsync(entity);
    }

    [AbpAuthorize(AppPermissions.Pages_PersonnelAdministration_EmployeeRelationships_Delete)]
    public async Task Delete(EntityDto input)
    {
        await _repository.DeleteAsync(input.Id);
    }

    /// <summary>Legacy's employee lookups have no criteria: every employee of the tenant is offered.</summary>
    [HttpPost]
    public async Task<ListResultDto<SimpleLookupDto>> GetEmployeesForLookup(GetEmployeeRelationshipEmployeesInput input)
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

    public async Task<ListResultDto<SimpleLookupDto>> GetRelationshipTypesForLookup()
    {
        var items = await _relationshipTypeRepository.GetAll()
            .OrderBy(t => t.NameEn)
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

    /// <summary>Legacy <c>EmployeeRelationship.PerformValidation</c>, in the same order.</summary>
    private async Task ValidateAsync(EmployeeRelationship entity)
    {
        if (entity.EmployeeId <= 0)
        {
            throw new UserFriendlyException(L("EmployeeCannotBeBlank"));
        }

        if (entity.RelationshipTypeId <= 0)
        {
            throw new UserFriendlyException(L("RelationshipTypeCannotBeBlank"));
        }

        if (entity.RelatedEmployeeId <= 0)
        {
            throw new UserFriendlyException(L("RelatedEmployeeCannotBeBlank"));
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
            .Where(r => r.Id != entity.Id
                        && r.EmployeeId == entity.EmployeeId
                        && r.RelationshipTypeId == entity.RelationshipTypeId
                        && r.StartDate.Date <= entity.EndDate.Date
                        && r.EndDate.Date >= entity.StartDate.Date)
            .OrderBy(r => r.StartDate)
            .Select(r => new
            {
                Employee = r.Employee.Code + " " + r.Employee.FullNameEn,
                RelationshipType = r.RelationshipType.NameEn,
                RelatedEmployee = r.RelatedEmployee.Code + " " + r.RelatedEmployee.FullNameEn,
                r.StartDate,
                r.EndDate
            })
            .FirstOrDefaultAsync();
        if (overlapping != null)
        {
            // Legacy names the record already there, all five fields of it.
            throw new UserFriendlyException(L("EmployeeRelationshipOverlapFound",
                overlapping.Employee,
                overlapping.RelationshipType,
                overlapping.RelatedEmployee,
                overlapping.StartDate.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture),
                overlapping.EndDate.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)));
        }
    }

    private static EmployeeRelationshipDto ToDto(EmployeeRelationship entity)
    {
        return new EmployeeRelationshipDto
        {
            Id = entity.Id,
            EmployeeId = entity.EmployeeId,
            EmployeeCode = entity.Employee?.Code,
            EmployeeFullNameEn = entity.Employee?.FullNameEn,
            RelationshipTypeId = entity.RelationshipTypeId,
            RelationshipTypeName = entity.RelationshipType?.NameEn,
            RelatedEmployeeId = entity.RelatedEmployeeId,
            RelatedEmployeeCode = entity.RelatedEmployee?.Code,
            RelatedEmployeeFullNameEn = entity.RelatedEmployee?.FullNameEn,
            StartDate = entity.StartDate,
            EndDate = entity.EndDate
        };
    }
}
