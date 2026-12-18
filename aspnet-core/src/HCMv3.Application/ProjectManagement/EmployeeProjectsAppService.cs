using System;
using System.Collections.Generic;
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
using HCMv3.ProjectManagement.Dto;
using HCMv3.ProjectManagement.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HCMv3.ProjectManagement;

/// <summary>
/// Application service for <see cref="EmployeeProject"/> and its aggregated <see cref="EmployeeProjectDetail"/>
/// rows (ported from legacy XAF <c>HCM10.Module.BusinessObjects.ProjectManagement.EmployeeProject</c> /
/// <c>EmployeeProjectDetail</c>). As in the legacy detail view, the header and its Project Detail grid are
/// edited together and saved in one call, so every legacy <c>PerformValidation</c> rule of both objects is
/// enforced at save time:
/// <list type="bullet">
/// <item><description>Header: StartDate is the 1st of a month, EndDate is the last day of that month, and no
/// other Employee Project of the same employee overlaps it.</description></item>
/// <item><description>At least one Project Detail row.</description></item>
/// <item><description>Each row: Project set; dates inside the header's period; no other row of the same
/// Project overlaps it.</description></item>
/// <item><description>CostingMethod Percentage: each row 1..100 and the rows total at most 100.</description></item>
/// </list>
/// Calendar Days and Work Days (legacy non-persistent getters) are calculated by
/// <see cref="IEmployeeProjectDayCalculator"/>.
/// </summary>
[AbpAuthorize(AppPermissions.Pages_ProjectManagement_EmployeeProjects)]
public class EmployeeProjectsAppService : HCMv3AppServiceBase, IEmployeeProjectsAppService
{
    private readonly IRepository<EmployeeProject> _employeeProjectRepository;
    private readonly IRepository<EmployeeProjectDetail> _employeeProjectDetailRepository;
    private readonly IRepository<Project> _projectRepository;
    private readonly IEmployeeProjectDayCalculator _dayCalculator;

    public EmployeeProjectsAppService(
        IRepository<EmployeeProject> employeeProjectRepository,
        IRepository<EmployeeProjectDetail> employeeProjectDetailRepository,
        IRepository<Project> projectRepository,
        IEmployeeProjectDayCalculator dayCalculator)
    {
        _employeeProjectRepository = employeeProjectRepository;
        _employeeProjectDetailRepository = employeeProjectDetailRepository;
        _projectRepository = projectRepository;
        _dayCalculator = dayCalculator;
    }

    [HttpPost]
    public async Task<PagedResultDto<EmployeeProjectDto>> GetAll(GetAllEmployeeProjectsInput input)
    {
        input.Normalize();

        var query = _employeeProjectRepository.GetAll()
            .Include(ep => ep.Employee)
            .WhereIf(input.EmployeeId.HasValue, ep => ep.EmployeeId == input.EmployeeId)
            .WhereIf(!input.Filter.IsNullOrWhiteSpace(), ep =>
                ep.Employee.Code.Contains(input.Filter) ||
                ep.Employee.FullNameEn.Contains(input.Filter) ||
                ep.Employee.FullNameAr.Contains(input.Filter));

        var totalCount = await query.CountAsync();

        var items = await query
            .OrderBy(input.Sorting)
            .PageBy(input)
            .ToListAsync();

        return new PagedResultDto<EmployeeProjectDto>(
            totalCount,
            items.Select(ToDto).ToList());
    }

    public async Task<GetEmployeeProjectForEditOutput> GetEmployeeProjectForEdit(EntityDto input)
    {
        var entity = await _employeeProjectRepository.GetAsync(input.Id);

        var details = await _employeeProjectDetailRepository.GetAll()
            .Include(d => d.Project)
            .Where(d => d.EmployeeProjectId == entity.Id)
            .OrderBy(d => d.StartDate)
            .ThenBy(d => d.Id)
            .ToListAsync();

        var dto = ToCreateOrEditDto(entity);
        foreach (var detail in details)
        {
            dto.Details.Add(new EmployeeProjectDetailLineDto
            {
                Id = detail.Id,
                ProjectId = detail.ProjectId,
                ProjectCode = detail.Project?.Code,
                ProjectNameEn = detail.Project?.NameEn,
                StartDate = detail.StartDate,
                EndDate = detail.EndDate,
                Percentage = detail.Percentage,
                CalendarDays = _dayCalculator.CalculateCalendarDays(detail.StartDate, detail.EndDate),
                WorkDays = await _dayCalculator.CalculateWorkDaysAsync(entity.EmployeeId, detail.StartDate, detail.EndDate)
            });
        }

        return new GetEmployeeProjectForEditOutput { EmployeeProject = dto };
    }

    public async Task<ListResultDto<CalculateWorkDaysOutput>> CalculateDetailDays(CalculateEmployeeProjectDaysInput input)
    {
        var results = new List<CalculateWorkDaysOutput>();

        foreach (var line in input.Lines ?? new List<EmployeeProjectDayRangeDto>())
        {
            if (!line.StartDate.HasValue || !line.EndDate.HasValue)
            {
                results.Add(new CalculateWorkDaysOutput());
                continue;
            }

            results.Add(new CalculateWorkDaysOutput
            {
                CalendarDays = _dayCalculator.CalculateCalendarDays(line.StartDate.Value, line.EndDate.Value),
                WorkDays = await _dayCalculator.CalculateWorkDaysAsync(input.EmployeeId, line.StartDate.Value, line.EndDate.Value)
            });
        }

        return new ListResultDto<CalculateWorkDaysOutput>(results);
    }

    public async Task CreateOrEdit(CreateOrEditEmployeeProjectDto input)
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

    [AbpAuthorize(AppPermissions.Pages_ProjectManagement_EmployeeProjects_Delete)]
    public async Task Delete(EntityDto input)
    {
        // Legacy ProjectDetail was [Aggregated]: deleting the header deletes its rows.
        await _employeeProjectDetailRepository.DeleteAsync(d => d.EmployeeProjectId == input.Id);
        await _employeeProjectRepository.DeleteAsync(input.Id);
    }

    [AbpAuthorize(AppPermissions.Pages_ProjectManagement_EmployeeProjects_Create)]
    protected virtual async Task CreateAsync(CreateOrEditEmployeeProjectDto input)
    {
        var entity = MapToEntity(input, new EmployeeProject());
        entity.TenantId = AbpSession.TenantId ?? 0;

        await ValidateHeaderAsync(entity);
        await ValidateDetailsAsync(entity, input.Details);

        var id = await _employeeProjectRepository.InsertAndGetIdAsync(entity);
        await SaveDetailsAsync(id, input.Details, new List<EmployeeProjectDetail>());
    }

    [AbpAuthorize(AppPermissions.Pages_ProjectManagement_EmployeeProjects_Edit)]
    protected virtual async Task UpdateAsync(CreateOrEditEmployeeProjectDto input)
    {
        var entity = await _employeeProjectRepository.GetAsync(input.Id.Value);
        entity = MapToEntity(input, entity);

        await ValidateHeaderAsync(entity);
        await ValidateDetailsAsync(entity, input.Details);

        await _employeeProjectRepository.UpdateAsync(entity);

        var existing = await _employeeProjectDetailRepository.GetAll()
            .Where(d => d.EmployeeProjectId == entity.Id)
            .ToListAsync();
        await SaveDetailsAsync(entity.Id, input.Details, existing);
    }

    /// <summary>Legacy <c>EmployeeProject.PerformValidation</c> header rules.</summary>
    private async Task ValidateHeaderAsync(EmployeeProject entity)
    {
        if (entity.StartDate.Day != 1)
        {
            throw new UserFriendlyException(L("StartDateMustBeFirstDayOfMonth"));
        }

        var expectedEndDate = new DateTime(
            entity.StartDate.Year,
            entity.StartDate.Month,
            DateTime.DaysInMonth(entity.StartDate.Year, entity.StartDate.Month));

        if (entity.EndDate.Date != expectedEndDate.Date)
        {
            throw new UserFriendlyException(L("EndDateMustBeLastDayOfMonth"));
        }

        var start = entity.StartDate.Date;
        var end = entity.EndDate.Date;
        var overlap = await _employeeProjectRepository.GetAll()
            .AnyAsync(ep => ep.Id != entity.Id &&
                            ep.EmployeeId == entity.EmployeeId &&
                            !(ep.StartDate.Date > end || ep.EndDate.Date < start));
        if (overlap)
        {
            throw new UserFriendlyException(L("OverlapConflictFound"));
        }
    }

    /// <summary>
    /// Legacy "ProjectDetail cannot be empty", <c>CheckTotalPercentage</c> and
    /// <c>EmployeeProjectDetail.PerformValidation</c> rules, checked over the whole submitted grid.
    /// </summary>
    private async Task ValidateDetailsAsync(EmployeeProject header, List<EmployeeProjectDetailLineDto> lines)
    {
        if (lines == null || lines.Count == 0)
        {
            throw new UserFriendlyException(L("EmployeeProjectMustHaveAtLeastOneDetail"));
        }

        var projectIds = lines.Select(l => l.ProjectId).Distinct().ToList();
        var projects = await _projectRepository.GetAll()
            .Where(p => projectIds.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id, p => p.NameEn);

        for (var i = 0; i < lines.Count; i++)
        {
            var line = lines[i];

            if (line.ProjectId <= 0 || !projects.ContainsKey(line.ProjectId))
            {
                throw new UserFriendlyException(L("ProjectRequired"));
            }

            if (line.EndDate.Date < line.StartDate.Date)
            {
                throw new UserFriendlyException(L("EndDateCannotBeBeforeStartDate"));
            }

            if (line.StartDate.Date < header.StartDate.Date || line.EndDate.Date > header.EndDate.Date)
            {
                throw new UserFriendlyException(L("EmployeeProjectDetailDateRangeOutsideParent"));
            }

            for (var j = 0; j < i; j++)
            {
                var other = lines[j];
                if (other.ProjectId == line.ProjectId &&
                    !(other.StartDate.Date > line.EndDate.Date || other.EndDate.Date < line.StartDate.Date))
                {
                    throw new UserFriendlyException(L("ProjectDetailAlreadyExists", projects[line.ProjectId]));
                }
            }

            if (header.CostingMethod == ProjectCostingMethod.Percentage &&
                (line.Percentage < 1 || line.Percentage > 100))
            {
                throw new UserFriendlyException(L("PercentageMustBeBetween1And100"));
            }
        }

        if (header.CostingMethod == ProjectCostingMethod.Percentage &&
            Math.Round(lines.Sum(l => l.Percentage), 3) > 100)
        {
            throw new UserFriendlyException(L("TotalCostPercentageCannotExceed100"));
        }
    }

    /// <summary>Inserts new rows, updates kept rows and deletes rows dropped from the grid.</summary>
    private async Task SaveDetailsAsync(
        int employeeProjectId,
        List<EmployeeProjectDetailLineDto> lines,
        List<EmployeeProjectDetail> existing)
    {
        var keptIds = lines.Where(l => l.Id.HasValue).Select(l => l.Id.Value).ToHashSet();

        foreach (var removed in existing.Where(e => !keptIds.Contains(e.Id)))
        {
            await _employeeProjectDetailRepository.DeleteAsync(removed);
        }

        foreach (var line in lines)
        {
            var detail = line.Id.HasValue ? existing.FirstOrDefault(e => e.Id == line.Id.Value) : null;
            if (detail == null)
            {
                detail = new EmployeeProjectDetail
                {
                    TenantId = AbpSession.TenantId ?? 0,
                    EmployeeProjectId = employeeProjectId
                };
                MapDetail(line, detail);
                await _employeeProjectDetailRepository.InsertAsync(detail);
            }
            else
            {
                MapDetail(line, detail);
                await _employeeProjectDetailRepository.UpdateAsync(detail);
            }
        }
    }

    private static void MapDetail(EmployeeProjectDetailLineDto line, EmployeeProjectDetail detail)
    {
        detail.ProjectId = line.ProjectId;
        detail.StartDate = line.StartDate.Date;
        detail.EndDate = line.EndDate.Date;
        detail.Percentage = line.Percentage;
    }

    private static EmployeeProject MapToEntity(CreateOrEditEmployeeProjectDto input, EmployeeProject entity)
    {
        entity.EmployeeId = input.EmployeeId;
        entity.StartDate = input.StartDate.Date;
        entity.EndDate = input.EndDate.Date;
        entity.CostingMethod = input.CostingMethod;

        return entity;
    }

    private static EmployeeProjectDto ToDto(EmployeeProject entity)
    {
        return new EmployeeProjectDto
        {
            Id = entity.Id,
            EmployeeId = entity.EmployeeId,
            EmployeeCode = entity.Employee?.Code,
            EmployeeFullNameEn = entity.Employee?.FullNameEn,
            EmployeeFullNameAr = entity.Employee?.FullNameAr,
            StartDate = entity.StartDate,
            EndDate = entity.EndDate,
            CostingMethod = entity.CostingMethod
        };
    }

    private static CreateOrEditEmployeeProjectDto ToCreateOrEditDto(EmployeeProject entity)
    {
        return new CreateOrEditEmployeeProjectDto
        {
            Id = entity.Id,
            EmployeeId = entity.EmployeeId,
            StartDate = entity.StartDate,
            EndDate = entity.EndDate,
            CostingMethod = entity.CostingMethod
        };
    }
}
