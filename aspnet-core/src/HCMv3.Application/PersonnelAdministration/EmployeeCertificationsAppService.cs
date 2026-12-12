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
/// Application service for <see cref="EmployeeCertification"/> (ported from legacy XAF
/// EmployeeCertification business object). Legacy <c>PerformValidation</c> is ported as is: blank fields,
/// EndDate &gt;= StartDate, and one record per employee and certificate. Periods may overlap.
/// </summary>
[AbpAuthorize(AppPermissions.Pages_PersonnelAdministration_EmployeeCertifications)]
public class EmployeeCertificationsAppService : HCMv3AppServiceBase, IEmployeeCertificationsAppService
{
    private readonly IRepository<EmployeeCertification> _repository;
    private readonly IRepository<Employee> _employeeRepository;

    public EmployeeCertificationsAppService(
        IRepository<EmployeeCertification> repository,
        IRepository<Employee> employeeRepository)
    {
        _repository = repository;
        _employeeRepository = employeeRepository;
    }

    [HttpPost]
    public async Task<PagedResultDto<EmployeeCertificationDto>> GetAll(GetAllEmployeeCertificationsInput input)
    {
        input.Normalize();
        var filter = input.Filter?.Trim();

        var query = _repository.GetAll()
            .Include(c => c.Employee)
            .Include(c => c.Institution)
            .WhereIf(input.EmployeeId.HasValue, c => c.EmployeeId == input.EmployeeId.Value)
            .WhereIf(input.CertificationType.HasValue, c => c.CertificationType == input.CertificationType.Value)
            .WhereIf(!filter.IsNullOrWhiteSpace(), c =>
                c.Employee.Code.Contains(filter) ||
                c.Employee.FullNameEn.Contains(filter) ||
                c.Employee.FullNameAr.Contains(filter) ||
                c.Course.Contains(filter) ||
                c.Institution.NameEn.Contains(filter) ||
                c.Duration.Contains(filter) ||
                c.Certificate.Contains(filter) ||
                c.Grade.Contains(filter));

        var totalCount = await query.CountAsync();

        var items = await query
            .OrderBy(input.Sorting)
            .PageBy(input)
            .ToListAsync();

        return new PagedResultDto<EmployeeCertificationDto>(totalCount, items.Select(ToDto).ToList());
    }

    public async Task<GetEmployeeCertificationForEditOutput> GetEmployeeCertificationForEdit(EntityDto input)
    {
        var entity = await _repository.GetAll()
            .Include(c => c.Employee)
            .FirstOrDefaultAsync(c => c.Id == input.Id)
            ?? throw new EntityNotFoundException(typeof(EmployeeCertification), input.Id);

        return new GetEmployeeCertificationForEditOutput
        {
            EmployeeCertification = new CreateOrEditEmployeeCertificationDto
            {
                Id = entity.Id,
                EmployeeId = entity.EmployeeId,
                StartDate = entity.StartDate,
                EndDate = entity.EndDate,
                Course = entity.Course,
                InstitutionId = entity.InstitutionId,
                Duration = entity.Duration,
                Certificate = entity.Certificate,
                Grade = entity.Grade,
                CertificationType = entity.CertificationType
            },
            EmployeeCode = entity.Employee?.Code,
            EmployeeFullNameEn = entity.Employee?.FullNameEn
        };
    }

    public async Task CreateOrEdit(CreateOrEditEmployeeCertificationDto input)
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

    [AbpAuthorize(AppPermissions.Pages_PersonnelAdministration_EmployeeCertifications_Create)]
    protected virtual async Task CreateAsync(CreateOrEditEmployeeCertificationDto input)
    {
        var entity = MapToEntity(input, new EmployeeCertification());
        entity.TenantId = AbpSession.TenantId ?? 0;

        await ValidateAsync(entity);
        await _repository.InsertAsync(entity);
    }

    [AbpAuthorize(AppPermissions.Pages_PersonnelAdministration_EmployeeCertifications_Edit)]
    protected virtual async Task UpdateAsync(CreateOrEditEmployeeCertificationDto input)
    {
        var entity = await _repository.GetAsync(input.Id.Value);
        MapToEntity(input, entity);

        await ValidateAsync(entity);
        await _repository.UpdateAsync(entity);
    }

    [AbpAuthorize(AppPermissions.Pages_PersonnelAdministration_EmployeeCertifications_Delete)]
    public async Task Delete(EntityDto input)
    {
        await _repository.DeleteAsync(input.Id);
    }

    /// <summary>Legacy's Employee lookup has no criteria: every employee of the tenant is offered.</summary>
    [HttpPost]
    public async Task<ListResultDto<SimpleLookupDto>> GetEmployeesForLookup(GetEmployeeCertificationEmployeesInput input)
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
    /// Legacy <c>EmployeeCertification.PerformValidation</c>, in the same order. Blank Course and Certificate are
    /// refused by the DTO.
    /// </summary>
    private async Task ValidateAsync(EmployeeCertification entity)
    {
        if (entity.EmployeeId <= 0)
        {
            throw new UserFriendlyException(L("EmployeeCannotBeBlank"));
        }

        if (entity.InstitutionId <= 0)
        {
            throw new UserFriendlyException(L("InstitutionCannotBeBlank"));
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

        var duplicate = await _repository.GetAll()
            .Where(c => c.Id != entity.Id && c.EmployeeId == entity.EmployeeId && c.Certificate == entity.Certificate)
            .Select(c => new { c.Employee.Code, c.Employee.FullNameEn, c.Certificate })
            .FirstOrDefaultAsync();
        if (duplicate != null)
        {
            throw new UserFriendlyException(L(
                "EmployeeCertificationAlreadyExists",
                duplicate.Code + " - " + duplicate.FullNameEn,
                duplicate.Certificate));
        }
    }

    private static EmployeeCertification MapToEntity(CreateOrEditEmployeeCertificationDto input, EmployeeCertification entity)
    {
        entity.EmployeeId = input.EmployeeId;
        entity.StartDate = input.StartDate.Date;
        entity.EndDate = input.EndDate.Date;
        entity.Course = input.Course;
        entity.InstitutionId = input.InstitutionId;
        entity.Duration = input.Duration;
        entity.Certificate = input.Certificate;
        entity.Grade = input.Grade;
        entity.CertificationType = input.CertificationType;
        return entity;
    }

    private static EmployeeCertificationDto ToDto(EmployeeCertification entity)
    {
        return new EmployeeCertificationDto
        {
            Id = entity.Id,
            EmployeeId = entity.EmployeeId,
            EmployeeCode = entity.Employee?.Code,
            EmployeeFullNameEn = entity.Employee?.FullNameEn,
            StartDate = entity.StartDate,
            EndDate = entity.EndDate,
            Course = entity.Course,
            InstitutionId = entity.InstitutionId,
            InstitutionName = entity.Institution?.NameEn,
            Duration = entity.Duration,
            Certificate = entity.Certificate,
            Grade = entity.Grade,
            CertificationType = entity.CertificationType,
            CodeCertificate = entity.GetCodeCertificate()
        };
    }
}
