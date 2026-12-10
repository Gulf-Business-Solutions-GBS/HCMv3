using System;
using System.Linq;
using System.Linq.Dynamic.Core;
using System.Threading.Tasks;
using Abp.Application.Services.Dto;
using Abp.Authorization;
using Abp.Domain.Repositories;
using Abp.Extensions;
using Abp.Linq.Extensions;
using HCMv3.Authorization;
using HCMv3.GeneralMasterInfo.Dto;
using HCMv3.PersonnelAdministration.Dto;
using HCMv3.PersonnelAdministration.Services;
using HCMv3.Storage;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HCMv3.PersonnelAdministration;

/// <summary>
/// Application service for <see cref="EmployeeEducation"/> (ported from legacy XAF
/// EmployeeEducation business object). Employee, Effective Date, Education and Education Branch are required;
/// nothing else is validated, as in legacy. The End Date is never entered:
/// <see cref="EmployeeEducationEndDateChain"/> recomputes it for all the employee's records on every save and
/// delete. Attachments (legacy <c>DocAttachment</c>) are removed with the record.
/// </summary>
[AbpAuthorize(AppPermissions.Pages_PersonnelAdministration_EmployeeEducations)]
public class EmployeeEducationsAppService : HCMv3AppServiceBase, IEmployeeEducationsAppService
{
    private readonly IRepository<EmployeeEducation> _repository;
    private readonly IRepository<Employee> _employeeRepository;
    private readonly EmployeeEducationEndDateChain _endDateChain;
    private readonly IAttachmentManager _attachmentManager;

    public EmployeeEducationsAppService(
        IRepository<EmployeeEducation> repository,
        IRepository<Employee> employeeRepository,
        EmployeeEducationEndDateChain endDateChain,
        IAttachmentManager attachmentManager)
    {
        _repository = repository;
        _employeeRepository = employeeRepository;
        _endDateChain = endDateChain;
        _attachmentManager = attachmentManager;
    }

    [HttpPost]
    public async Task<PagedResultDto<EmployeeEducationDto>> GetAll(GetAllEmployeeEducationsInput input)
    {
        input.Normalize();
        var filter = input.Filter?.Trim();

        var query = _repository.GetAll()
            .Include(e => e.Employee)
            .Include(e => e.Education)
            .Include(e => e.EducationBranch)
            .Include(e => e.University)
            .Include(e => e.Institution)
            .Include(e => e.Country)
            .WhereIf(input.EmployeeId.HasValue, e => e.EmployeeId == input.EmployeeId.Value)
            .WhereIf(!filter.IsNullOrWhiteSpace(), e =>
                e.Employee.Code.Contains(filter) ||
                e.Employee.FullNameEn.Contains(filter) ||
                e.Employee.FullNameAr.Contains(filter) ||
                e.Education.NameEn.Contains(filter) ||
                e.EducationBranch.NameEn.Contains(filter));

        var totalCount = await query.CountAsync();

        var items = await query
            .OrderBy(input.Sorting)
            .PageBy(input)
            .ToListAsync();

        return new PagedResultDto<EmployeeEducationDto>(totalCount, items.Select(ToDto).ToList());
    }

    public async Task<GetEmployeeEducationForEditOutput> GetEmployeeEducationForEdit(EntityDto input)
    {
        var entity = await _repository.GetAll()
            .Include(e => e.Employee)
            .FirstOrDefaultAsync(e => e.Id == input.Id)
            ?? throw new Abp.Domain.Entities.EntityNotFoundException(typeof(EmployeeEducation), input.Id);

        return new GetEmployeeEducationForEditOutput
        {
            EmployeeCode = entity.Employee?.Code,
            EmployeeFullNameEn = entity.Employee?.FullNameEn,
            EmployeeEducation = new CreateOrEditEmployeeEducationDto
            {
                Id = entity.Id,
                EmployeeId = entity.EmployeeId,
                StartDate = entity.StartDate,
                EducationId = entity.EducationId,
                EducationBranchId = entity.EducationBranchId,
                UniversityId = entity.UniversityId,
                InstitutionId = entity.InstitutionId,
                CountryId = entity.CountryId,
                Location = entity.Location,
                DurationOfCourse = entity.DurationOfCourse,
                Grade = entity.Grade,
                YearOfPassing = entity.YearOfPassing
            }
        };
    }

    public async Task CreateOrEdit(CreateOrEditEmployeeEducationDto input)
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

    [AbpAuthorize(AppPermissions.Pages_PersonnelAdministration_EmployeeEducations_Create)]
    protected virtual async Task CreateAsync(CreateOrEditEmployeeEducationDto input)
    {
        var entity = MapToEntity(input, new EmployeeEducation());
        entity.TenantId = AbpSession.TenantId ?? 0;
        await _repository.InsertAsync(entity);

        await _endDateChain.RecalculateAsync(entity.EmployeeId);
    }

    [AbpAuthorize(AppPermissions.Pages_PersonnelAdministration_EmployeeEducations_Edit)]
    protected virtual async Task UpdateAsync(CreateOrEditEmployeeEducationDto input)
    {
        var entity = await _repository.GetAsync(input.Id.Value);
        var previousEmployeeId = entity.EmployeeId;
        MapToEntity(input, entity);
        await _repository.UpdateAsync(entity);

        await _endDateChain.RecalculateAsync(entity.EmployeeId);
        if (previousEmployeeId != entity.EmployeeId)
        {
            await _endDateChain.RecalculateAsync(previousEmployeeId);
        }
    }

    [AbpAuthorize(AppPermissions.Pages_PersonnelAdministration_EmployeeEducations_Delete)]
    public async Task Delete(EntityDto input)
    {
        var entity = await _repository.GetAsync(input.Id);
        await _repository.DeleteAsync(entity);
        await _attachmentManager.DeleteAllAsync(EmployeeEducationAttachmentOwnerPolicy.Type, entity.Id.ToString());

        await _endDateChain.RecalculateAsync(entity.EmployeeId);
    }

    public async Task<ListResultDto<SimpleLookupDto>> GetEmployeesForLookup(GetEmployeeEducationEmployeesInput input)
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

    private static EmployeeEducation MapToEntity(CreateOrEditEmployeeEducationDto input, EmployeeEducation entity)
    {
        entity.EmployeeId = input.EmployeeId;
        entity.StartDate = input.StartDate.Date;
        if (entity.EndDate == default)
        {
            // Placeholder until the end-date chain runs after the save.
            entity.EndDate = EmployeeEducationEndDateChain.OpenEnded;
        }
        entity.EducationId = input.EducationId;
        entity.EducationBranchId = input.EducationBranchId;
        entity.UniversityId = input.UniversityId;
        entity.InstitutionId = input.InstitutionId;
        entity.CountryId = input.CountryId;
        entity.Location = input.Location;
        entity.DurationOfCourse = input.DurationOfCourse;
        entity.Grade = input.Grade;
        entity.YearOfPassing = input.YearOfPassing;
        return entity;
    }

    private static EmployeeEducationDto ToDto(EmployeeEducation entity)
    {
        return new EmployeeEducationDto
        {
            Id = entity.Id,
            EmployeeId = entity.EmployeeId,
            EmployeeCode = entity.Employee?.Code,
            EmployeeFullNameEn = entity.Employee?.FullNameEn,
            StartDate = entity.StartDate,
            EndDate = entity.EndDate,
            EducationId = entity.EducationId,
            EducationName = entity.Education?.NameEn,
            EducationBranchId = entity.EducationBranchId,
            EducationBranchName = entity.EducationBranch?.NameEn,
            UniversityId = entity.UniversityId,
            UniversityName = entity.University?.NameEn,
            InstitutionId = entity.InstitutionId,
            InstitutionName = entity.Institution?.NameEn,
            CountryId = entity.CountryId,
            CountryName = entity.Country?.NameEn,
            Location = entity.Location,
            DurationOfCourse = entity.DurationOfCourse,
            Grade = entity.Grade,
            YearOfPassing = entity.YearOfPassing
        };
    }
}
