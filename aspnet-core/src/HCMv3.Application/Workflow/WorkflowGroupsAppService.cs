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
using HCMv3.Workflow.Dto;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HCMv3.Workflow;

/// <summary>
/// Application service for <see cref="WorkflowGroup"/> (ported from legacy XAF
/// <c>HCM10.Module.BusinessObjects.Workflow.WorkflowSetup.WorkflowGroup</c>). Legacy
/// <c>PerformValidation</c> parity (auto Code, Arabic name defaulting to the English one, duplicate
/// Code/Name checks, single-default enforcement) is ported here, and so is the legacy Copy Workflow Group
/// action (<c>ObjectCopyController.pwsaCopyWorkflowGroup_Execute</c>).
/// </summary>
[AbpAuthorize(AppPermissions.Pages_Workflow_WorkflowGroups)]
public class WorkflowGroupsAppService : HCMv3AppServiceBase, IWorkflowGroupsAppService
{
    private readonly IRepository<WorkflowGroup> _repository;
    private readonly IRepository<WorkflowGroupDetail> _detailRepository;
    private readonly IRepository<WorkflowGroupFieldAccess> _fieldAccessRepository;

    public WorkflowGroupsAppService(
        IRepository<WorkflowGroup> repository,
        IRepository<WorkflowGroupDetail> detailRepository,
        IRepository<WorkflowGroupFieldAccess> fieldAccessRepository)
    {
        _repository = repository;
        _detailRepository = detailRepository;
        _fieldAccessRepository = fieldAccessRepository;
    }

    [HttpPost]
    public async Task<PagedResultDto<WorkflowGroupDto>> GetAll(GetAllWorkflowGroupsInput input)
    {
        input.Normalize();

        var query = _repository.GetAll()
            .WhereIf(!input.Filter.IsNullOrWhiteSpace(), g =>
                g.Code.Contains(input.Filter) ||
                g.NameEn.Contains(input.Filter) ||
                g.NameAr.Contains(input.Filter));

        var totalCount = await query.CountAsync();

        var items = await query
            .OrderBy(input.Sorting)
            .PageBy(input)
            .ToListAsync();

        return new PagedResultDto<WorkflowGroupDto>(totalCount, items.Select(ToDto).ToList());
    }

    public async Task<GetWorkflowGroupForEditOutput> GetWorkflowGroupForEdit(EntityDto input)
    {
        var entity = await _repository.GetAsync(input.Id);
        return new GetWorkflowGroupForEditOutput { WorkflowGroup = ToCreateOrEditDto(entity) };
    }

    public async Task CreateOrEdit(CreateOrEditWorkflowGroupDto input)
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

    [AbpAuthorize(AppPermissions.Pages_Workflow_WorkflowGroups_Delete)]
    public async Task Delete(EntityDto input)
    {
        await _repository.DeleteAsync(input.Id);
    }

    /// <summary>
    /// Copies a group under new names: the header, every detail line, and each line's field access. The
    /// copy gets its own automatic code and is never the default group, as in legacy.
    /// </summary>
    [AbpAuthorize(AppPermissions.Pages_Workflow_WorkflowGroups_Create)]
    public async Task<EntityDto> Copy(CopyWorkflowGroupInput input)
    {
        var source = await _repository.GetAsync(input.WorkflowGroupId);

        var nameEn = input.NameEn?.Trim();
        if (nameEn.IsNullOrWhiteSpace())
        {
            throw new UserFriendlyException(L("NameEnCannotBeBlank"));
        }

        if (await _repository.GetAll().AnyAsync(g => g.NameEn == nameEn))
        {
            throw new UserFriendlyException(L("DuplicateRecordFoundForWorkflowGroup", nameEn));
        }

        var copy = new WorkflowGroup
        {
            TenantId = AbpSession.TenantId ?? 0,
            NameEn = nameEn,
            NameAr = input.NameAr.IsNullOrWhiteSpace() ? nameEn : input.NameAr.Trim(),
            IsDefault = false
        };

        await AssignCodeIfEmptyAsync(copy);
        await ValidateUniquenessAsync(copy);

        var copyId = await _repository.InsertAndGetIdAsync(copy);

        var details = await _detailRepository.GetAll()
            .Where(d => d.WorkflowGroupId == source.Id)
            .OrderBy(d => d.Id)
            .ToListAsync();

        foreach (var detail in details)
        {
            var detailCopyId = await _detailRepository.InsertAndGetIdAsync(new WorkflowGroupDetail
            {
                TenantId = copy.TenantId,
                WorkflowGroupId = copyId,
                RequestTypeName = detail.RequestTypeName,
                RequestSubTypeId = detail.RequestSubTypeId,
                CustomSubTypeId = detail.CustomSubTypeId,
                RequestAction = detail.RequestAction,
                RequestMasterId = detail.RequestMasterId
            });

            var fieldAccesses = await _fieldAccessRepository.GetAll()
                .Where(f => f.WorkflowGroupDetailId == detail.Id)
                .OrderBy(f => f.Id)
                .ToListAsync();

            foreach (var fieldAccess in fieldAccesses)
            {
                await _fieldAccessRepository.InsertAsync(new WorkflowGroupFieldAccess
                {
                    TenantId = copy.TenantId,
                    WorkflowGroupDetailId = detailCopyId,
                    Step = fieldAccess.Step,
                    Field = fieldAccess.Field,
                    IsVisible = fieldAccess.IsVisible,
                    IsEditable = fieldAccess.IsEditable,
                    IsRequired = fieldAccess.IsRequired
                });
            }
        }

        return new EntityDto(copyId);
    }

    [AbpAuthorize(AppPermissions.Pages_Workflow_WorkflowGroups_Create)]
    protected virtual async Task CreateAsync(CreateOrEditWorkflowGroupDto input)
    {
        var entity = MapToEntity(input, new WorkflowGroup());
        entity.TenantId = AbpSession.TenantId ?? 0;

        await AssignCodeIfEmptyAsync(entity);
        await ValidateUniquenessAsync(entity);

        await _repository.InsertAsync(entity);
    }

    [AbpAuthorize(AppPermissions.Pages_Workflow_WorkflowGroups_Edit)]
    protected virtual async Task UpdateAsync(CreateOrEditWorkflowGroupDto input)
    {
        var entity = await _repository.GetAsync(input.Id.Value);
        entity = MapToEntity(input, entity);

        await AssignCodeIfEmptyAsync(entity);
        await ValidateUniquenessAsync(entity);

        await _repository.UpdateAsync(entity);
    }

    private async Task AssignCodeIfEmptyAsync(WorkflowGroup entity)
    {
        if (!entity.Code.IsNullOrWhiteSpace())
        {
            return;
        }

        var numericCodes = await _repository.GetAll()
            .Where(g => g.Code != null && g.Code != "")
            .Select(g => g.Code)
            .ToListAsync();

        var maxCode = numericCodes
            .Select(c => int.TryParse(c, out var n) ? n : 0)
            .DefaultIfEmpty(0)
            .Max();

        entity.Code = (maxCode + 1).ToString();
    }

    private async Task ValidateUniquenessAsync(WorkflowGroup entity)
    {
        var duplicateCode = await _repository.GetAll()
            .AnyAsync(g => g.Id != entity.Id && g.Code == entity.Code);
        if (duplicateCode)
        {
            throw new UserFriendlyException(L("DuplicateCodeFound"));
        }

        var duplicateName = await _repository.GetAll()
            .AnyAsync(g => g.Id != entity.Id && (g.NameEn == entity.NameEn || g.NameAr == entity.NameAr));
        if (duplicateName)
        {
            throw new UserFriendlyException(L("NameAlreadyInUse"));
        }

        if (entity.IsDefault)
        {
            // Legacy names the group that already holds the default, so it can be found and unticked.
            var currentDefault = await _repository.GetAll()
                .Where(g => g.Id != entity.Id && g.IsDefault)
                .Select(g => g.NameEn)
                .FirstOrDefaultAsync();
            if (currentDefault != null)
            {
                throw new UserFriendlyException(L("WorkflowGroupAlreadySetAsDefault", currentDefault));
            }
        }
    }

    private static WorkflowGroup MapToEntity(CreateOrEditWorkflowGroupDto input, WorkflowGroup entity)
    {
        entity.Code = input.Code;
        entity.NameEn = input.NameEn;
        // Legacy: an empty Arabic name takes the English one.
        entity.NameAr = input.NameAr.IsNullOrWhiteSpace() ? input.NameEn : input.NameAr;
        entity.IsDefault = input.IsDefault;
        return entity;
    }

    private static WorkflowGroupDto ToDto(WorkflowGroup entity)
    {
        return new WorkflowGroupDto
        {
            Id = entity.Id,
            Code = entity.Code,
            NameEn = entity.NameEn,
            NameAr = entity.NameAr,
            IsDefault = entity.IsDefault
        };
    }

    private static CreateOrEditWorkflowGroupDto ToCreateOrEditDto(WorkflowGroup entity)
    {
        return new CreateOrEditWorkflowGroupDto
        {
            Id = entity.Id,
            Code = entity.Code,
            NameEn = entity.NameEn,
            NameAr = entity.NameAr,
            IsDefault = entity.IsDefault
        };
    }
}
