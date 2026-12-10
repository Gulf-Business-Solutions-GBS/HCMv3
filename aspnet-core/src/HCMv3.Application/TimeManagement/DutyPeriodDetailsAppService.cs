using System.Linq;
using System.Linq.Dynamic.Core;
using System.Threading.Tasks;
using Abp.Application.Services.Dto;
using Abp.Authorization;
using Abp.Domain.Repositories;
using Abp.Linq.Extensions;
using Abp.UI;
using HCMv3.Authorization;
using HCMv3.SystemSettings.Services;
using HCMv3.TimeManagement.Dto;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HCMv3.TimeManagement;

/// <summary>
/// Application service for the per-week child of <see cref="DutyPeriod"/> (ported from legacy XAF
/// DutyPeriodDetail business object), listed separately and linked back via
/// <see cref="DutyPeriodDetail.DutyPeriodId"/>.
///
/// Legacy <c>PerformValidation</c> is ported in full: Week &gt; 0, all seven day duties filled, and the week
/// not repeated within the duty period. With roster duty enabled the weeks of a duty period are also kept
/// numbered 1..N (legacy <c>DutyPeriod.CheckWeek</c>, which ran when the header was saved; these rows are
/// saved on their own here, so the rule is applied to each row change as well).
/// </summary>
[AbpAuthorize(AppPermissions.Pages_TimeManagement_DutyPeriodDetails)]
public class DutyPeriodDetailsAppService : HCMv3AppServiceBase, IDutyPeriodDetailsAppService
{
    private readonly IRepository<DutyPeriodDetail> _dutyPeriodDetailRepository;
    private readonly ISysSettingsAccessor _sysSettingsAccessor;

    public DutyPeriodDetailsAppService(
        IRepository<DutyPeriodDetail> dutyPeriodDetailRepository,
        ISysSettingsAccessor sysSettingsAccessor)
    {
        _dutyPeriodDetailRepository = dutyPeriodDetailRepository;
        _sysSettingsAccessor = sysSettingsAccessor;
    }

    private async Task<bool> IsRosterDutyEnabledAsync()
    {
        var timeSettings = await _sysSettingsAccessor.GetTimeSettingsAsync();
        return timeSettings != null && timeSettings.EnableRosterDuty;
    }

    [HttpPost]
    public async Task<PagedResultDto<DutyPeriodDetailDto>> GetAll(GetAllDutyPeriodDetailsInput input)
    {
        input.Normalize();

        var query = _dutyPeriodDetailRepository.GetAll()
            .Include(d => d.DutyPeriod)
            .Include(d => d.Day1Duty)
            .Include(d => d.Day2Duty)
            .Include(d => d.Day3Duty)
            .Include(d => d.Day4Duty)
            .Include(d => d.Day5Duty)
            .Include(d => d.Day6Duty)
            .Include(d => d.Day7Duty)
            .WhereIf(input.DutyPeriodId.HasValue, d => d.DutyPeriodId == input.DutyPeriodId);

        var totalCount = await query.CountAsync();

        var items = await query
            .OrderBy(input.Sorting)
            .PageBy(input)
            .ToListAsync();

        return new PagedResultDto<DutyPeriodDetailDto>(
            totalCount,
            items.Select(ToDto).ToList());
    }

    public async Task<GetDutyPeriodDetailForEditOutput> GetDutyPeriodDetailForEdit(EntityDto input)
    {
        var entity = await _dutyPeriodDetailRepository.GetAsync(input.Id);

        return new GetDutyPeriodDetailForEditOutput
        {
            DutyPeriodDetail = ToCreateOrEditDto(entity)
        };
    }

    public async Task CreateOrEdit(CreateOrEditDutyPeriodDetailDto input)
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

    [AbpAuthorize(AppPermissions.Pages_TimeManagement_DutyPeriodDetails_Delete)]
    public async Task Delete(EntityDto input)
    {
        var entity = await _dutyPeriodDetailRepository.GetAsync(input.Id);

        if (await IsRosterDutyEnabledAsync())
        {
            var remainingWeeks = await _dutyPeriodDetailRepository.GetAll()
                .Where(d => d.DutyPeriodId == entity.DutyPeriodId && d.Id != entity.Id)
                .Select(d => d.Week)
                .ToListAsync();

            EnsureWeeksAreContiguous(remainingWeeks);
        }

        await _dutyPeriodDetailRepository.DeleteAsync(entity);
    }

    [AbpAuthorize(AppPermissions.Pages_TimeManagement_DutyPeriodDetails_Create)]
    protected virtual async Task CreateAsync(CreateOrEditDutyPeriodDetailDto input)
    {
        var entity = MapToEntity(input, new DutyPeriodDetail());
        entity.TenantId = AbpSession.TenantId ?? 0;

        await ValidateAsync(entity);

        await _dutyPeriodDetailRepository.InsertAsync(entity);
    }

    [AbpAuthorize(AppPermissions.Pages_TimeManagement_DutyPeriodDetails_Edit)]
    protected virtual async Task UpdateAsync(CreateOrEditDutyPeriodDetailDto input)
    {
        var entity = await _dutyPeriodDetailRepository.GetAsync(input.Id.Value);
        entity = MapToEntity(input, entity);

        await ValidateAsync(entity);

        await _dutyPeriodDetailRepository.UpdateAsync(entity);
    }

    private static DutyPeriodDetail MapToEntity(CreateOrEditDutyPeriodDetailDto input, DutyPeriodDetail entity)
    {
        entity.DutyPeriodId = input.DutyPeriodId;
        entity.Week = input.Week;
        entity.Day1DutyId = input.Day1DutyId;
        entity.Day2DutyId = input.Day2DutyId;
        entity.Day3DutyId = input.Day3DutyId;
        entity.Day4DutyId = input.Day4DutyId;
        entity.Day5DutyId = input.Day5DutyId;
        entity.Day6DutyId = input.Day6DutyId;
        entity.Day7DutyId = input.Day7DutyId;

        return entity;
    }

    /// <summary>
    /// Legacy <c>PerformValidation</c> parity: Week &gt; 0, Day 1..7 Duty filled, and no other (non-deleted)
    /// DutyPeriodDetail row for the same DutyPeriod uses the same Week.
    /// </summary>
    private async Task ValidateAsync(DutyPeriodDetail entity)
    {
        if (entity.Week <= 0)
        {
            throw new UserFriendlyException(L("WeekMustBeGreaterThanZero"));
        }

        var dayDutyIds = new[]
        {
            entity.Day1DutyId, entity.Day2DutyId, entity.Day3DutyId, entity.Day4DutyId,
            entity.Day5DutyId, entity.Day6DutyId, entity.Day7DutyId
        };
        for (var day = 0; day < dayDutyIds.Length; day++)
        {
            if (!dayDutyIds[day].HasValue || dayDutyIds[day].Value <= 0)
            {
                throw new UserFriendlyException(L("DayDutyCannotBeBlank", day + 1));
            }
        }

        var duplicateWeek = await _dutyPeriodDetailRepository.GetAll()
            .AnyAsync(d => d.Id != entity.Id &&
                           d.DutyPeriodId == entity.DutyPeriodId &&
                           d.Week == entity.Week);
        if (duplicateWeek)
        {
            throw new UserFriendlyException(L("WeekAlreadyExists", entity.Week));
        }

        if (await IsRosterDutyEnabledAsync())
        {
            var weeks = await _dutyPeriodDetailRepository.GetAll()
                .Where(d => d.DutyPeriodId == entity.DutyPeriodId && d.Id != entity.Id)
                .Select(d => d.Week)
                .ToListAsync();
            weeks.Add(entity.Week);

            EnsureWeeksAreContiguous(weeks);
        }
    }

    private void EnsureWeeksAreContiguous(System.Collections.Generic.List<int> weeks)
    {
        var invalidWeek = DutyPeriodWeekRules.FindInvalidWeek(weeks, out var totalWeeks);
        if (invalidWeek.HasValue)
        {
            throw new UserFriendlyException(L("DutyPeriodWeekIsNotValid", totalWeeks, invalidWeek.Value));
        }
    }

    private static DutyPeriodDetailDto ToDto(DutyPeriodDetail entity)
    {
        return new DutyPeriodDetailDto
        {
            Id = entity.Id,
            DutyPeriodId = entity.DutyPeriodId,
            DutyPeriodName = entity.DutyPeriod?.NameEn,
            Week = entity.Week,
            Day1DutyId = entity.Day1DutyId,
            Day1DutyName = entity.Day1Duty?.NameEn,
            Day2DutyId = entity.Day2DutyId,
            Day2DutyName = entity.Day2Duty?.NameEn,
            Day3DutyId = entity.Day3DutyId,
            Day3DutyName = entity.Day3Duty?.NameEn,
            Day4DutyId = entity.Day4DutyId,
            Day4DutyName = entity.Day4Duty?.NameEn,
            Day5DutyId = entity.Day5DutyId,
            Day5DutyName = entity.Day5Duty?.NameEn,
            Day6DutyId = entity.Day6DutyId,
            Day6DutyName = entity.Day6Duty?.NameEn,
            Day7DutyId = entity.Day7DutyId,
            Day7DutyName = entity.Day7Duty?.NameEn
        };
    }

    private static CreateOrEditDutyPeriodDetailDto ToCreateOrEditDto(DutyPeriodDetail entity)
    {
        return new CreateOrEditDutyPeriodDetailDto
        {
            Id = entity.Id,
            DutyPeriodId = entity.DutyPeriodId,
            Week = entity.Week,
            Day1DutyId = entity.Day1DutyId,
            Day2DutyId = entity.Day2DutyId,
            Day3DutyId = entity.Day3DutyId,
            Day4DutyId = entity.Day4DutyId,
            Day5DutyId = entity.Day5DutyId,
            Day6DutyId = entity.Day6DutyId,
            Day7DutyId = entity.Day7DutyId
        };
    }
}
