using System.Collections.Generic;
using System.Linq;
using System.Linq.Dynamic.Core;
using System.Threading.Tasks;
using Abp.Application.Services.Dto;
using Abp.Authorization;
using Abp.Dependency;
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
/// Application service for <see cref="WorkflowGroupDetail"/> (ported from legacy XAF
/// <c>HCM10.Module.BusinessObjects.Workflow.WorkflowSetup.WorkflowGroupDetail</c>).
///
/// <para>
/// Legacy built its Request Type, Request SubType and Custom SubType dropdowns from XPO type metadata. Here
/// the request types are the rows of the transaction type catalog (<see cref="WorkflowTransactionType"/>),
/// whose <c>SubTypeSource</c> says which table the sub types come from; <see cref="WorkflowGroupDetailRules"/>
/// holds the per-type rules (caption, filters, custom sub type). The duplicate
/// RequestType/RequestSubType/CustomSubType-per-RequestMaster check is ported here.
/// </para>
/// </summary>
[AbpAuthorize(AppPermissions.Pages_Workflow_WorkflowGroupDetails)]
public class WorkflowGroupDetailsAppService : HCMv3AppServiceBase, IWorkflowGroupDetailsAppService
{
    private readonly IRepository<WorkflowGroupDetail> _repository;
    private readonly IRepository<RequestMaster> _requestMasterRepository;
    private readonly IRepository<WorkflowTransactionType> _transactionTypeRepository;
    private readonly IIocResolver _iocResolver;

    public WorkflowGroupDetailsAppService(
        IRepository<WorkflowGroupDetail> repository,
        IRepository<RequestMaster> requestMasterRepository,
        IRepository<WorkflowTransactionType> transactionTypeRepository,
        IIocResolver iocResolver)
    {
        _repository = repository;
        _requestMasterRepository = requestMasterRepository;
        _transactionTypeRepository = transactionTypeRepository;
        _iocResolver = iocResolver;
    }

    [HttpPost]
    public async Task<PagedResultDto<WorkflowGroupDetailDto>> GetAll(GetAllWorkflowGroupDetailsInput input)
    {
        var query = _repository.GetAll()
            .Include(d => d.RequestMaster)
            .WhereIf(input.WorkflowGroupId.HasValue, d => d.WorkflowGroupId == input.WorkflowGroupId.Value);

        var totalCount = await query.CountAsync();

        var items = await query
            .OrderBy(input.Sorting.IsNullOrWhiteSpace() ? "RequestTypeName" : input.Sorting)
            .PageBy(input)
            .ToListAsync();

        var dtos = items.Select(ToDto).ToList();
        await FillNamesAsync(dtos);

        return new PagedResultDto<WorkflowGroupDetailDto>(totalCount, dtos);
    }

    public async Task<GetWorkflowGroupDetailForEditOutput> GetWorkflowGroupDetailForEdit(EntityDto input)
    {
        var entity = await _repository.GetAsync(input.Id);
        return new GetWorkflowGroupDetailForEditOutput { WorkflowGroupDetail = ToCreateOrEditDto(entity) };
    }

    /// <summary>
    /// The request types a line can be written for: the active rows of the transaction type catalog, each
    /// with its sub type caption and whether it has a custom sub type.
    /// </summary>
    public async Task<List<WorkflowGroupRequestTypeDto>> GetRequestTypes()
    {
        var types = await _transactionTypeRepository.GetAll()
            .Where(t => t.IsActive)
            .OrderBy(t => t.NameEn)
            .Select(t => new { t.Code, t.NameEn, t.NameAr, t.SubTypeSource })
            .ToListAsync();

        return types
            .Select(t => new WorkflowGroupRequestTypeDto
            {
                Code = t.Code,
                NameEn = t.NameEn,
                NameAr = t.NameAr,
                SubTypeSource = t.SubTypeSource,
                SubTypeCaptionKey = WorkflowGroupDetailRules.SubTypeCaptionKey(t.SubTypeSource),
                CustomSubTypeSource = WorkflowGroupDetailRules.CustomSubTypeSource(t.Code)
            })
            .ToList();
    }

    /// <summary>
    /// The sub types offered for a request type, with legacy's restrictions: active leave types only,
    /// updatable document types for document requests and letter types for letter requests.
    /// </summary>
    public async Task<List<WorkflowSubTypeOptionDto>> GetRequestSubTypeOptions(string requestTypeName)
    {
        var source = await SubTypeSourceOfAsync(requestTypeName);

        return await WorkflowSubTypeOptionsReader.ReadAsync(
            _iocResolver, source, WorkflowGroupDetailRules.SubTypeFilter(source, requestTypeName));
    }

    /// <summary>The custom sub types offered for a request type: active leave types, or nothing.</summary>
    public async Task<List<WorkflowSubTypeOptionDto>> GetCustomSubTypeOptions(string requestTypeName)
    {
        var source = WorkflowGroupDetailRules.CustomSubTypeSource(requestTypeName);

        return await WorkflowSubTypeOptionsReader.ReadAsync(
            _iocResolver, source, WorkflowGroupDetailRules.SubTypeFilter(source, requestTypeName));
    }

    public async Task CreateOrEdit(CreateOrEditWorkflowGroupDetailDto input)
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

    [AbpAuthorize(AppPermissions.Pages_Workflow_WorkflowGroupDetails_Delete)]
    public async Task Delete(EntityDto input)
    {
        await _repository.DeleteAsync(input.Id);
    }

    [AbpAuthorize(AppPermissions.Pages_Workflow_WorkflowGroupDetails_Create)]
    protected virtual async Task CreateAsync(CreateOrEditWorkflowGroupDetailDto input)
    {
        var entity = MapToEntity(input, new WorkflowGroupDetail());
        entity.TenantId = AbpSession.TenantId ?? 0;

        await ValidateAsync(entity);

        await _repository.InsertAsync(entity);
    }

    [AbpAuthorize(AppPermissions.Pages_Workflow_WorkflowGroupDetails_Edit)]
    protected virtual async Task UpdateAsync(CreateOrEditWorkflowGroupDetailDto input)
    {
        var entity = await _repository.GetAsync(input.Id.Value);
        entity = MapToEntity(input, entity);

        await ValidateAsync(entity);

        await _repository.UpdateAsync(entity);
    }

    private async Task ValidateAsync(WorkflowGroupDetail entity)
    {
        var requestMaster = await _requestMasterRepository.GetAsync(entity.RequestMasterId);

        // Legacy hid Custom SubType for every type that has none and saved it empty; a value left over from
        // a previous request type must not survive either.
        if (WorkflowGroupDetailRules.CustomSubTypeSource(entity.RequestTypeName) == null)
        {
            entity.CustomSubTypeId = null;
        }

        var duplicate = await _repository.GetAll()
            .AnyAsync(d => d.Id != entity.Id &&
                           d.WorkflowGroupId == entity.WorkflowGroupId &&
                           d.RequestTypeName == entity.RequestTypeName &&
                           d.RequestSubTypeId == entity.RequestSubTypeId &&
                           d.CustomSubTypeId == entity.CustomSubTypeId &&
                           d.RequestAction == entity.RequestAction &&
                           d.RequestMasterId == entity.RequestMasterId);

        if (duplicate)
        {
            // Name the request type as the dropdown does ("Leave Request"), not by its stored code.
            var requestTypeDisplayName = await _transactionTypeRepository.GetAll()
                .Where(t => t.Code == entity.RequestTypeName)
                .Select(t => t.NameEn)
                .FirstOrDefaultAsync();

            throw new UserFriendlyException(
                L("WorkflowGroupDetailDuplicate", requestTypeDisplayName ?? entity.RequestTypeName, requestMaster.NameEn));
        }
    }

    private async Task<string> SubTypeSourceOfAsync(string requestTypeName)
    {
        if (requestTypeName.IsNullOrWhiteSpace())
        {
            return null;
        }

        return await _transactionTypeRepository.GetAll()
            .Where(t => t.Code == requestTypeName)
            .Select(t => t.SubTypeSource)
            .FirstOrDefaultAsync();
    }

    /// <summary>
    /// Puts names beside the stored codes and ids, so the grid reads "Leave Request / Sick Leave" as it did
    /// in legacy. Names are looked up unfiltered: a line for a leave type that was since deactivated still
    /// shows its name.
    /// </summary>
    private async Task FillNamesAsync(List<WorkflowGroupDetailDto> dtos)
    {
        var codes = dtos.Select(d => d.RequestTypeName).Distinct().ToList();

        var types = await _transactionTypeRepository.GetAll()
            .Where(t => codes.Contains(t.Code))
            .Select(t => new { t.Code, t.NameEn, t.NameAr, t.SubTypeSource })
            .ToListAsync();

        var optionsBySource = new Dictionary<string, Dictionary<int, string>>();

        foreach (var dto in dtos)
        {
            var type = types.FirstOrDefault(t => t.Code == dto.RequestTypeName);

            dto.RequestTypeNameEn = type?.NameEn ?? dto.RequestTypeName;
            dto.RequestTypeNameAr = type?.NameAr ?? dto.RequestTypeName;

            if (dto.RequestSubTypeId.HasValue)
            {
                dto.RequestSubTypeName = await NameOfAsync(optionsBySource, type?.SubTypeSource, dto.RequestSubTypeId.Value);
            }

            if (dto.CustomSubTypeId.HasValue)
            {
                dto.CustomSubTypeName = await NameOfAsync(
                    optionsBySource,
                    WorkflowGroupDetailRules.CustomSubTypeSource(dto.RequestTypeName),
                    dto.CustomSubTypeId.Value);
            }
        }
    }

    /// <summary>The option's name, or the id as text when the source or the row is unknown.</summary>
    private async Task<string> NameOfAsync(
        Dictionary<string, Dictionary<int, string>> optionsBySource, string source, int id)
    {
        if (source.IsNullOrWhiteSpace())
        {
            return id.ToString();
        }

        if (!optionsBySource.TryGetValue(source, out var names))
        {
            names = (await WorkflowSubTypeOptionsReader.ReadAsync(_iocResolver, source))
                .ToDictionary(o => o.Id, o => o.NameEn);
            optionsBySource[source] = names;
        }

        return names.TryGetValue(id, out var name) ? name : id.ToString();
    }

    private static WorkflowGroupDetail MapToEntity(CreateOrEditWorkflowGroupDetailDto input, WorkflowGroupDetail entity)
    {
        entity.WorkflowGroupId = input.WorkflowGroupId;
        entity.RequestMasterId = input.RequestMasterId;
        entity.RequestTypeName = input.RequestTypeName;
        entity.RequestSubTypeId = input.RequestSubTypeId;
        entity.CustomSubTypeId = input.CustomSubTypeId;
        entity.RequestAction = input.RequestAction;
        return entity;
    }

    private static WorkflowGroupDetailDto ToDto(WorkflowGroupDetail entity)
    {
        return new WorkflowGroupDetailDto
        {
            Id = entity.Id,
            WorkflowGroupId = entity.WorkflowGroupId,
            RequestMasterId = entity.RequestMasterId,
            RequestMasterNameEn = entity.RequestMaster?.NameEn,
            RequestTypeName = entity.RequestTypeName,
            RequestSubTypeId = entity.RequestSubTypeId,
            CustomSubTypeId = entity.CustomSubTypeId,
            RequestAction = entity.RequestAction
        };
    }

    private static CreateOrEditWorkflowGroupDetailDto ToCreateOrEditDto(WorkflowGroupDetail entity)
    {
        return new CreateOrEditWorkflowGroupDetailDto
        {
            Id = entity.Id,
            WorkflowGroupId = entity.WorkflowGroupId,
            RequestMasterId = entity.RequestMasterId,
            RequestTypeName = entity.RequestTypeName,
            RequestSubTypeId = entity.RequestSubTypeId,
            CustomSubTypeId = entity.CustomSubTypeId,
            RequestAction = entity.RequestAction
        };
    }
}
