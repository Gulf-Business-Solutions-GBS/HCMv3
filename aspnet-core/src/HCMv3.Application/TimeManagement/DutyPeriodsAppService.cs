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
using HCMv3.SystemSettings.Services;
using HCMv3.TimeManagement.Dto;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HCMv3.TimeManagement;

/// <summary>
/// Application service for the weekly Duty Period template (ported from legacy XAF DutyPeriod business
/// object). Validates Code/Name uniqueness and StartDate &lt;= EndDate, plus the legacy mode switch on
/// <c>ManageTimeSettings.EnableRosterDuty</c>: with it off all seven weekday duties are required; with it on
/// the week rows (<see cref="DutyPeriodDetail"/>) must be numbered 1..N without a gap.
/// </summary>
[AbpAuthorize(AppPermissions.Pages_TimeManagement_DutyPeriods)]
public class DutyPeriodsAppService : HCMv3AppServiceBase, IDutyPeriodsAppService
{
    private readonly IRepository<DutyPeriod> _dutyPeriodRepository;
    private readonly IRepository<DutyPeriodDetail> _dutyPeriodDetailRepository;
    private readonly IRepository<EmployeeDutyPeriod> _employeeDutyPeriodRepository;
    private readonly ISysSettingsAccessor _sysSettingsAccessor;

    public DutyPeriodsAppService(
        IRepository<DutyPeriod> dutyPeriodRepository,
        IRepository<DutyPeriodDetail> dutyPeriodDetailRepository,
        IRepository<EmployeeDutyPeriod> employeeDutyPeriodRepository,
        ISysSettingsAccessor sysSettingsAccessor)
    {
        _dutyPeriodRepository = dutyPeriodRepository;
        _dutyPeriodDetailRepository = dutyPeriodDetailRepository;
        _employeeDutyPeriodRepository = employeeDutyPeriodRepository;
        _sysSettingsAccessor = sysSettingsAccessor;
    }

    /// <summary>
    /// Whether roster duty is enabled, so the form can show the week grid or the seven weekday duties as
    /// legacy did.
    /// </summary>
    public async Task<DutyPeriodSettingsDto> GetSettings()
    {
        return new DutyPeriodSettingsDto { EnableRosterDuty = await IsRosterDutyEnabledAsync() };
    }

    private async Task<bool> IsRosterDutyEnabledAsync()
    {
        var timeSettings = await _sysSettingsAccessor.GetTimeSettingsAsync();
        return timeSettings != null && timeSettings.EnableRosterDuty;
    }

    [HttpPost]
    public async Task<PagedResultDto<DutyPeriodDto>> GetAll(GetAllDutyPeriodsInput input)
    {
        input.Normalize();

        var query = _dutyPeriodRepository.GetAll()
            .Include(d => d.HolidayCalendar)
            .WhereIf(!input.Filter.IsNullOrWhiteSpace(), d =>
                d.Code.Contains(input.Filter) ||
                d.NameEn.Contains(input.Filter) ||
                d.NameAr.Contains(input.Filter));

        var totalCount = await query.CountAsync();

        var items = await query
            .OrderBy(input.Sorting)
            .PageBy(input)
            .ToListAsync();

        return new PagedResultDto<DutyPeriodDto>(
            totalCount,
            items.Select(ToDto).ToList());
    }

    public async Task<GetDutyPeriodForEditOutput> GetDutyPeriodForEdit(EntityDto input)
    {
        var entity = await _dutyPeriodRepository.GetAsync(input.Id);

        return new GetDutyPeriodForEditOutput
        {
            DutyPeriod = ToCreateOrEditDto(entity)
        };
    }

    public async Task CreateOrEdit(CreateOrEditDutyPeriodDto input)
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

    [AbpAuthorize(AppPermissions.Pages_TimeManagement_DutyPeriods_Delete)]
    public async Task Delete(EntityDto input)
    {
        // Legacy GetValidationMessage: a duty period an employee is assigned to cannot be deleted.
        var assigned = await _employeeDutyPeriodRepository.GetAll().AnyAsync(e => e.DutyPeriodId == input.Id);
        if (assigned)
        {
            throw new UserFriendlyException(L("CannotDeleteRecordLinkedWith", L("DutyPeriod"), L("EmployeeDutyPeriods")));
        }

        // The week rows are part of the duty period (legacy [Aggregated]) and go with it.
        await _dutyPeriodDetailRepository.DeleteAsync(d => d.DutyPeriodId == input.Id);
        await _dutyPeriodRepository.DeleteAsync(input.Id);
    }

    /// <summary>
    /// Legacy <c>ObjectCopyController</c> "Copy DutyPeriod" parity: a new duty period with the given names,
    /// the header fields of the source and all of its week rows. The code is generated; the names must be
    /// unused. Unlike legacy, the week number is copied with each row -- legacy left it at 0, which its own
    /// "Week must be greater than zero" rule then refused.
    /// </summary>
    [AbpAuthorize(AppPermissions.Pages_TimeManagement_DutyPeriods_Create)]
    public async Task Copy(CopyDutyPeriodInput input)
    {
        var source = await _dutyPeriodRepository.GetAsync(input.DutyPeriodId);
        var sourceDetails = await _dutyPeriodDetailRepository.GetAll()
            .Where(d => d.DutyPeriodId == source.Id)
            .OrderBy(d => d.Week)
            .ToListAsync();

        var copy = ToCreateOrEditDto(source);
        copy.Id = null;
        copy.Code = null;
        copy.NameEn = input.NameEn.Trim();
        copy.NameAr = input.NameAr.IsNullOrWhiteSpace() ? copy.NameEn : input.NameAr.Trim();

        var entity = MapToEntity(copy, new DutyPeriod());
        entity.TenantId = AbpSession.TenantId ?? 0;

        await AssignCodeIfEmptyAsync(entity);
        await ValidateAsync(entity, sourceDetails.Select(d => d.Week).ToList());

        var newId = await _dutyPeriodRepository.InsertAndGetIdAsync(entity);

        foreach (var detail in sourceDetails)
        {
            await _dutyPeriodDetailRepository.InsertAsync(new DutyPeriodDetail
            {
                TenantId = entity.TenantId,
                DutyPeriodId = newId,
                Week = detail.Week,
                Day1DutyId = detail.Day1DutyId,
                Day2DutyId = detail.Day2DutyId,
                Day3DutyId = detail.Day3DutyId,
                Day4DutyId = detail.Day4DutyId,
                Day5DutyId = detail.Day5DutyId,
                Day6DutyId = detail.Day6DutyId,
                Day7DutyId = detail.Day7DutyId
            });
        }
    }

    [AbpAuthorize(AppPermissions.Pages_TimeManagement_DutyPeriods_Create)]
    protected virtual async Task CreateAsync(CreateOrEditDutyPeriodDto input)
    {
        var entity = MapToEntity(input, new DutyPeriod());
        entity.TenantId = AbpSession.TenantId ?? 0;

        await AssignCodeIfEmptyAsync(entity);
        await ValidateAsync(entity);

        await _dutyPeriodRepository.InsertAsync(entity);
    }

    [AbpAuthorize(AppPermissions.Pages_TimeManagement_DutyPeriods_Edit)]
    protected virtual async Task UpdateAsync(CreateOrEditDutyPeriodDto input)
    {
        var entity = await _dutyPeriodRepository.GetAsync(input.Id.Value);
        entity = MapToEntity(input, entity);

        await AssignCodeIfEmptyAsync(entity);
        await ValidateAsync(entity);

        await _dutyPeriodRepository.UpdateAsync(entity);
    }

    private static DutyPeriod MapToEntity(CreateOrEditDutyPeriodDto input, DutyPeriod entity)
    {
        entity.Code = input.Code;
        entity.NameEn = input.NameEn;
        entity.NameAr = input.NameAr;
        entity.StartDate = input.StartDate;
        entity.EndDate = input.EndDate;
        entity.HolidayCalendarId = input.HolidayCalendarId;
        entity.SundayDutyId = input.SundayDutyId;
        entity.MondayDutyId = input.MondayDutyId;
        entity.TuesdayDutyId = input.TuesdayDutyId;
        entity.WednesdayDutyId = input.WednesdayDutyId;
        entity.ThursdayDutyId = input.ThursdayDutyId;
        entity.FridayDutyId = input.FridayDutyId;
        entity.SaturdayDutyId = input.SaturdayDutyId;

        return entity;
    }

    /// <summary>
    /// Legacy <c>GetMaxCode</c> parity: when Code is blank, assign (max existing numeric code) + 1.
    /// </summary>
    private async Task AssignCodeIfEmptyAsync(DutyPeriod entity)
    {
        if (!entity.Code.IsNullOrWhiteSpace())
        {
            return;
        }

        var numericCodes = await _dutyPeriodRepository.GetAll()
            .Where(d => d.Code != null && d.Code != "")
            .Select(d => d.Code)
            .ToListAsync();

        var maxCode = numericCodes
            .Select(c => int.TryParse(c, out var n) ? n : 0)
            .DefaultIfEmpty(0)
            .Max();

        entity.Code = (maxCode + 1).ToString();
    }

    /// <summary>
    /// Legacy <c>PerformValidation</c> parity: unique Code, unique NameEn/NameAr, then by mode -- weeks
    /// numbered 1..N when roster duty is enabled, otherwise every weekday duty filled -- and
    /// StartDate &lt;= EndDate. <paramref name="weeks"/> overrides the stored week rows (a copy validates the
    /// rows it is about to create).
    /// </summary>
    private async Task ValidateAsync(DutyPeriod entity, System.Collections.Generic.List<int> weeks = null)
    {
        var duplicateCode = await _dutyPeriodRepository.GetAll()
            .AnyAsync(d => d.Id != entity.Id && d.Code == entity.Code);
        if (duplicateCode)
        {
            throw new UserFriendlyException(L("DuplicateCodeFound"));
        }

        var duplicateName = await _dutyPeriodRepository.GetAll()
            .AnyAsync(d => d.Id != entity.Id &&
                           (d.NameEn == entity.NameEn || d.NameAr == entity.NameAr));
        if (duplicateName)
        {
            throw new UserFriendlyException(L("NameAlreadyInUse"));
        }

        if (await IsRosterDutyEnabledAsync())
        {
            weeks ??= await _dutyPeriodDetailRepository.GetAll()
                .Where(d => d.DutyPeriodId == entity.Id && entity.Id != 0)
                .Select(d => d.Week)
                .ToListAsync();

            var invalidWeek = DutyPeriodWeekRules.FindInvalidWeek(weeks, out var totalWeeks);
            if (invalidWeek.HasValue)
            {
                throw new UserFriendlyException(L("DutyPeriodWeekIsNotValid", totalWeeks, invalidWeek.Value));
            }
        }
        else
        {
            EnsureWeekdayDuty(entity.SundayDutyId, "Sunday");
            EnsureWeekdayDuty(entity.MondayDutyId, "Monday");
            EnsureWeekdayDuty(entity.TuesdayDutyId, "Tuesday");
            EnsureWeekdayDuty(entity.WednesdayDutyId, "Wednesday");
            EnsureWeekdayDuty(entity.ThursdayDutyId, "Thursday");
            EnsureWeekdayDuty(entity.FridayDutyId, "Friday");
            EnsureWeekdayDuty(entity.SaturdayDutyId, "Saturday");
        }

        if (entity.EndDate < entity.StartDate)
        {
            throw new UserFriendlyException(L("EndDateCannotBeEarlierThanStartDate"));
        }
    }

    /// <summary>Legacy "SundayDuty cannot be blank" .. "SaturdayDuty cannot be blank".</summary>
    private void EnsureWeekdayDuty(int? dutyId, string dayKey)
    {
        if (!dutyId.HasValue || dutyId.Value <= 0)
        {
            throw new UserFriendlyException(L("WeekdayDutyCannotBeBlank", L(dayKey)));
        }
    }

    private static DutyPeriodDto ToDto(DutyPeriod entity)
    {
        return new DutyPeriodDto
        {
            Id = entity.Id,
            Code = entity.Code,
            NameEn = entity.NameEn,
            NameAr = entity.NameAr,
            StartDate = entity.StartDate,
            EndDate = entity.EndDate,
            HolidayCalendarId = entity.HolidayCalendarId,
            HolidayCalendarName = entity.HolidayCalendar?.NameEn,
            SundayDutyId = entity.SundayDutyId,
            MondayDutyId = entity.MondayDutyId,
            TuesdayDutyId = entity.TuesdayDutyId,
            WednesdayDutyId = entity.WednesdayDutyId,
            ThursdayDutyId = entity.ThursdayDutyId,
            FridayDutyId = entity.FridayDutyId,
            SaturdayDutyId = entity.SaturdayDutyId
        };
    }

    private static CreateOrEditDutyPeriodDto ToCreateOrEditDto(DutyPeriod entity)
    {
        return new CreateOrEditDutyPeriodDto
        {
            Id = entity.Id,
            Code = entity.Code,
            NameEn = entity.NameEn,
            NameAr = entity.NameAr,
            StartDate = entity.StartDate,
            EndDate = entity.EndDate,
            HolidayCalendarId = entity.HolidayCalendarId,
            SundayDutyId = entity.SundayDutyId,
            MondayDutyId = entity.MondayDutyId,
            TuesdayDutyId = entity.TuesdayDutyId,
            WednesdayDutyId = entity.WednesdayDutyId,
            ThursdayDutyId = entity.ThursdayDutyId,
            FridayDutyId = entity.FridayDutyId,
            SaturdayDutyId = entity.SaturdayDutyId
        };
    }
}
