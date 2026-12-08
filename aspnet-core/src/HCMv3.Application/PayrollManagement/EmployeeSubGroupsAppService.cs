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
using HCMv3.PayrollManagement.Dto;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HCMv3.PayrollManagement;

/// <summary>
/// Application service for the EmployeeSubGroup master, child of <see cref="EmployeeGroup"/> (ported from
/// legacy XAF EmployeeSubGroup business object). See <see cref="EmployeeSubGroup"/> class remarks for the
/// flat parent+child simplification of the 13 aggregated child collections. Delete removes the grade's setting
/// tabs with it (legacy aggregation) and is refused while the grade is still in use; "Copy Grade" is
/// <see cref="CopyGrade"/>.
/// </summary>
[AbpAuthorize(AppPermissions.Pages_PayrollManagement_EmployeeSubGroups)]
public class EmployeeSubGroupsAppService : HCMv3AppServiceBase, IEmployeeSubGroupsAppService
{
    private readonly IRepository<EmployeeSubGroup> _employeeSubGroupRepository;
    private readonly IRepository<TicketClass> _ticketClassRepository;
    private readonly EmployeeSubGroupManager _employeeSubGroupManager;

    public EmployeeSubGroupsAppService(
        IRepository<EmployeeSubGroup> employeeSubGroupRepository,
        IRepository<TicketClass> ticketClassRepository,
        EmployeeSubGroupManager employeeSubGroupManager)
    {
        _employeeSubGroupRepository = employeeSubGroupRepository;
        _ticketClassRepository = ticketClassRepository;
        _employeeSubGroupManager = employeeSubGroupManager;
    }

    [HttpPost]
    public async Task<PagedResultDto<EmployeeSubGroupDto>> GetAll(GetAllEmployeeSubGroupsInput input)
    {
        input.Normalize();

        var query = _employeeSubGroupRepository.GetAll()
            .Include(g => g.EmployeeGroup)
            .WhereIf(input.EmployeeGroupId.HasValue, g => g.EmployeeGroupId == input.EmployeeGroupId)
            .WhereIf(!input.Filter.IsNullOrWhiteSpace(), g =>
                g.Code.Contains(input.Filter) ||
                g.NameEn.Contains(input.Filter) ||
                g.NameAr.Contains(input.Filter));

        var totalCount = await query.CountAsync();

        var items = await query
            .OrderBy(input.Sorting)
            .PageBy(input)
            .ToListAsync();

        var ticketClassIds = items.Where(g => g.TicketClassId.HasValue).Select(g => g.TicketClassId.Value).Distinct().ToList();
        var ticketClassNames = await _ticketClassRepository.GetAll()
            .Where(t => ticketClassIds.Contains(t.Id))
            .ToDictionaryAsync(t => t.Id, t => t.NameEn);

        return new PagedResultDto<EmployeeSubGroupDto>(
            totalCount,
            items.Select(g =>
            {
                var dto = ToDto(g);
                dto.TicketClassName = g.TicketClassId.HasValue && ticketClassNames.TryGetValue(g.TicketClassId.Value, out var name) ? name : null;
                return dto;
            }).ToList());
    }

    public async Task<GetEmployeeSubGroupForEditOutput> GetEmployeeSubGroupForEdit(EntityDto input)
    {
        var entity = await _employeeSubGroupRepository.GetAsync(input.Id);

        return new GetEmployeeSubGroupForEditOutput
        {
            EmployeeSubGroup = ToCreateOrEditDto(entity)
        };
    }

    public async Task CreateOrEdit(CreateOrEditEmployeeSubGroupDto input)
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

    [AbpAuthorize(AppPermissions.Pages_PayrollManagement_EmployeeSubGroups_Delete)]
    public async Task Delete(EntityDto input)
    {
        var gradeIds = new[] { input.Id };
        await _employeeSubGroupManager.EnsureNotInUseAsync(null, gradeIds);
        await _employeeSubGroupManager.DeleteGradesAsync(gradeIds);
    }

    [AbpAuthorize(AppPermissions.Pages_PayrollManagement_EmployeeSubGroups_Create)]
    public async Task<EntityDto> CopyGrade(CopyEmployeeSubGroupInput input)
    {
        var source = await _employeeSubGroupRepository.GetAsync(input.SourceEmployeeSubGroupId);

        var target = new EmployeeSubGroup
        {
            TenantId = AbpSession.TenantId ?? 0,
            EmployeeGroupId = input.TargetEmployeeGroupId,
            NameEn = input.NameEn,
            NameAr = input.NameAr.IsNullOrWhiteSpace() ? input.NameEn : input.NameAr,
            TicketClassId = source.TicketClassId,
            PayOvertime = source.PayOvertime,
            AirTicketPayType = source.AirTicketPayType,
            MaxHealthReimburseAmount = source.MaxHealthReimburseAmount,
            HealthInsurancePeriod = source.HealthInsurancePeriod,
            AutoPayAirTicket = source.AutoPayAirTicket,
            MaxDependantAirTicketCount = source.MaxDependantAirTicketCount,
            MaxDependantHealthReimburseCount = source.MaxDependantHealthReimburseCount
        };

        await AssignCodeIfEmptyAsync(target);
        await ValidateAsync(target);

        target.Id = await _employeeSubGroupRepository.InsertAndGetIdAsync(target);

        await _employeeSubGroupManager.CopyAsync(source, target, new EmployeeSubGroupCopyOptions
        {
            CopyLeave = input.CopyLeave,
            CopyIndemnity = input.CopyIndemnity,
            CopyAirTicket = input.CopyAirTicket,
            CopyHealthReimburse = input.CopyHealthReimburse,
            CopyBenefit = input.CopyBenefit,
            CopyFund = input.CopyFund,
            CopyPayment = input.CopyPayment,
            CopyAssetAllowance = input.CopyAssetAllowance,
            CopyBonus = input.CopyBonus,
            CopyCommission = input.CopyCommission,
            CopyWageType = input.CopyWageType,
            CopyLeaveTypes = input.CopyLeaveTypes
        });

        return new EntityDto(target.Id);
    }

    [AbpAuthorize(AppPermissions.Pages_PayrollManagement_EmployeeSubGroups_Create)]
    protected virtual async Task CreateAsync(CreateOrEditEmployeeSubGroupDto input)
    {
        var entity = MapToEntity(input, new EmployeeSubGroup());
        entity.TenantId = AbpSession.TenantId ?? 0;

        await AssignCodeIfEmptyAsync(entity);
        await ValidateAsync(entity);

        await _employeeSubGroupRepository.InsertAsync(entity);
    }

    [AbpAuthorize(AppPermissions.Pages_PayrollManagement_EmployeeSubGroups_Edit)]
    protected virtual async Task UpdateAsync(CreateOrEditEmployeeSubGroupDto input)
    {
        var entity = await _employeeSubGroupRepository.GetAsync(input.Id.Value);
        entity = MapToEntity(input, entity);

        await AssignCodeIfEmptyAsync(entity);
        await ValidateAsync(entity);

        await _employeeSubGroupRepository.UpdateAsync(entity);
    }

    private static EmployeeSubGroup MapToEntity(CreateOrEditEmployeeSubGroupDto input, EmployeeSubGroup entity)
    {
        entity.EmployeeGroupId = input.EmployeeGroupId;
        entity.Code = input.Code;
        entity.NameEn = input.NameEn;
        // Legacy NameEn setter parity: a blank Arabic name takes the English name.
        entity.NameAr = input.NameAr.IsNullOrWhiteSpace() ? input.NameEn : input.NameAr;
        entity.TicketClassId = input.TicketClassId;
        entity.PayOvertime = input.PayOvertime;
        entity.AirTicketPayType = input.AirTicketPayType;
        entity.MaxHealthReimburseAmount = input.MaxHealthReimburseAmount;
        entity.HealthInsurancePeriod = input.HealthInsurancePeriod;
        entity.AutoPayAirTicket = input.AutoPayAirTicket;
        entity.MaxDependantAirTicketCount = input.MaxDependantAirTicketCount;
        entity.MaxDependantHealthReimburseCount = input.MaxDependantHealthReimburseCount;

        return entity;
    }

    /// <summary>
    /// Legacy <c>GetMaxCode</c> parity: when Code is blank, assign (max existing numeric code) + 1.
    /// </summary>
    private async Task AssignCodeIfEmptyAsync(EmployeeSubGroup entity)
    {
        if (!entity.Code.IsNullOrWhiteSpace())
        {
            return;
        }

        var numericCodes = await _employeeSubGroupRepository.GetAll()
            .Where(g => g.Code != null && g.Code != "")
            .Select(g => g.Code)
            .ToListAsync();

        var maxCode = numericCodes
            .Select(c => int.TryParse(c, out var n) ? n : 0)
            .DefaultIfEmpty(0)
            .Max();

        entity.Code = (maxCode + 1).ToString();
    }

    /// <summary>
    /// Legacy <c>PerformValidation</c> parity: unique Code and unique NameEn/NameAr.
    /// </summary>
    private async Task ValidateAsync(EmployeeSubGroup entity)
    {
        var duplicateCode = await _employeeSubGroupRepository.GetAll()
            .AnyAsync(g => g.Id != entity.Id && g.Code == entity.Code);
        if (duplicateCode)
        {
            throw new UserFriendlyException(L("DuplicateCodeFound"));
        }

        var duplicateName = await _employeeSubGroupRepository.GetAll()
            .AnyAsync(g => g.Id != entity.Id &&
                           (g.NameEn == entity.NameEn || g.NameAr == entity.NameAr));
        if (duplicateName)
        {
            throw new UserFriendlyException(L("NameAlreadyInUse"));
        }
    }

    private static EmployeeSubGroupDto ToDto(EmployeeSubGroup entity)
    {
        return new EmployeeSubGroupDto
        {
            Id = entity.Id,
            EmployeeGroupId = entity.EmployeeGroupId,
            EmployeeGroupName = entity.EmployeeGroup?.NameEn,
            Code = entity.Code,
            NameEn = entity.NameEn,
            NameAr = entity.NameAr,
            TicketClassId = entity.TicketClassId,
            PayOvertime = entity.PayOvertime,
            AirTicketPayType = entity.AirTicketPayType,
            MaxHealthReimburseAmount = entity.MaxHealthReimburseAmount,
            HealthInsurancePeriod = entity.HealthInsurancePeriod,
            AutoPayAirTicket = entity.AutoPayAirTicket,
            MaxDependantAirTicketCount = entity.MaxDependantAirTicketCount,
            MaxDependantHealthReimburseCount = entity.MaxDependantHealthReimburseCount
        };
    }

    private static CreateOrEditEmployeeSubGroupDto ToCreateOrEditDto(EmployeeSubGroup entity)
    {
        return new CreateOrEditEmployeeSubGroupDto
        {
            Id = entity.Id,
            EmployeeGroupId = entity.EmployeeGroupId,
            Code = entity.Code,
            NameEn = entity.NameEn,
            NameAr = entity.NameAr,
            TicketClassId = entity.TicketClassId,
            PayOvertime = entity.PayOvertime,
            AirTicketPayType = entity.AirTicketPayType,
            MaxHealthReimburseAmount = entity.MaxHealthReimburseAmount,
            HealthInsurancePeriod = entity.HealthInsurancePeriod,
            AutoPayAirTicket = entity.AutoPayAirTicket,
            MaxDependantAirTicketCount = entity.MaxDependantAirTicketCount,
            MaxDependantHealthReimburseCount = entity.MaxDependantHealthReimburseCount
        };
    }
}
