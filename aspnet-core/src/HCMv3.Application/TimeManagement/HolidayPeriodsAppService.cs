using System.Linq;
using System.Linq.Dynamic.Core;
using System.Threading.Tasks;
using Abp.Application.Services.Dto;
using Abp.Authorization;
using Abp.Domain.Repositories;
using Abp.Linq.Extensions;
using HCMv3.Authorization;
using HCMv3.TimeManagement.Dto;
using HCMv3.TimeManagement.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HCMv3.TimeManagement;

/// <summary>
/// Application service for the Holiday Period (dated occurrence of a Holiday) — ported from legacy XAF
/// HolidayPeriod business object.
///
/// Every change goes through <see cref="IHolidayPeriodManager"/>, which carries legacy's
/// <c>PerformValidations</c> (a date is unique within its holiday calendar) and the
/// <c>OnSaving</c>/<c>OnDeleting</c> cascade over leave, leave quota, attendance, payroll recalculation dates
/// and probation end dates.
/// </summary>
[AbpAuthorize(AppPermissions.Pages_TimeManagement_HolidayPeriods)]
public class HolidayPeriodsAppService : HCMv3AppServiceBase, IHolidayPeriodsAppService
{
    private readonly IRepository<HolidayPeriod> _holidayPeriodRepository;
    private readonly IHolidayPeriodManager _holidayPeriodManager;

    public HolidayPeriodsAppService(
        IRepository<HolidayPeriod> holidayPeriodRepository,
        IHolidayPeriodManager holidayPeriodManager)
    {
        _holidayPeriodRepository = holidayPeriodRepository;
        _holidayPeriodManager = holidayPeriodManager;
    }

    [HttpPost]
    public async Task<PagedResultDto<HolidayPeriodDto>> GetAll(GetAllHolidayPeriodsInput input)
    {
        input.Normalize();

        var query = _holidayPeriodRepository.GetAll()
            .Include(p => p.Holiday)
            .WhereIf(input.HolidayId.HasValue, p => p.HolidayId == input.HolidayId);

        var totalCount = await query.CountAsync();

        var items = await query
            .OrderBy(input.Sorting)
            .PageBy(input)
            .ToListAsync();

        return new PagedResultDto<HolidayPeriodDto>(
            totalCount,
            items.Select(ToDto).ToList());
    }

    public async Task<GetHolidayPeriodForEditOutput> GetHolidayPeriodForEdit(EntityDto input)
    {
        var entity = await _holidayPeriodRepository.GetAsync(input.Id);

        return new GetHolidayPeriodForEditOutput
        {
            HolidayPeriod = ToCreateOrEditDto(entity)
        };
    }

    public async Task CreateOrEdit(CreateOrEditHolidayPeriodDto input)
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

    [AbpAuthorize(AppPermissions.Pages_TimeManagement_HolidayPeriods_Delete)]
    public async Task Delete(EntityDto input)
    {
        var entity = await _holidayPeriodRepository.FirstOrDefaultAsync(input.Id);
        if (entity == null)
        {
            return;
        }

        await _holidayPeriodManager.DeleteAsync(entity);
    }

    [AbpAuthorize(AppPermissions.Pages_TimeManagement_HolidayPeriods_Create)]
    protected virtual async Task CreateAsync(CreateOrEditHolidayPeriodDto input)
    {
        var entity = new HolidayPeriod
        {
            HolidayId = input.HolidayId,
            HolidayDate = input.HolidayDate,
            TenantId = AbpSession.TenantId ?? 0
        };

        await _holidayPeriodManager.CreateAsync(entity);
    }

    [AbpAuthorize(AppPermissions.Pages_TimeManagement_HolidayPeriods_Edit)]
    protected virtual async Task UpdateAsync(CreateOrEditHolidayPeriodDto input)
    {
        var entity = await _holidayPeriodRepository.GetAsync(input.Id.Value);

        await _holidayPeriodManager.UpdateAsync(entity, input.HolidayId, input.HolidayDate);
    }

    private static HolidayPeriodDto ToDto(HolidayPeriod entity)
    {
        return new HolidayPeriodDto
        {
            Id = entity.Id,
            HolidayId = entity.HolidayId,
            HolidayName = entity.Holiday?.NameEn,
            HolidayDate = entity.HolidayDate
        };
    }

    private static CreateOrEditHolidayPeriodDto ToCreateOrEditDto(HolidayPeriod entity)
    {
        return new CreateOrEditHolidayPeriodDto
        {
            Id = entity.Id,
            HolidayId = entity.HolidayId,
            HolidayDate = entity.HolidayDate
        };
    }
}
