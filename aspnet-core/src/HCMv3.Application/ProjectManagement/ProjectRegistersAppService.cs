using System.Collections.Generic;
using System.Linq;
using System.Linq.Dynamic.Core;
using System.Threading.Tasks;
using Abp.Application.Services.Dto;
using Abp.Authorization;
using Abp.Domain.Entities;
using Abp.Domain.Repositories;
using Abp.Linq.Extensions;
using HCMv3.Authorization;
using HCMv3.ProjectManagement.Dto;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HCMv3.ProjectManagement;

/// <summary>
/// Application service for the per-employee-per-period project register (ported from legacy XAF
/// ProjectRegister business object). As in the legacy HRMS, the register's Project Register Detail lines are
/// read and saved together with it -- they are an aggregated grid inside the register, not a screen of their
/// own. Legacy <c>PerformValidation</c> was an empty no-op, so there is no business validation beyond that.
/// </summary>
[AbpAuthorize(AppPermissions.Pages_ProjectManagement_ProjectRegisters)]
public class ProjectRegistersAppService : HCMv3AppServiceBase, IProjectRegistersAppService
{
    private readonly IRepository<ProjectRegister> _projectRegisterRepository;
    private readonly IRepository<ProjectRegisterDetail> _detailRepository;

    public ProjectRegistersAppService(
        IRepository<ProjectRegister> projectRegisterRepository,
        IRepository<ProjectRegisterDetail> detailRepository)
    {
        _projectRegisterRepository = projectRegisterRepository;
        _detailRepository = detailRepository;
    }

    [HttpPost]
    public async Task<PagedResultDto<ProjectRegisterDto>> GetAll(GetAllProjectRegistersInput input)
    {
        input.Normalize();
        var filter = string.IsNullOrWhiteSpace(input.Filter) ? null : input.Filter.Trim();

        var query = _projectRegisterRepository.GetAll()
            .Include(r => r.Employee)
            .WhereIf(input.EmployeeId.HasValue, r => r.EmployeeId == input.EmployeeId)
            .WhereIf(filter != null, r =>
                (r.Employee.Code != null && r.Employee.Code.Contains(filter))
                || (r.Employee.FullNameEn != null && r.Employee.FullNameEn.Contains(filter))
                || (r.Employee.FullNameAr != null && r.Employee.FullNameAr.Contains(filter)));

        var totalCount = await query.CountAsync();

        var items = await query
            .OrderBy(input.Sorting)
            .PageBy(input)
            .ToListAsync();

        return new PagedResultDto<ProjectRegisterDto>(
            totalCount,
            items.Select(ToDto).ToList());
    }

    public async Task<GetProjectRegisterForEditOutput> GetProjectRegisterForEdit(EntityDto input)
    {
        var entity = await _projectRegisterRepository.GetAsync(input.Id);

        var dto = ToCreateOrEditDto(entity);
        dto.Details = await GetDetailsAsync(entity.Id);

        return new GetProjectRegisterForEditOutput
        {
            ProjectRegister = dto
        };
    }

    public async Task CreateOrEdit(CreateOrEditProjectRegisterDto input)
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

    /// <summary>Deletes the register with its detail lines, as the legacy aggregated association did.</summary>
    [AbpAuthorize(AppPermissions.Pages_ProjectManagement_ProjectRegisters_Delete)]
    public async Task Delete(EntityDto input)
    {
        var detailIds = await _detailRepository.GetAll()
            .Where(d => d.ProjectRegisterId == input.Id)
            .Select(d => d.Id)
            .ToListAsync();

        foreach (var detailId in detailIds)
        {
            await _detailRepository.DeleteAsync(detailId);
        }

        await _projectRegisterRepository.DeleteAsync(input.Id);
    }

    [AbpAuthorize(AppPermissions.Pages_ProjectManagement_ProjectRegisters_Create)]
    protected virtual async Task CreateAsync(CreateOrEditProjectRegisterDto input)
    {
        var entity = MapToEntity(input, new ProjectRegister());
        entity.TenantId = AbpSession.TenantId ?? 0;

        await _projectRegisterRepository.InsertAsync(entity);
        await CurrentUnitOfWork.SaveChangesAsync();

        await SaveDetailsAsync(entity, input.Details);
    }

    [AbpAuthorize(AppPermissions.Pages_ProjectManagement_ProjectRegisters_Edit)]
    protected virtual async Task UpdateAsync(CreateOrEditProjectRegisterDto input)
    {
        var entity = await _projectRegisterRepository.GetAsync(input.Id.Value);
        entity = MapToEntity(input, entity);

        await _projectRegisterRepository.UpdateAsync(entity);

        await SaveDetailsAsync(entity, input.Details);
    }

    /// <summary>The register's lines in the order they were added, or null for a user who may not see them.</summary>
    private async Task<List<ProjectRegisterLineDto>> GetDetailsAsync(int projectRegisterId)
    {
        if (!await PermissionChecker.IsGrantedAsync(AppPermissions.Pages_ProjectManagement_ProjectRegisterDetails))
        {
            return null;
        }

        return await _detailRepository.GetAll()
            .Where(d => d.ProjectRegisterId == projectRegisterId)
            .OrderBy(d => d.Id)
            .Select(d => new ProjectRegisterLineDto
            {
                Id = d.Id,
                ProjectId = d.ProjectId,
                ProjectName = d.Project.NameEn,
                WageTypeId = d.WageTypeId,
                WageTypeName = d.WageType.NameEn,
                Number = d.Number,
                Amount = d.Amount
            })
            .ToListAsync();
    }

    /// <summary>
    /// Makes the register's saved lines match <paramref name="lines"/>; null leaves them as they are. Each kind of
    /// change needs the same permission it needed on the old Project Register Details screen; an untouched line
    /// needs none.
    /// </summary>
    private async Task SaveDetailsAsync(ProjectRegister register, List<ProjectRegisterLineDto> lines)
    {
        if (lines == null)
        {
            return;
        }

        var existing = await _detailRepository.GetAll()
            .Where(d => d.ProjectRegisterId == register.Id)
            .ToListAsync();

        foreach (var removed in existing.Where(d => lines.All(l => l.Id != d.Id)))
        {
            await PermissionChecker.AuthorizeAsync(AppPermissions.Pages_ProjectManagement_ProjectRegisterDetails_Delete);
            await _detailRepository.DeleteAsync(removed.Id);
        }

        foreach (var line in lines)
        {
            if (!line.Id.HasValue)
            {
                await PermissionChecker.AuthorizeAsync(AppPermissions.Pages_ProjectManagement_ProjectRegisterDetails_Create);
                await _detailRepository.InsertAsync(new ProjectRegisterDetail
                {
                    TenantId = register.TenantId,
                    ProjectRegisterId = register.Id,
                    ProjectId = line.ProjectId,
                    WageTypeId = line.WageTypeId,
                    Number = line.Number,
                    Amount = line.Amount
                });
                continue;
            }

            // Looked up among this register's own lines, so a line of another register cannot be changed through it.
            var detail = existing.FirstOrDefault(d => d.Id == line.Id.Value)
                         ?? throw new EntityNotFoundException(typeof(ProjectRegisterDetail), line.Id.Value);

            if (detail.ProjectId == line.ProjectId
                && detail.WageTypeId == line.WageTypeId
                && detail.Number.Equals(line.Number)
                && detail.Amount.Equals(line.Amount))
            {
                continue;
            }

            await PermissionChecker.AuthorizeAsync(AppPermissions.Pages_ProjectManagement_ProjectRegisterDetails_Edit);
            detail.ProjectId = line.ProjectId;
            detail.WageTypeId = line.WageTypeId;
            detail.Number = line.Number;
            detail.Amount = line.Amount;
            await _detailRepository.UpdateAsync(detail);
        }
    }

    private static ProjectRegister MapToEntity(CreateOrEditProjectRegisterDto input, ProjectRegister entity)
    {
        entity.EmployeeId = input.EmployeeId;
        entity.Period = input.Period;

        return entity;
    }

    private static ProjectRegisterDto ToDto(ProjectRegister entity)
    {
        return new ProjectRegisterDto
        {
            Id = entity.Id,
            EmployeeId = entity.EmployeeId,
            EmployeeCode = entity.Employee?.Code,
            EmployeeName = entity.Employee?.FullNameEn,
            Period = entity.Period
        };
    }

    private static CreateOrEditProjectRegisterDto ToCreateOrEditDto(ProjectRegister entity)
    {
        return new CreateOrEditProjectRegisterDto
        {
            Id = entity.Id,
            EmployeeId = entity.EmployeeId,
            Period = entity.Period
        };
    }
}
