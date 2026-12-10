using System;
using System.Linq;
using System.Linq.Dynamic.Core;
using System.Threading.Tasks;
using Abp.Application.Services.Dto;
using Abp.Authorization;
using Abp.Domain.Repositories;
using Abp.Extensions;
using Abp.Linq.Extensions;
using Abp.Timing;
using Abp.UI;
using Abp.Domain.Entities;
using HCMv3.Authorization;
using HCMv3.GeneralMasterInfo.Dto;
using HCMv3.PersonnelAdministration;
using HCMv3.Workflow.Dto;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HCMv3.Workflow;

/// <summary>
/// Application service for <see cref="EmployeeWorkflowRole"/> (ported from legacy XAF
/// <c>HCM10.Module.BusinessObjects.PersonnelAdministration.EmployeeWorkflowRole</c>). Legacy
/// <c>PerformValidation</c> parity: Employee/WorkflowRole/StartDate/EndDate required, EndDate &gt;= StartDate.
/// (The legacy overlap-conflict check was already dead/commented-out code and is not ported.)
/// </summary>
[AbpAuthorize(AppPermissions.Pages_Workflow_EmployeeWorkflowRoles)]
public class EmployeeWorkflowRolesAppService : HCMv3AppServiceBase, IEmployeeWorkflowRolesAppService
{
    private readonly IRepository<EmployeeWorkflowRole> _repository;
    private readonly IRepository<Employee> _employeeRepository;

    public EmployeeWorkflowRolesAppService(
        IRepository<EmployeeWorkflowRole> repository,
        IRepository<Employee> employeeRepository)
    {
        _repository = repository;
        _employeeRepository = employeeRepository;
    }

    [HttpPost]
    public async Task<PagedResultDto<EmployeeWorkflowRoleDto>> GetAll(GetAllEmployeeWorkflowRolesInput input)
    {
        input.Normalize();

        // Taken once and reused for both the filter and the per-row flag, so a request crossing midnight
        // cannot answer "is this live?" one way in the WHERE clause and the other way in the column.
        var today = Clock.Now.Date;

        var query = _repository.GetAll()
            .Include(r => r.Employee)
            .Include(r => r.WorkflowRole)
            .WhereIf(input.EmployeeId.HasValue, r => r.EmployeeId == input.EmployeeId)
            .WhereIf(input.WorkflowRoleId.HasValue, r => r.WorkflowRoleId == input.WorkflowRoleId)
            .WhereIf(input.OnlyActiveToday == true, r => r.StartDate <= today && r.EndDate >= today)
            .WhereIf(!input.Filter.IsNullOrWhiteSpace(), r =>
                r.Employee.Code.Contains(input.Filter) ||
                r.Employee.FullNameEn.Contains(input.Filter) ||
                r.WorkflowRole.NameEn.Contains(input.Filter));

        var totalCount = await query.CountAsync();

        var items = await query
            .OrderBy(input.Sorting)
            .PageBy(input)
            .ToListAsync();

        return new PagedResultDto<EmployeeWorkflowRoleDto>(totalCount, items.Select(r => ToDto(r, today)).ToList());
    }

    public async Task<GetEmployeeWorkflowRoleForEditOutput> GetEmployeeWorkflowRoleForEdit(EntityDto input)
    {
        var entity = await _repository.GetAll()
            .Include(r => r.Employee)
            .FirstOrDefaultAsync(r => r.Id == input.Id)
            ?? throw new EntityNotFoundException(typeof(EmployeeWorkflowRole), input.Id);

        return new GetEmployeeWorkflowRoleForEditOutput
        {
            EmployeeWorkflowRole = ToCreateOrEditDto(entity),
            EmployeeCode = entity.Employee?.Code,
            EmployeeFullNameEn = entity.Employee?.FullNameEn
        };
    }

    public async Task CreateOrEdit(CreateOrEditEmployeeWorkflowRoleDto input)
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

    [AbpAuthorize(AppPermissions.Pages_Workflow_EmployeeWorkflowRoles_Delete)]
    public async Task Delete(EntityDto input)
    {
        await _repository.DeleteAsync(input.Id);
    }

    [AbpAuthorize(AppPermissions.Pages_Workflow_EmployeeWorkflowRoles_Create)]
    protected virtual async Task CreateAsync(CreateOrEditEmployeeWorkflowRoleDto input)
    {
        var entity = MapToEntity(input, new EmployeeWorkflowRole());
        entity.TenantId = AbpSession.TenantId ?? 0;

        ValidateDates(entity);

        await _repository.InsertAsync(entity);
    }

    [AbpAuthorize(AppPermissions.Pages_Workflow_EmployeeWorkflowRoles_Edit)]
    protected virtual async Task UpdateAsync(CreateOrEditEmployeeWorkflowRoleDto input)
    {
        var entity = await _repository.GetAsync(input.Id.Value);
        entity = MapToEntity(input, entity);

        ValidateDates(entity);

        await _repository.UpdateAsync(entity);
    }

    /// <summary>
    /// Employees for the dropdown of the Personnel Administration "Workflow Role" list, where the employee is
    /// chosen in the dialog rather than given by the employee record.
    /// </summary>
    [HttpPost]
    public async Task<ListResultDto<SimpleLookupDto>> GetEmployeesForLookup(GetEmployeeWorkflowRoleEmployeesInput input)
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

    // Legacy EmployeeWorkflowRole.PerformValidation, check for check and in the same order.
    private void ValidateDates(EmployeeWorkflowRole entity)
    {
        if (entity.EmployeeId <= 0)
        {
            throw new UserFriendlyException(L("EmployeeCannotBeBlank"));
        }

        if (entity.WorkflowRoleId <= 0)
        {
            throw new UserFriendlyException(L("WorkflowRoleCannotBeBlank"));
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
    }

    private static EmployeeWorkflowRole MapToEntity(CreateOrEditEmployeeWorkflowRoleDto input, EmployeeWorkflowRole entity)
    {
        entity.EmployeeId = input.EmployeeId;
        entity.WorkflowRoleId = input.WorkflowRoleId;
        entity.StartDate = input.StartDate;
        entity.EndDate = input.EndDate;
        return entity;
    }

    private static EmployeeWorkflowRoleDto ToDto(EmployeeWorkflowRole entity, DateTime today)
    {
        return new EmployeeWorkflowRoleDto
        {
            Id = entity.Id,
            EmployeeId = entity.EmployeeId,
            EmployeeCode = entity.Employee?.Code,
            EmployeeFullNameEn = entity.Employee?.FullNameEn,
            WorkflowRoleId = entity.WorkflowRoleId,
            WorkflowRoleNameEn = entity.WorkflowRole?.NameEn,
            WorkflowRoleNameAr = entity.WorkflowRole?.NameAr,
            StartDate = entity.StartDate,
            EndDate = entity.EndDate,

            // Inclusive at both ends, matching the range approver resolution reads: an assignment ending
            // today is still today's assignment.
            IsActiveToday = entity.StartDate.Date <= today && entity.EndDate.Date >= today
        };
    }

    private static CreateOrEditEmployeeWorkflowRoleDto ToCreateOrEditDto(EmployeeWorkflowRole entity)
    {
        return new CreateOrEditEmployeeWorkflowRoleDto
        {
            Id = entity.Id,
            EmployeeId = entity.EmployeeId,
            WorkflowRoleId = entity.WorkflowRoleId,
            StartDate = entity.StartDate,
            EndDate = entity.EndDate
        };
    }
}
