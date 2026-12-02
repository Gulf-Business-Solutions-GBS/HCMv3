using System.Collections.Generic;
using System.Linq;
using System.Linq.Dynamic.Core;
using System.Threading.Tasks;
using Abp.Application.Services.Dto;
using Abp.Authorization;
using Abp.Domain.Repositories;
using Abp.Linq.Extensions;
using Abp.UI;
using HCMv3.Authorization;
using HCMv3.GeneralMasterInfo;
using HCMv3.GeneralMasterInfo.Dto;
using HCMv3.PayrollManagement.Dto;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HCMv3.PayrollManagement;

/// <summary>
/// Application service for the escalation step of an <see cref="AbsenceViolationRule"/> (ported from legacy
/// XAF AbsenceViolationRuleDetail business object), listed separately and linked back via
/// <see cref="AbsenceViolationRuleDetail.AbsenceViolationRuleId"/>. See
/// <see cref="PayrollManagement.AbsenceViolationRuleDetail"/> class remarks for how the polymorphic
/// <c>ActionType</c> resolution is simplified.
/// </summary>
[AbpAuthorize(AppPermissions.Pages_PayrollManagement_AbsenceViolationRuleDetails)]
public class AbsenceViolationRuleDetailsAppService : HCMv3AppServiceBase, IAbsenceViolationRuleDetailsAppService
{
    private readonly IRepository<AbsenceViolationRuleDetail> _absenceViolationRuleDetailRepository;
    private readonly IRepository<AbsenceType> _absenceTypeRepository;
    private readonly IRepository<DisciplinaryType> _disciplinaryTypeRepository;

    public AbsenceViolationRuleDetailsAppService(
        IRepository<AbsenceViolationRuleDetail> absenceViolationRuleDetailRepository,
        IRepository<AbsenceType> absenceTypeRepository,
        IRepository<DisciplinaryType> disciplinaryTypeRepository)
    {
        _absenceViolationRuleDetailRepository = absenceViolationRuleDetailRepository;
        _absenceTypeRepository = absenceTypeRepository;
        _disciplinaryTypeRepository = disciplinaryTypeRepository;
    }

    [HttpPost]
    public async Task<PagedResultDto<AbsenceViolationRuleDetailDto>> GetAll(GetAllAbsenceViolationRuleDetailsInput input)
    {
        input.Normalize();

        var query = _absenceViolationRuleDetailRepository.GetAll()
            .Include(d => d.AbsenceViolationRule)
            .Include(d => d.NotificationConfig)
            .WhereIf(input.AbsenceViolationRuleId.HasValue, d => d.AbsenceViolationRuleId == input.AbsenceViolationRuleId);

        var totalCount = await query.CountAsync();

        var items = await query
            .OrderBy(input.Sorting)
            .PageBy(input)
            .ToListAsync();

        var dtos = items.Select(ToDto).ToList();
        await FillActionTypeNamesAsync(dtos);

        return new PagedResultDto<AbsenceViolationRuleDetailDto>(totalCount, dtos);
    }

    /// <remarks>
    /// POST with an input DTO: as a GET query parameter the enum is inlined in Swagger and NSwag would invent a
    /// generic <c>Action</c> type for it instead of reusing <see cref="AbsenceViolationAction"/>.
    /// </remarks>
    [HttpPost]
    public async Task<List<SimpleLookupDto>> GetActionTypeOptions(GetActionTypeOptionsInput input)
    {
        switch (input.Action)
        {
            case AbsenceViolationAction.Leave:
                return await _absenceTypeRepository.GetAll()
                    .OrderBy(t => t.NameEn)
                    .Select(t => new SimpleLookupDto { Id = t.Id, Code = t.Code, NameEn = t.NameEn, NameAr = t.NameAr })
                    .ToListAsync();
            case AbsenceViolationAction.Violation:
                return await _disciplinaryTypeRepository.GetAll()
                    .OrderBy(t => t.NameEn)
                    .Select(t => new SimpleLookupDto { Id = t.Id, Code = t.Code, NameEn = t.NameEn, NameAr = t.NameAr })
                    .ToListAsync();
            default:
                return new List<SimpleLookupDto>();
        }
    }

    /// <summary>
    /// <see cref="AbsenceViolationRuleDetail.ActionTypeId"/> has no foreign key (it points at an absence type or a
    /// disciplinary type depending on the action), so its name is looked up here, one query per table.
    /// </summary>
    private async Task FillActionTypeNamesAsync(List<AbsenceViolationRuleDetailDto> dtos)
    {
        var leaveIds = dtos
            .Where(d => d.Action == AbsenceViolationAction.Leave && d.ActionTypeId.HasValue)
            .Select(d => d.ActionTypeId.Value).Distinct().ToList();
        var violationIds = dtos
            .Where(d => d.Action == AbsenceViolationAction.Violation && d.ActionTypeId.HasValue)
            .Select(d => d.ActionTypeId.Value).Distinct().ToList();

        var leaveNames = leaveIds.Count == 0
            ? new Dictionary<int, string>()
            : await _absenceTypeRepository.GetAll()
                .Where(t => leaveIds.Contains(t.Id))
                .ToDictionaryAsync(t => t.Id, t => t.NameEn);
        var violationNames = violationIds.Count == 0
            ? new Dictionary<int, string>()
            : await _disciplinaryTypeRepository.GetAll()
                .Where(t => violationIds.Contains(t.Id))
                .ToDictionaryAsync(t => t.Id, t => t.NameEn);

        foreach (var dto in dtos.Where(d => d.ActionTypeId.HasValue))
        {
            var names = dto.Action switch
            {
                AbsenceViolationAction.Leave => leaveNames,
                AbsenceViolationAction.Violation => violationNames,
                _ => null
            };
            if (names != null && names.TryGetValue(dto.ActionTypeId.Value, out var name))
            {
                dto.ActionTypeName = name;
            }
        }
    }

    public async Task<GetAbsenceViolationRuleDetailForEditOutput> GetAbsenceViolationRuleDetailForEdit(EntityDto input)
    {
        var entity = await _absenceViolationRuleDetailRepository.GetAsync(input.Id);

        return new GetAbsenceViolationRuleDetailForEditOutput
        {
            AbsenceViolationRuleDetail = ToCreateOrEditDto(entity)
        };
    }

    public async Task CreateOrEdit(CreateOrEditAbsenceViolationRuleDetailDto input)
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

    [AbpAuthorize(AppPermissions.Pages_PayrollManagement_AbsenceViolationRuleDetails_Delete)]
    public async Task Delete(EntityDto input)
    {
        await _absenceViolationRuleDetailRepository.DeleteAsync(input.Id);
    }

    [AbpAuthorize(AppPermissions.Pages_PayrollManagement_AbsenceViolationRuleDetails_Create)]
    protected virtual async Task CreateAsync(CreateOrEditAbsenceViolationRuleDetailDto input)
    {
        var entity = MapToEntity(input, new AbsenceViolationRuleDetail());
        entity.TenantId = AbpSession.TenantId ?? 0;

        await ValidateAsync(entity);

        await _absenceViolationRuleDetailRepository.InsertAsync(entity);
    }

    [AbpAuthorize(AppPermissions.Pages_PayrollManagement_AbsenceViolationRuleDetails_Edit)]
    protected virtual async Task UpdateAsync(CreateOrEditAbsenceViolationRuleDetailDto input)
    {
        var entity = await _absenceViolationRuleDetailRepository.GetAsync(input.Id.Value);
        entity = MapToEntity(input, entity);

        await ValidateAsync(entity);

        await _absenceViolationRuleDetailRepository.UpdateAsync(entity);
    }

    private static AbsenceViolationRuleDetail MapToEntity(CreateOrEditAbsenceViolationRuleDetailDto input, AbsenceViolationRuleDetail entity)
    {
        entity.AbsenceViolationRuleId = input.AbsenceViolationRuleId;
        entity.Step = input.Step;
        entity.DayInterval = input.DayInterval;
        entity.Action = input.Action;
        entity.ActionTypeId = input.ActionTypeId;
        entity.HoldTillPunchFound = input.HoldTillPunchFound;
        entity.NotificationConfigId = input.NotificationConfigId;

        return entity;
    }

    /// <summary>
    /// Legacy <c>PerformValidation</c> parity: Step &gt; 0 and no other (non-deleted) detail row for the
    /// same parent rule uses the same Step.
    /// </summary>
    private async Task ValidateAsync(AbsenceViolationRuleDetail entity)
    {
        if (entity.Step <= 0)
        {
            throw new UserFriendlyException(L("StepMustBeGreaterThanZero"));
        }

        var duplicateStep = await _absenceViolationRuleDetailRepository.GetAll()
            .AnyAsync(d => d.Id != entity.Id &&
                           d.AbsenceViolationRuleId == entity.AbsenceViolationRuleId &&
                           d.Step == entity.Step);
        if (duplicateStep)
        {
            throw new UserFriendlyException(L("StepAlreadyExists", entity.Step));
        }
    }

    private static AbsenceViolationRuleDetailDto ToDto(AbsenceViolationRuleDetail entity)
    {
        return new AbsenceViolationRuleDetailDto
        {
            Id = entity.Id,
            AbsenceViolationRuleId = entity.AbsenceViolationRuleId,
            AbsenceViolationRuleName = entity.AbsenceViolationRule?.NameEn,
            Step = entity.Step,
            DayInterval = entity.DayInterval,
            Action = entity.Action,
            ActionTypeId = entity.ActionTypeId,
            HoldTillPunchFound = entity.HoldTillPunchFound,
            NotificationConfigId = entity.NotificationConfigId,
            NotificationConfigName = entity.NotificationConfig?.Name
        };
    }

    private static CreateOrEditAbsenceViolationRuleDetailDto ToCreateOrEditDto(AbsenceViolationRuleDetail entity)
    {
        return new CreateOrEditAbsenceViolationRuleDetailDto
        {
            Id = entity.Id,
            AbsenceViolationRuleId = entity.AbsenceViolationRuleId,
            Step = entity.Step,
            DayInterval = entity.DayInterval,
            Action = entity.Action,
            ActionTypeId = entity.ActionTypeId,
            HoldTillPunchFound = entity.HoldTillPunchFound,
            NotificationConfigId = entity.NotificationConfigId
        };
    }
}
